using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.App.ViewModels;

/// <summary>Presentation helpers shared by the view models. All user-visible words come from localization resources.</summary>
public static class UiFormat
{
    public static string StatusKey(CompatibilityStatus s) => s switch
    {
        CompatibilityStatus.Supported => "status.supported",
        CompatibilityStatus.Experimental => "status.experimental",
        CompatibilityStatus.Unsupported => "status.unsupported",
        _ => "status.unknown",
    };

    public static string VerificationKey(VerificationStatus s) => s switch
    {
        VerificationStatus.HardwareVerified => "status.hardwareVerified",
        VerificationStatus.IntegrationTested => "status.integrationTested",
        VerificationStatus.AwaitingHardwareTesting => "status.awaitingHardwareTesting",
        VerificationStatus.Experimental => "status.experimental",
        VerificationStatus.Unsupported => "status.unsupported",
        VerificationStatus.RuntimeVerified => "status.runtimeVerified",
        VerificationStatus.PartiallyWorking => "status.partiallyWorking",
        VerificationStatus.Failed => "status.failed",
        VerificationStatus.Configured => "status.configured",
        VerificationStatus.Installed => "status.installed",
        _ => "status.notTested",
    };

    public static string RunStateKey(RunState s) => s switch
    {
        RunState.RuntimeVerified => "status.runtimeVerified",
        RunState.PartiallyWorking => "status.partiallyWorking",
        RunState.Failed => "status.failed",
        RunState.Configured => "status.configured",
        _ => "status.notTested",
    };

    public static string CaptureSummary(GpuInfo? gpu, DisplayInfo? display, GpuInfo? selected)
    {
        var caps = Core.Compatibility.HardwareSupport.Analyze(selected);
        return caps.Summary;
    }

    public static string ResolutionLine(DisplayInfo? display, ProfileDefinition profile)
    {
        if (display is null || display.Width <= 0)
        {
            return "-";
        }
        if (profile.Backend == GraphicsBackend.Nvidia && profile.Kcddlss.TryGetValue("Mode", out var modeStr))
        {
            var mode = ResolutionCalculator.ParseMode(modeStr);
            var info = ResolutionCalculator.Calculate(display.Width, display.Height, mode);
            var suffix = ResolutionCalculator.IsMeasured(display.Width, display.Height, mode) ? "" : " (estimate)";
            return $"{info.RenderWidth}x{info.RenderHeight} -> {display.Width}x{display.Height}{suffix}";
        }
        if (profile.Backend == GraphicsBackend.Amd)
        {
            var kcdMode = profile.Kcddlss.TryGetValue("Mode", out var am) ? ResolutionCalculator.ParseMode(am) : UpscaleMode.Performance;
            var info = ResolutionCalculator.Calculate(display.Width, display.Height, kcdMode, useNgxTable: false);
            return $"{info.RenderWidth}x{info.RenderHeight} -> {display.Width}x{display.Height} (factor estimate)";
        }
        return $"{display.Width}x{display.Height}";
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes <= 0) return "0 MB";
        if (bytes >= 1024L * 1024 * 1024) return $"{bytes / 1073741824.0:0.0} GB";
        return $"{bytes / 1048576.0:0} MB";
    }

    public static string Localized(LocalizationProxy loc, string key) => loc[key];

    public static string FormatWeightsProblems(LocalizationProxy loc, Core.Components.UserWeightsCheck check)
    {
        var parts = new List<string>();
        parts.AddRange(check.MissingFiles.Select(f => string.Format(loc["components.weightsMissing"], f)));
        parts.AddRange(check.MismatchedFiles.Select(f => string.Format(loc["components.weightsMismatch"], f)));
        return parts.Count == 0 ? loc["neural.preflight.importOk"] : string.Join(", ", parts);
    }
}
