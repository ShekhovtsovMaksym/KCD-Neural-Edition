using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Resources;

namespace KcdNeuralEdition.Core.Profiles;

public sealed class ProfileCatalog
{
    private readonly Dictionary<string, ProfileDefinition> _byKey;

    public IReadOnlyList<ProfileDefinition> Profiles { get; }
    public string Project { get; }
    public string Version { get; }

    private ProfileCatalog(IReadOnlyList<ProfileDefinition> profiles, string project, string version)
    {
        Profiles = profiles;
        Project = project;
        Version = version;
        _byKey = profiles.ToDictionary(p => p.Key, StringComparer.OrdinalIgnoreCase);
    }

    public static ProfileCatalog LoadEmbedded() => Load(EmbeddedResources.CatalogJson);

    public static ProfileCatalog Load(string json)
    {
        var file = JsonUtil.Deserialize<ProfileCatalogFile>(json) ?? throw new InvalidOperationException("Profile catalog JSON is invalid.");
        if (file.Schema != 1)
        {
            throw new InvalidOperationException($"Unsupported profile catalog schema {file.Schema}.");
        }
        Validate(file);
        return new ProfileCatalog(file.Profiles, file.Project, file.Version);
    }

    public static void Validate(ProfileCatalogFile file)
    {
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var codes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in file.Profiles)
        {
            if (string.IsNullOrWhiteSpace(p.Key) || !keys.Add(p.Key))
            {
                throw new InvalidOperationException($"Duplicate or empty profile key '{p.Key}'.");
            }
            if (string.IsNullOrWhiteSpace(p.Code) || !codes.Add(p.Code))
            {
                throw new InvalidOperationException($"Duplicate or empty profile code '{p.Code}'.");
            }
            if (p.Backend == GraphicsBackend.None)
            {
                throw new InvalidOperationException($"Profile '{p.Key}' has no backend.");
            }
            if (p.FrameGeneration)
            {
                throw new InvalidOperationException($"Profile '{p.Key}' enables Frame Generation, which is forbidden by project policy.");
            }
            if (p.Backend == GraphicsBackend.Nvidia && p.Kcddlss.TryGetValue("FrameGeneration", out var fg) && fg != "0")
            {
                throw new InvalidOperationException($"NVIDIA profile '{p.Key}' must keep FrameGeneration = 0.");
            }
            if (p.Backend == GraphicsBackend.Nvidia && p.Kcddlss.ContainsKey("NgxDll"))
            {
                throw new InvalidOperationException($"NVIDIA profile '{p.Key}' must not force an AMD NGX provider (NgxDll).");
            }
            if (p.Backend == GraphicsBackend.Amd && p.Kcddlss.TryGetValue("NgxDll", out var ngx) && !ngx.StartsWith("AMDNR\\", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"AMD profile '{p.Key}' must use AMDNR as NGX provider.");
            }
            if (p.Backend == GraphicsBackend.Amd && p.Kcddlss.TryGetValue("FrameGeneration", out var afg) && afg != "0")
            {
                throw new InvalidOperationException($"AMD profile '{p.Key}' must keep FrameGeneration = 0.");
            }
            if (p.Backend == GraphicsBackend.Amd && p.Amdnr.TryGetValue("FrameGen.Enabled", out var en) && !string.Equals(en, "false", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException($"AMD profile '{p.Key}' must keep FrameGen.Enabled = false.");
            }
        }
    }

    /// <summary>Returns a new catalog that additionally contains validated user profiles.</summary>
    public ProfileCatalog WithAdditional(IEnumerable<ProfileDefinition> additional)
    {
        var all = Profiles.Concat(additional).ToList();
        var file = new ProfileCatalogFile { Schema = 1, Project = Project, Version = Version, Profiles = all };
        Validate(file);
        return new ProfileCatalog(all, Project, Version);
    }

    public ProfileDefinition? Find(string key) => _byKey.TryGetValue(key ?? string.Empty, out var p) ? p : null;

    public ProfileDefinition Get(string key) => Find(key) ?? throw new KeyNotFoundException($"Profile '{key}' was not found.");

    public IReadOnlyList<ProfileDefinition> ForBackend(GraphicsBackend backend) => Profiles.Where(p => p.Backend == backend).ToList();

    public IReadOnlyList<ProfileDefinition> InstallableForBackend(GraphicsBackend backend)
        => Profiles.Where(p => p.Backend == backend && p.IsInstallableProfile && !p.IsExperimental).ToList();
}

public static class ProfileRecommender
{
    /// <summary>Recommended profile for a GPU and display. Returns null when no installable profile exists.</summary>
    public static ProfileDefinition? Recommend(ProfileCatalog catalog, GpuInfo? gpu, DisplayInfo? display)
    {
        if (gpu is null)
        {
            return null;
        }

        var backend = BackendFor(gpu);
        var width = display?.Width ?? 1920;
        var height = display?.Height ?? 1080;

        if (backend == GraphicsBackend.Nvidia)
        {
            // The default KCDDLSS choice: Quality up to 1440p-class displays, Performance for 4K and wider.
            var pixels = (long)width * height;
            if (pixels >= 3840L * 2160L)
            {
                return catalog.Find(ProfileKeys.NvidiaPerformance) ?? catalog.Find(ProfileKeys.NvidiaQuality);
            }
            return catalog.Find(ProfileKeys.NvidiaQuality);
        }

        if (backend == GraphicsBackend.Amd)
        {
            // RX 9070 (RDNA 4) reference recommendation: full NR Before Upscaling at 4K-class displays.
            // Lighter Foveated NR is recommended for lower VRAM / RX 7000/6000 class hardware.
            if (gpu.VendorId == 0x1002 && gpu.DeviceId == 0x7550 && (long)width * height >= 3840L * 2160L)
            {
                return catalog.Find(ProfileKeys.AmdQuality);
            }
            return catalog.Find(ProfileKeys.AmdFoveated) ?? catalog.Find(ProfileKeys.AmdFsrOnly);
        }

        return null;
    }

    public static GraphicsBackend BackendFor(GpuInfo? gpu)
    {
        if (gpu is null)
        {
            return GraphicsBackend.None;
        }
        return gpu.Vendor switch
        {
            GpuVendor.Nvidia => GraphicsBackend.Nvidia,
            GpuVendor.Amd => GraphicsBackend.Amd,
            _ => GraphicsBackend.None,
        };
    }
}
