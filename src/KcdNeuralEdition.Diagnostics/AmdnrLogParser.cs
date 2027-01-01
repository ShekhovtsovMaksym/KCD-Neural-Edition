using System.Globalization;
using System.Text.RegularExpressions;

namespace KcdNeuralEdition.Diagnostics;

/// <summary>Parses AMDNR log files (OptiScaler.log, lmxxf_backend.log, dlssnr_mochi010.log, amd_bridge.log, amdnr_crash.log).</summary>
public static class AmdnrLogParser
{
    private static readonly Regex FsrRegex = new(@"FSR upscaler in use: '([^']+)'", RegexOptions.Compiled);
    private static readonly Regex DiagRegex = new(@"\[AMDNR-DIAG\] (.+)$", RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex PipelineRegex = new(@"\[AMDNR-PIPELINE-SNAP\] (.*)$", RegexOptions.Compiled | RegexOptions.Multiline);
    private static readonly Regex MochiLoadedRegex = new(@"\[MOCHI009-CABI\] loaded version=([^\s]+)", RegexOptions.Compiled);
    private static readonly Regex MochiDirectRegex = new(@"\[MOCHI009-D3D12\] native Direct D3D12 ACO passthrough active at (\d+x\d+)", RegexOptions.Compiled);
    private static readonly Regex MochiNetworkRegex = new(@"network (\S+) .*? for (\d+x\d+) \(working (\d+x\d+)\)", RegexOptions.Compiled);
    private static readonly Regex MochiTimingRegex = new(@"timing: frames (\d+)-(\d+) on the D3D12 network: GPU avg ([0-9.]+) ms .*?; (\d+x\d+)", RegexOptions.Compiled);
    private static readonly Regex FirstOutputRegex = new(@"\[NR-FIRST-OUTPUT\] AMD neural: (\w+) returned its first output buffer at (\d+x\d+)", RegexOptions.Compiled);
    private static readonly Regex FoveatedRegex = new(@"\[AMDNR-FOVEATED\] active runtime=(\S+) full=(\d+x\d+) -> work=(\d+x\d+)", RegexOptions.Compiled);

    public static AmdnrLogAnalysis Parse(IReadOnlyDictionary<string, string?> logs)
    {
        var result = new AmdnrLogAnalysis();
        foreach (var kv in logs)
        {
            if (!string.IsNullOrEmpty(kv.Value))
            {
                result.AnyLogPresent = true;
            }
        }

        var opti = Get(logs, "OptiScaler.log");
        if (!string.IsNullOrEmpty(opti))
        {
            result.OptiScalerLogPresent = true;
            foreach (Match m in FsrRegex.Matches(opti))
            {
                result.FsrVersion = m.Groups[1].Value;
            }
            var diag = DiagRegex.Match(opti);
            if (diag.Success)
            {
                result.DiagLine = diag.Groups[1].Value.Trim();
                var ver = Regex.Match(result.DiagLine, @"ver=([^\s]+) \(([^)]*)\) \(([^)]+)\)");
                if (ver.Success)
                {
                    result.OptiScalerVersion = $"{ver.Groups[1].Value} ({ver.Groups[3].Value})";
                }
                var rt = Regex.Match(result.DiagLine, @"rt_cfg=(\S+)");
                if (rt.Success) result.NrBackend = rt.Groups[1].Value;
            }
            if (Regex.IsMatch(opti, @"amd_fidelityfx_upscaler_dx12\.dll loaded from Opti dll path: [^\r\n]*\\AMDNR\\OptiScaler\\", RegexOptions.IgnoreCase))
            {
                result.FsrLoadedFromAmdnrFolder = true;
            }
            else if (Regex.IsMatch(opti, @"amd_fidelityfx_upscaler_dx12\.dll loaded from Opti dll path: [^\r\n]*\\Bin\\Win64\\OptiScaler\\", RegexOptions.IgnoreCase))
            {
                result.FsrLoadedFromLegacyFolder = true;
            }

            Match? lastSnap = null;
            foreach (Match m in PipelineRegex.Matches(opti))
            {
                lastSnap = m;
            }
            if (lastSnap is not null)
            {
                var snap = lastSnap.Groups[1].Value;
                result.PipelineRuntime = Field(snap, "rt");
                result.PipelinePlacement = Field(snap, "place");
                result.PipelineInput = Field(snap, "in");
                result.PipelineOutput = Field(snap, "out");
                result.PipelineFg = Field(snap, "fg");
                result.PipelineFoveated = snap.Contains("fov=on", StringComparison.OrdinalIgnoreCase);
                result.KeyLines.Add("[AMDNR-PIPELINE-SNAP] " + snap);
            }
            foreach (var line in opti.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Contains("[NR-FIRST-OUTPUT]", StringComparison.Ordinal))
                {
                    var fo = FirstOutputRegex.Match(line);
                    if (fo.Success)
                    {
                        result.NrFirstOutput = $"{fo.Groups[1].Value} @ {fo.Groups[2].Value}";
                    }
                    result.KeyLines.Add(line.Trim());
                }
                else if (line.Contains("[AMDNR-FOVEATED]", StringComparison.Ordinal))
                {
                    var fv = FoveatedRegex.Match(line);
                    if (fv.Success)
                    {
                        result.PipelineFoveated = true;
                        result.KeyLines.Add(line.Trim());
                    }
                }
                else if (line.Contains("[W] ", StringComparison.Ordinal) || line.Contains("[E] ", StringComparison.Ordinal))
                {
                    if (result.ErrorLines.Count < 20) result.ErrorLines.Add(line.Trim());
                }
            }
        }

        var lmxxf = Get(logs, "lmxxf_backend.log");
        if (!string.IsNullOrEmpty(lmxxf))
        {
            var loaded = MochiLoadedRegex.Match(lmxxf);
            if (loaded.Success)
            {
                result.MochiRuntimeLoaded = true;
                result.MochiRuntimeVersion = loaded.Groups[1].Value;
                result.KeyLines.Add(loaded.Value);
            }
            var direct = MochiDirectRegex.Match(lmxxf);
            if (direct.Success)
            {
                result.DirectD3D12Aco = true;
                result.DirectD3D12Resolution = direct.Groups[1].Value;
                result.KeyLines.Add(direct.Value);
            }
        }

        var mochi = Get(logs, "dlssnr_mochi010.log");
        if (!string.IsNullOrEmpty(mochi))
        {
            var net = MochiNetworkRegex.Match(mochi);
            if (net.Success)
            {
                result.MochiModel = net.Groups[1].Value;
                result.MochiNetworkSize = net.Groups[2].Value;
                result.KeyLines.Add(net.Value);
            }
            double? avg = null;
            int? firstFrame = null, lastFrame = null, lastSizeCheck = null;
            foreach (Match tm in MochiTimingRegex.Matches(mochi))
            {
                if (lastFrame is null || int.Parse(tm.Groups[2].Value, CultureInfo.InvariantCulture) >= lastFrame)
                {
                    avg = double.Parse(tm.Groups[3].Value, NumberStyles.Float, CultureInfo.InvariantCulture);
                    firstFrame = int.Parse(tm.Groups[1].Value, CultureInfo.InvariantCulture);
                    lastFrame = int.Parse(tm.Groups[2].Value, CultureInfo.InvariantCulture);
                    result.KeyLines.Add(tm.Value);
                }
            }
            result.MochiGpuMsAvg = avg;
            result.MochiTimingFirstFrame = firstFrame;
            result.MochiTimingLastFrame = lastFrame;
            if (firstFrame is not null) lastSizeCheck = lastFrame;
        }

        var bridge = Get(logs, "amd_bridge.log");
        if (!string.IsNullOrEmpty(bridge))
        {
            foreach (var line in bridge.Replace("\r\n", "\n").Split('\n'))
            {
                if (line.Contains("NR switched", StringComparison.Ordinal) && result.KeyLines.Count < 50)
                {
                    result.KeyLines.Add(line.Trim());
                }
            }
        }

        var crash = Get(logs, "amdnr_crash.log");
        if (!string.IsNullOrEmpty(crash))
        {
            result.CrashLogPresent = true;
        }

        return result;
    }

    private static string? Get(IReadOnlyDictionary<string, string?> logs, string name)
    {
        foreach (var kv in logs)
        {
            if (string.Equals(kv.Key, name, StringComparison.OrdinalIgnoreCase) || kv.Key.EndsWith("__" + name, StringComparison.OrdinalIgnoreCase))
            {
                return kv.Value;
            }
        }
        return null;
    }

    private static string? Field(string snap, string name)
    {
        var m = Regex.Match(snap, $@"(?:^|\s){Regex.Escape(name)}=(\S+)");
        return m.Success ? m.Groups[1].Value : null;
    }
}
