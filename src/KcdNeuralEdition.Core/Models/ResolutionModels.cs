namespace KcdNeuralEdition.Core.Models;

public enum UpscaleMode
{
    Native = 0,
    DLAA = 1,
    UltraQuality = 2,
    Quality = 3,
    Balanced = 4,
    Performance = 5,
    UltraPerformance = 6,
}

public sealed record ResolutionInfo
{
    public int DisplayWidth { get; init; }
    public int DisplayHeight { get; init; }
    public UpscaleMode Mode { get; init; }
    public int RenderWidth { get; init; }
    public int RenderHeight { get; init; }
    public double RenderScale => DisplayWidth == 0 ? 0 : Math.Round((double)RenderWidth / DisplayWidth, 4);
    public string ModeName => ResolutionCalculator.ToKcddlssModeName(Mode);
    public bool IsUpscaling => Mode is not (UpscaleMode.Native or UpscaleMode.DLAA);
}

/// <summary>
/// KCDDLSS 2.0.5 render-size model.
/// Standard modes ask NVIDIA NGX for optimal settings; the documented factors (Performance 2.0, Balanced 1.72,
/// Quality 1.5, Ultra Performance 3.0) reproduce NGX results for common 16:9 sizes.
/// UltraQuality is KCDDLSS's own mode with an 83% render scale; DLAA and Native render at output size.
/// </summary>
public static class ResolutionCalculator
{
    public static readonly int[] SupportedDisplayWidths = [1280, 1920, 2560, 3440, 3840];

    public static string ToKcddlssModeName(UpscaleMode mode) => mode switch
    {
        UpscaleMode.Native => "Native",
        UpscaleMode.DLAA => "DLAA",
        UpscaleMode.UltraQuality => "UltraQuality",
        UpscaleMode.Quality => "Quality",
        UpscaleMode.Balanced => "Balanced",
        UpscaleMode.Performance => "Performance",
        UpscaleMode.UltraPerformance => "UltraPerformance",
        _ => "Native",
    };

    public static UpscaleMode ParseMode(string? value) => (value ?? string.Empty).Trim().ToLowerInvariant() switch
    {
        "native" or "off" => UpscaleMode.Native,
        "dlaa" => UpscaleMode.DLAA,
        "ultraquality" or "ultra-quality" or "ultra_quality" => UpscaleMode.UltraQuality,
        "quality" => UpscaleMode.Quality,
        "balanced" => UpscaleMode.Balanced,
        "performance" => UpscaleMode.Performance,
        "ultraperformance" or "ultra-performance" or "ultraperf" => UpscaleMode.UltraPerformance,
        _ => UpscaleMode.Native,
    };

    /// <summary>Documented KCDDLSS/NGX divisors.</summary>
    public static double FactorFor(UpscaleMode mode) => mode switch
    {
        UpscaleMode.Performance => 2.0,
        UpscaleMode.Balanced => 1.72,
        UpscaleMode.Quality => 1.5,
        UpscaleMode.UltraPerformance => 3.0,
        UpscaleMode.UltraQuality => 1.0 / 0.83,
        _ => 1.0,
    };

    /// <summary>
    /// Computes the expected render resolution. For <paramref name="useNgxTable"/> the result is adjusted to the
    /// measured RTX 3070 / KCDDLSS 2.0.5 values for 16:9 displays; otherwise the generic KCDDLSS factor table is used.
    /// </summary>
    public static ResolutionInfo Calculate(int displayWidth, int displayHeight, UpscaleMode mode, bool useNgxTable = true)
    {
        if (displayWidth <= 0 || displayHeight <= 0)
        {
            return new ResolutionInfo { DisplayWidth = 0, DisplayHeight = 0, Mode = mode };
        }

        if (mode is UpscaleMode.Native or UpscaleMode.DLAA)
        {
            return new ResolutionInfo { DisplayWidth = displayWidth, DisplayHeight = displayHeight, Mode = mode, RenderWidth = displayWidth, RenderHeight = displayHeight };
        }

        if (mode == UpscaleMode.UltraQuality)
        {
            // KCDDLSS: rw = (UINT)((float)nw / (1/0.83) + 0.5f)
            var rw = (int)(displayWidth / FactorFor(mode) + 0.5f);
            var rh = (int)(displayHeight / FactorFor(mode) + 0.5f);
            return new ResolutionInfo { DisplayWidth = displayWidth, DisplayHeight = displayHeight, Mode = mode, RenderWidth = rw, RenderHeight = rh };
        }

        if (useNgxTable && TryNgxTable(displayWidth, displayHeight, mode, out var known))
        {
            return new ResolutionInfo { DisplayWidth = displayWidth, DisplayHeight = displayHeight, Mode = mode, RenderWidth = known.width, RenderHeight = known.height };
        }

        // Generic KCDDLSS factor table fallback (same formula KCDDLSS uses when NGX is not initialised).
        var factor = FactorFor(mode);
        var gw = (int)(displayWidth / factor + 0.5f);
        var gh = (int)(displayHeight / factor + 0.5f);
        // NGX sizes are even numbers; round to nearest even, never below 640x480 where possible.
        gw = Math.Max(2, (gw + 1) / 2 * 2);
        gh = Math.Max(2, (gh + 1) / 2 * 2);
        return new ResolutionInfo { DisplayWidth = displayWidth, DisplayHeight = displayHeight, Mode = mode, RenderWidth = gw, RenderHeight = gh };
    }

    /// <summary>
    /// Measured KCDDLSS 2.0.5 / NVIDIA NGX optimal sizes on RTX 3070 at 1920x1080 (earlier private RTX 3070 main-menu runs).
    /// Other display sizes use the documented KCDDLSS factor table and are flagged as estimates by the UI.
    /// </summary>
    private static bool TryNgxTable(int w, int h, UpscaleMode mode, out (int width, int height) size)
    {
        size = default;
        if (w == 1920 && h == 1080)
        {
            size = mode switch
            {
                UpscaleMode.Quality => (1280, 720),
                UpscaleMode.Balanced => (1114, 626),
                UpscaleMode.Performance => (960, 540),
                UpscaleMode.UltraPerformance => (640, 360),
                _ => default,
            };
        }
        return size != default;
    }

    /// <summary>True when the render size is a measured value rather than a factor-table estimate.</summary>
    public static bool IsMeasured(int displayWidth, int displayHeight, UpscaleMode mode)
        => mode is UpscaleMode.Native or UpscaleMode.DLAA or UpscaleMode.UltraQuality || TryNgxTable(displayWidth, displayHeight, mode, out _);
}

/// <summary>Resolution summary reported by the app for a profile and display.</summary>
public sealed record ProfileResolutionSummary
{
    public required ResolutionInfo Upscaling { get; init; }
    public string NeuralRenderingResolution { get; init; } = "N/A";
    public string ActualNeuralNetworkResolution { get; init; } = "N/A";
    public string UpscalingAlgorithm { get; init; } = string.Empty;
    public string NeuralRuntime { get; init; } = "N/A";
    public bool FrameGeneration { get; init; }
}
