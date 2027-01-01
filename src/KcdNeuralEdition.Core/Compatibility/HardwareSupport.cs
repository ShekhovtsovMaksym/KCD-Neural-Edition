using System.Text.RegularExpressions;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Core.Compatibility;

public sealed record HardwareCapabilities
{
    public bool DlssSuperResolution { get; init; }
    public bool Dlaa { get; init; }
    public bool TransformerModel { get; init; }
    public bool CnnModel { get; init; }
    public bool DlssFrameGeneration { get; init; }
    public bool NvidiaNeuralRendering { get; init; }
    public bool AmdNrCandidate { get; init; }
    public string GpuGeneration { get; init; } = "Unknown";
    public IReadOnlyList<string> Tags { get; init; } = [];
    public string Summary { get; init; } = string.Empty;
}

/// <summary>Maps a detected GPU to backend capabilities. Vendor/device IDs come from DXGI, not from WMI names alone.</summary>
public static partial class HardwareSupport
{
    [GeneratedRegex(@"\bRTX\s*(\d{2})\d{2}", RegexOptions.IgnoreCase)]
    private static partial Regex NvidiaRtxRegex();

    [GeneratedRegex(@"\bRX\s*(\d)\d{3}", RegexOptions.IgnoreCase)]
    private static partial Regex AmdRxRegex();

    [GeneratedRegex(@"\b(Arc|Iris|UHD|HD Graphics)\b", RegexOptions.IgnoreCase)]
    private static partial Regex IntelRegex();

    public static HardwareCapabilities Analyze(GpuInfo? gpu)
    {
        if (gpu is null)
        {
            return new HardwareCapabilities { Summary = "No GPU selected." };
        }

        return gpu.Vendor switch
        {
            GpuVendor.Nvidia => AnalyzeNvidia(gpu),
            GpuVendor.Amd => AnalyzeAmd(gpu),
            GpuVendor.Intel => new HardwareCapabilities
            {
                GpuGeneration = "Intel",
                Tags = ["intel"],
                Summary = "Intel GPU detected. No Intel backend is implemented in this version (KCDDLSS OptiScaler package for Intel is not integrated).",
            },
            _ => new HardwareCapabilities { GpuGeneration = "Other", Summary = "Unsupported GPU vendor." },
        };
    }

    private static HardwareCapabilities AnalyzeNvidia(GpuInfo gpu)
    {
        var m = NvidiaRtxRegex().Match(gpu.Name);
        var series = m.Success ? int.Parse(m.Groups[1].Value) : 0;
        string generation;
        if (series >= 50) generation = "Blackwell (RTX 50)";
        else if (series >= 40) generation = "Ada Lovelace (RTX 40)";
        else if (series >= 30) generation = "Ampere (RTX 30)";
        else if (series >= 20) generation = "Turing (RTX 20)";
        else if (gpu.Name.Contains("GTX", StringComparison.OrdinalIgnoreCase) || gpu.Name.Contains("GeForce", StringComparison.OrdinalIgnoreCase))
        {
            generation = "Legacy GeForce GTX / GT (no RTX)";
            return new HardwareCapabilities
            {
                GpuGeneration = generation,
                Tags = ["nvidia-legacy"],
                Summary = "GeForce GTX/GT cards are not supported by the native NVIDIA DLSS backend. KCDDLSS OptiScaler package for GTX is not part of this version.",
            };
        }
        else
        {
            generation = "Unknown NVIDIA";
        }

        var isRtx = series >= 20;
        var isBlackwell = series >= 50;
        var tags = new List<string>();
        if (isRtx) tags.Add("nvidia-rtx20plus");
        if (series >= 40) tags.Add("nvidia-rtx40plus");
        if (isBlackwell) tags.Add("nvidia-rtx50plus");

        return new HardwareCapabilities
        {
            DlssSuperResolution = isRtx,
            Dlaa = isRtx,
            TransformerModel = isRtx,
            CnnModel = isRtx,
            DlssFrameGeneration = series >= 40,
            NvidiaNeuralRendering = isBlackwell,
            GpuGeneration = generation,
            Tags = tags,
            Summary = isRtx
                ? $"NVIDIA {generation}: native DLSS Super Resolution, DLAA, Transformer and CNN model presets are available through KCDDLSS 2.0.5. DLSS Frame Generation is not used. DLSS 5 Neural Rendering requires RTX 50 (not available on this card)."
                : "NVIDIA GPU does not expose DLSS Super Resolution capabilities.",
        };
    }

    private static HardwareCapabilities AnalyzeAmd(GpuInfo gpu)
    {
        var m = AmdRxRegex().Match(gpu.Name);
        var series = m.Success ? int.Parse(m.Groups[1].Value) : 0;
        string generation;
        bool rdna2Plus;
        if (series >= 9) { generation = "RDNA 4 (RX 9000)"; rdna2Plus = true; }
        else if (series >= 7) { generation = "RDNA 3 (RX 7000)"; rdna2Plus = true; }
        else if (series >= 6) { generation = "RDNA 2 (RX 6000)"; rdna2Plus = true; }
        else if (gpu.DeviceId == 0x7550) { generation = "RDNA 4 (device 0x7550)"; rdna2Plus = true; }
        else { generation = "AMD (older / integrated / unknown)"; rdna2Plus = false; }

        var tags = new List<string>();
        if (rdna2Plus) tags.Add("amd-rdna2plus");
        if (series >= 9) tags.Add("amd-rdna4");

        return new HardwareCapabilities
        {
            AmdNrCandidate = rdna2Plus,
            GpuGeneration = generation,
            Tags = tags,
            Summary = rdna2Plus
                ? $"AMD {generation}: AMDNR 0.3.5.8.32 + FSR 4.1.2 backend candidate. Hardware-verified only on Radeon RX 9070 (RDNA 4) in the earlier reference integration; other models are not re-tested by this project."
                : "AMD GPU is outside the verified RDNA 2/3/4 range of the AMD backend.",
        };
    }

    public static CompatibilityStatus CheckProfileCompatibility(GpuInfo? gpu, ProfileDefinition profile, out string reason)
    {
        if (gpu is null)
        {
            reason = "No GPU selected.";
            return CompatibilityStatus.Unknown;
        }

        var caps = Analyze(gpu);

        if (profile.Backend == GraphicsBackend.Nvidia)
        {
            if (gpu.Vendor != GpuVendor.Nvidia)
            {
                reason = "NVIDIA profile cannot be applied to a non-NVIDIA GPU (backend isolation).";
                return CompatibilityStatus.Unsupported;
            }
            if (profile.Key == ProfileKeys.NvidiaNrExperimental)
            {
                reason = caps.NvidiaNeuralRendering
                    ? "NVIDIA DLSS 5 Neural Rendering is experimental and requires a user-provided NVIDIA runtime; not validated by this project."
                    : $"Not supported on {gpu.Name}: NVIDIA DLSS 5 Neural Rendering requires GeForce RTX 50 (Blackwell) or newer; this card is {caps.GpuGeneration}.";
                return caps.NvidiaNeuralRendering ? CompatibilityStatus.Experimental : CompatibilityStatus.Unsupported;
            }
            if (!caps.DlssSuperResolution)
            {
                reason = "Native NVIDIA DLSS requires GeForce RTX 20 series or newer.";
                return CompatibilityStatus.Unsupported;
            }
            reason = caps.GpuGeneration.Contains("Ampere") || caps.GpuGeneration.Contains("Ada")
                ? "Native DLSS Super Resolution / DLAA supported via KCDDLSS 2.0.5."
                : "Native DLSS Super Resolution / DLAA supported by KCDDLSS 2.0.5; this RTX generation was not physically tested by this project.";
            return CompatibilityStatus.Supported;
        }

        if (profile.Backend == GraphicsBackend.Amd)
        {
            if (gpu.Vendor != GpuVendor.Amd)
            {
                reason = "AMD profile cannot be applied to a non-AMD GPU (backend isolation).";
                return CompatibilityStatus.Unsupported;
            }
            if (!caps.AmdNrCandidate)
            {
                reason = "AMD backend targets RDNA 2/3/4 desktop Radeon cards (RX 6000 and newer).";
                return CompatibilityStatus.Unsupported;
            }
            if (gpu.DeviceId == 0x7550)
            {
                reason = "Hardware-verified on Radeon RX 9070 in the earlier reference integration; this installer awaits physical re-testing.";
                return CompatibilityStatus.Supported;
            }
            reason = "AMDNR/FSR 4 has not been verified on this Radeon model by this project; treated as experimental.";
            return CompatibilityStatus.Experimental;
        }

        reason = "Unknown backend.";
        return CompatibilityStatus.Unsupported;
    }

    public static bool MatchesHardwareTag(GpuInfo? gpu, string tag)
    {
        if (string.Equals(tag, "any", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }
        return Analyze(gpu).Tags.Contains(tag, StringComparer.OrdinalIgnoreCase);
    }
}
