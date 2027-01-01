using System.Globalization;
using System.Text.RegularExpressions;

namespace KcdNeuralEdition.Diagnostics;

public static partial class KcddlssLogParser
{
    private static readonly string[] ModeNames = ["Performance", "Balanced", "Quality", "UltraPerformance", "UltraQuality", "Native", "DLAA"];

    [GeneratedRegex(@"^\d{1,2}:\d{2}:\d{2}(\.\d+)?\s+KCD DLSS\s+(\S+)", RegexOptions.Multiline)]
    private static partial Regex SessionHeaderRegex();

    [GeneratedRegex(@"env: adapter 0: ""([^""]+)"", vendor (0x[0-9a-fA-F]+), device (0x[0-9a-fA-F]+), (\d+) MB")]
    private static partial Regex AdapterRegex();

    [GeneratedRegex(@"NGX provider from KCDDLSS\.ini NgxDll: (.+)$", RegexOptions.Multiline)]
    private static partial Regex NgxDllRegex();

    [GeneratedRegex(@"NGX core from the driver: (.+)$", RegexOptions.Multiline)]
    private static partial Regex DriverNgxRegex();

    [GeneratedRegex(@"NVSDK_NGX_D3D11_Init_ProjectID: result (0x[0-9a-fA-F]+)")]
    private static partial Regex NgxInitRegex();

    [GeneratedRegex(@"NGX exports: .*Create/Release/Evaluate yes")]
    private static partial Regex NgxExportsRegex();

    [GeneratedRegex(@"config: KCDDLSS\.ini .*?Mode (-?\d+) \(-1 auto\), Preset (\d+)/\d+")]
    private static partial Regex ConfigLineRegex();

    [GeneratedRegex(@"config: KCDDLSS\.ini .*?NgxDll ""([^""]*)""")]
    private static partial Regex ConfigNgxDllRegex();

    [GeneratedRegex(@"exec\(ini\): mode (\w+): native (\d+)x(\d+) -> render (\d+)x(\d+)")]
    private static partial Regex ModeAppliedRegex();

    [GeneratedRegex(@"dlss: render preset (\w+): this mode gets preset (\w+) \(value (\d+)\)")]
    private static partial Regex PresetRegex();

    [GeneratedRegex(@"dlss: CreateFeature (\d+)x(\d+) -> (\d+)x(\d+) ([A-Za-z]+)(?: \(as Quality\))?, flags (0x[0-9a-fA-F]+): result (0x[0-9a-fA-F]+)")]
    private static partial Regex CreateFeatureRegex();

    [GeneratedRegex(@"dlss: (\d+) frames upscaled so far, (\d+) errors")]
    private static partial Regex FramesRegex();

    private static readonly Regex FallbackRegex = new(
        @"no NGX core found|upscaler unavailable|no upscaler|falling back|fallback to|unsupported GPU|not supported|NVSDK_NGX_D3D11_Init_ProjectID: result 0xbad|CreateFeature .* result 0xbad|device removed|DXGI_ERROR_DEVICE_REMOVED",
        RegexOptions.IgnoreCase | RegexOptions.Compiled);

    public static KcddlssLogAnalysis Parse(string? logText)
    {
        var result = new KcddlssLogAnalysis();
        if (string.IsNullOrWhiteSpace(logText))
        {
            return result;
        }
        result.LogPresent = true;

        // Use only the last session in the file (KCDDLSS writes a fresh header per game start in some builds).
        var headers = SessionHeaderRegex().Matches(logText);
        var session = logText;
        if (headers.Count > 0)
        {
            var last = headers[^1];
            result.PluginVersion = last.Groups[2].Value;
            session = logText[last.Index..];
        }

        var lines = session.Replace("\r\n", "\n").Split('\n');
        foreach (var raw in lines)
        {
            var line = raw.TrimEnd();
            if (line.Length == 0)
            {
                continue;
            }

            if (AdapterRegex().Match(line) is { Success: true } am)
            {
                result.AdapterName ??= am.Groups[1].Value;
                result.AdapterVendorId ??= am.Groups[2].Value.ToLowerInvariant();
                result.AdapterDeviceId ??= am.Groups[3].Value.ToLowerInvariant();
                result.AdapterVramMb ??= int.Parse(am.Groups[4].Value, CultureInfo.InvariantCulture);
                result.KeyLines.Add(line);
                continue;
            }

            if (NgxDllRegex().Match(line) is { Success: true } nm)
            {
                result.NgxProviderFromIni = true;
                result.NgxProviderPath = nm.Groups[1].Value.Trim();
                result.KeyLines.Add(line);
                continue;
            }
            if (DriverNgxRegex().Match(line) is { Success: true } dm)
            {
                result.NgxFromDriver = true;
                result.NgxProviderPath ??= dm.Groups[1].Value.Trim();
                result.KeyLines.Add(line);
                continue;
            }
            if (NgxInitRegex().Match(line) is { Success: true } im)
            {
                result.NgxInitResult = im.Groups[1].Value.ToLowerInvariant();
                result.KeyLines.Add(line);
                continue;
            }
            if (NgxExportsRegex().IsMatch(line))
            {
                result.NgxExportsOk = true;
                result.KeyLines.Add(line);
                continue;
            }
            if (ConfigLineRegex().Match(line) is { Success: true } cm)
            {
                var modeIdx = int.Parse(cm.Groups[1].Value, CultureInfo.InvariantCulture);
                result.ConfiguredMode = modeIdx switch
                {
                    -1 => "Auto",
                    >= 0 and < 7 => ModeNames[modeIdx],
                    _ => $"Unknown({modeIdx})",
                };
                result.ConfiguredPresetIndex = int.Parse(cm.Groups[2].Value, CultureInfo.InvariantCulture);
                result.KeyLines.Add(line);
                continue;
            }
            if (ConfigNgxDllRegex().Match(line) is { Success: true } cn && !string.IsNullOrEmpty(cn.Groups[1].Value))
            {
                result.NgxProviderPath ??= cn.Groups[1].Value;
                continue;
            }
            if (ModeAppliedRegex().Match(line) is { Success: true } ma)
            {
                result.AppliedMode = ma.Groups[1].Value;
                result.NativeWidth = int.Parse(ma.Groups[2].Value, CultureInfo.InvariantCulture);
                result.NativeHeight = int.Parse(ma.Groups[3].Value, CultureInfo.InvariantCulture);
                result.RenderWidth = int.Parse(ma.Groups[4].Value, CultureInfo.InvariantCulture);
                result.RenderHeight = int.Parse(ma.Groups[5].Value, CultureInfo.InvariantCulture);
                result.KeyLines.Add(line);
                continue;
            }
            if (PresetRegex().Match(line) is { Success: true } pm)
            {
                result.RenderPresetKind = pm.Groups[1].Value;
                result.RenderPresetLetter = pm.Groups[2].Value;
                result.KeyLines.Add(line);
                continue;
            }
            if (CreateFeatureRegex().Match(line) is { Success: true } fm)
            {
                result.RenderWidth ??= int.Parse(fm.Groups[1].Value, CultureInfo.InvariantCulture);
                result.RenderHeight ??= int.Parse(fm.Groups[2].Value, CultureInfo.InvariantCulture);
                result.OutputWidth = int.Parse(fm.Groups[3].Value, CultureInfo.InvariantCulture);
                result.OutputHeight = int.Parse(fm.Groups[4].Value, CultureInfo.InvariantCulture);
                result.FeatureMode = fm.Groups[5].Value;
                result.FeatureFlags = fm.Groups[6].Value.ToLowerInvariant();
                result.FeatureResult = fm.Groups[7].Value.ToLowerInvariant();
                result.FeatureCreated = result.FeatureResult == "0x1";
                result.KeyLines.Add(line);
                continue;
            }
            if (FramesRegex().Match(line) is { Success: true } um)
            {
                result.FramesUpscaled = int.Parse(um.Groups[1].Value, CultureInfo.InvariantCulture);
                result.Errors = int.Parse(um.Groups[2].Value, CultureInfo.InvariantCulture);
                result.KeyLines.Add(line);
                continue;
            }
            if (line.Contains("evaluated and copied to the target", StringComparison.Ordinal))
            {
                result.FirstFrameCopied = true;
                if (result.KeyLines.Count < 60) result.KeyLines.Add(line);
                continue;
            }
            if (line.Contains("motion blur: drawn after the upscaler", StringComparison.Ordinal))
            {
                result.MotionBlurAfterUpscaler = true;
                continue;
            }
            if (line.Contains("MM_AdvancedGraphics.xml patched", StringComparison.Ordinal))
            {
                result.MenuPatched = true;
                continue;
            }
            if (Regex.IsMatch(line, @"frame ?gen(eration)?\b.*\b(on|enabled|active|2x|3x|4x)\b", RegexOptions.IgnoreCase) &&
                !line.Contains("disabled", StringComparison.OrdinalIgnoreCase) && !line.Contains("off", StringComparison.OrdinalIgnoreCase))
            {
                result.FrameGenerationActivitySeen = true;
                result.KeyLines.Add(line);
            }

            if (line.Contains("result 0x", StringComparison.OrdinalIgnoreCase) &&
                !line.Contains("result 0x1", StringComparison.OrdinalIgnoreCase) &&
                !line.Contains("result 0xbad00010", StringComparison.OrdinalIgnoreCase))
            {
                result.ErrorLines.Add(line);
            }
            else if (Regex.IsMatch(line, @"\b(error|failed|failure)\b", RegexOptions.IgnoreCase) &&
                     !line.Contains("0 errors", StringComparison.OrdinalIgnoreCase) &&
                     !line.Contains("result 0x1", StringComparison.OrdinalIgnoreCase))
            {
                result.ErrorLines.Add(line);
            }

            if (FallbackRegex.IsMatch(line))
            {
                if (line.Contains("CreateFeature", StringComparison.Ordinal) && line.Contains("result 0x1", StringComparison.Ordinal))
                {
                    // success line mentioning nothing bad
                }
                else
                {
                    result.FallbackDetected = true;
                    result.FallbackReasons.Add(line);
                }
            }
        }

        return result;
    }
}
