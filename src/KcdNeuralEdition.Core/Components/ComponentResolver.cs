using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;

namespace KcdNeuralEdition.Core.Components;

public static class ComponentResolver
{
    /// <summary>Resolves the component set for a backend + profile. Backends never share components except the KCDDLSS loader core.</summary>
    public static ComponentResolution Resolve(ComponentCatalog catalog, GraphicsBackend backend, ProfileDefinition? profile, GpuInfo? gpu = null)
    {
        var requiredIds = new List<string>();
        var reason = (string?)null;
        var supported = true;

        if (profile is not null && profile.Backend != backend && backend != GraphicsBackend.None)
        {
            supported = false;
            reason = $"Profile '{profile.Key}' belongs to backend {profile.Backend}, not {backend}.";
        }
        else if (backend == GraphicsBackend.Nvidia)
        {
            if (profile?.Key == ProfileKeys.NvidiaNrExperimental)
            {
                supported = false;
                reason = "NVIDIA Neural Rendering experimental profile is not installable in this version (see docs/09-neural-rendering.md).";
            }
            else
            {
                requiredIds.Add("kcddlss-nvidia");
            }
        }
        else if (backend == GraphicsBackend.Amd)
        {
            requiredIds.AddRange(["kcddlss-amd", "amdnr-main", "amdnr-mochi"]);
            if (profile is { RequiresNeuralModel: true })
            {
                requiredIds.Add("mochi-model-weights");
            }
        }
        else
        {
            supported = false;
            reason = "No backend selected.";
        }

        if (profile is not null && !profile.IsInstallableProfile && supported)
        {
            supported = false;
            reason = $"Profile '{profile.Key}' is not installable.";
        }

        if (gpu is not null && profile is not null)
        {
            var status = HardwareSupport.CheckProfileCompatibility(gpu, profile, out var compatReason);
            if (status == CompatibilityStatus.Unsupported)
            {
                supported = false;
                reason = compatReason;
            }
        }

        // Resolve dependencies transitively.
        var ordered = new List<ComponentDefinition>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var id in requiredIds)
        {
            Visit(catalog, id, ordered, seen);
        }

        foreach (var c in ordered)
        {
            if (gpu is not null && c.SupportedHardware.Count > 0 && c.AcquisitionMethod != AcquisitionMethod.ManualAcquisitionRequired)
            {
                if (!c.SupportedHardware.Any(tag => HardwareSupport.MatchesHardwareTag(gpu, tag)))
                {
                    supported = false;
                    reason ??= $"Component '{c.Id}' does not support {gpu.Name}.";
                }
            }
        }

        var userProvided = ordered
            .Select(c => catalog.GetUserArtifact(c.Id))
            .Where(a => a is not null)
            .Select(a => a!)
            .ToList();

        var optional = new List<ComponentDefinition>();
        if (backend == GraphicsBackend.Nvidia && catalog.TryGet("nvidia-dlssnr", out var dlssnr))
        {
            optional.Add(dlssnr);
        }

        return new ComponentResolution
        {
            Backend = backend,
            Required = ordered,
            Optional = optional,
            UserProvided = userProvided,
            SupportsProfile = supported,
            Reason = reason,
        };
    }

    private static void Visit(ComponentCatalog catalog, string id, List<ComponentDefinition> ordered, HashSet<string> seen)
    {
        if (!seen.Add(id))
        {
            return;
        }
        var def = catalog.Get(id);
        foreach (var dep in def.Dependencies)
        {
            Visit(catalog, dep, ordered, seen);
        }
        ordered.Add(def);
    }
}

public sealed record CompatibilityReport
{
    public CompatibilityStatus OverallStatus { get; init; }
    public GraphicsBackend Backend { get; init; }
    public CompatibilityStatus GameStatus { get; init; }
    public CompatibilityStatus GpuStatus { get; init; }
    public CompatibilityStatus ProfileStatus { get; init; }
    public IReadOnlyList<string> Reasons { get; init; } = [];
    public bool CanInstall { get; init; }
    public IReadOnlyList<string> UnavailableFeatures { get; init; } = [];
}

public static class CompatibilityAnalyzer
{
    public static CompatibilityReport Analyze(GameInstallation? game, HardwareSnapshot? hardware, ProfileDefinition? profile)
    {
        var reasons = new List<string>();
        var gpu = hardware?.SelectedGpu;
        var gameStatus = game?.Status ?? CompatibilityStatus.Unknown;
        if (game is null)
        {
            reasons.Add("Game installation was not detected.");
        }
        else if (gameStatus != CompatibilityStatus.Supported)
        {
            reasons.Add($"Game status: {gameStatus} ({game.StatusReason}).");
        }

        HardwareCapabilities caps;
        CompatibilityStatus gpuStatus;
        if (gpu is null)
        {
            gpuStatus = CompatibilityStatus.Unknown;
            caps = new HardwareCapabilities();
            reasons.Add("No GPU selected.");
        }
        else
        {
            caps = HardwareSupport.Analyze(gpu);
            gpuStatus = profile is not null
                ? HardwareSupport.CheckProfileCompatibility(gpu, profile, out _)
                : (caps.DlssSuperResolution || caps.AmdNrCandidate ? CompatibilityStatus.Supported : CompatibilityStatus.Unsupported);
            if (gpuStatus == CompatibilityStatus.Unsupported)
            {
                reasons.Add(caps.Summary);
            }
        }

        var profileStatus = profile is not null && gpu is not null
            ? HardwareSupport.CheckProfileCompatibility(gpu, profile, out var profileReason)
            : CompatibilityStatus.Unknown;
        if (profile is not null && gpu is not null && profileStatus == CompatibilityStatus.Unsupported)
        {
            HardwareSupport.CheckProfileCompatibility(gpu, profile, out var r);
            reasons.Add(r);
        }
        if (profile is not null && !profile.IsInstallableProfile)
        {
            reasons.Add($"Profile '{profile.Key}' is not installable in this version.");
        }

        var overall = Worst(gameStatus, gpuStatus, profileStatus);
        var backend = profile?.Backend ?? ProfileRecommender.BackendFor(gpu);

        var unavailable = new List<string>();
        if (!caps.NvidiaNeuralRendering)
        {
            unavailable.Add("NVIDIA DLSS 5 Neural Rendering (requires GeForce RTX 50 or newer)");
        }
        if (gpu is not null && gpu.Vendor == GpuVendor.Nvidia)
        {
            unavailable.Add("NVIDIA DLSS Frame Generation / Multi Frame Generation (disabled by project policy)");
        }
        if (gpu is not null && gpu.Vendor == GpuVendor.Amd && !caps.AmdNrCandidate)
        {
            unavailable.Add("AMDNR Neural Rendering (outside RDNA 2+ range)");
        }

        return new CompatibilityReport
        {
            OverallStatus = overall,
            Backend = backend,
            GameStatus = gameStatus,
            GpuStatus = gpuStatus,
            ProfileStatus = profileStatus,
            Reasons = reasons,
            CanInstall = gameStatus == CompatibilityStatus.Supported && profile is not null && profile.IsInstallableProfile && gpuStatus != CompatibilityStatus.Unsupported && overall != CompatibilityStatus.Unsupported && overall != CompatibilityStatus.Unknown,
            UnavailableFeatures = unavailable,
        };
    }

    private static CompatibilityStatus Worst(params CompatibilityStatus[] statuses)
    {
        if (statuses.Any(s => s == CompatibilityStatus.Unsupported)) return CompatibilityStatus.Unsupported;
        if (statuses.Any(s => s == CompatibilityStatus.Unknown)) return CompatibilityStatus.Unknown;
        if (statuses.Any(s => s == CompatibilityStatus.Experimental)) return CompatibilityStatus.Experimental;
        if (statuses.All(s => s == CompatibilityStatus.Supported)) return CompatibilityStatus.Supported;
        return CompatibilityStatus.Unknown;
    }
}
