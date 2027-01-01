using System.Text.Json.Serialization;

namespace KcdNeuralEdition.Core.Models;

/// <summary>A graphics configuration profile (GPU-backend specific, hardware independent).</summary>
public sealed record ProfileDefinition
{
    /// <summary>Stable CLI key, e.g. <c>nvidia-quality</c>.</summary>
    public required string Key { get; init; }
    /// <summary>Public profile code, e.g. <c>NVIDIA-03</c>.</summary>
    public string Code { get; init; } = string.Empty;
    public required string Name { get; init; }
    public required string Description { get; init; }
    public GraphicsBackend Backend { get; init; }
    public bool IsRecommended { get; init; }
    public bool IsExperimental { get; init; }
    public bool IsCustom { get; init; }
    public bool RequiresNeuralModel { get; init; }
    public bool RequiresRestart { get; init; }
    public bool FrameGeneration { get; init; }
    /// <summary>Relative visual quality score, 100 = best. Presentation only.</summary>
    public int RelativeQuality { get; init; }
    /// <summary>Relative GPU load score, 1 = lightest. Presentation only; not a benchmark promise.</summary>
    public int RelativeLoad { get; init; }
    public string Upscaler { get; init; } = string.Empty;
    public string NeuralRendering { get; init; } = string.Empty;
    public IReadOnlyList<string> KnownLimitations { get; init; } = [];
    public VerificationStatus Verification { get; init; }
    public IReadOnlyDictionary<string, string> Kcddlss { get; init; } = new Dictionary<string, string>();
    public IReadOnlyDictionary<string, string> Amdnr { get; init; } = new Dictionary<string, string>();
    /// <summary>When true, the profile can be applied to the game directory once the backend is installed.</summary>
    public bool IsInstallableProfile { get; init; } = true;
}

public sealed record ProfileCatalogFile
{
    public int Schema { get; init; } = 1;
    public string Project { get; init; } = string.Empty;
    public string Version { get; init; } = string.Empty;
    public List<ProfileDefinition> Profiles { get; init; } = [];
}

public static class ProfileKeys
{
    // NVIDIA
    public const string NvidiaDlaa = "nvidia-dlaa";
    public const string NvidiaUltraQuality = "nvidia-ultra-quality";
    public const string NvidiaQuality = "nvidia-quality";
    public const string NvidiaBalanced = "nvidia-balanced";
    public const string NvidiaPerformance = "nvidia-performance";
    public const string NvidiaUltraPerformance = "nvidia-ultra-performance";
    public const string NvidiaCustom = "nvidia-custom";
    public const string NvidiaNrExperimental = "nvidia-nr-experimental";
    // AMD
    public const string AmdFsrOnly = "amd-fsr-only";
    public const string AmdQuality = "amd-quality";
    public const string AmdFoveated = "amd-foveated";
    public const string AmdAfterUpscaling = "amd-after-upscaling";
    public const string AmdCustom = "amd-custom";
}
