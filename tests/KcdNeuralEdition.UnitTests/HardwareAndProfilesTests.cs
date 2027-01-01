using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Infrastructure.Platform;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class HardwareAndProfilesTests
{
    public static GpuInfo Gpu(string name, uint vendor, uint device, long vramMb = 8192, bool software = false) => new()
    {
        Name = name, VendorId = vendor, DeviceId = device, DedicatedVideoMemoryBytes = vramMb * 1024 * 1024, IsSoftware = software, AdapterIndex = 0, AdapterLuid = 1,
    };

    public static readonly GpuInfo Rtx3070 = Gpu("NVIDIA GeForce RTX 3070", 0x10DE, 0x2488);
    public static readonly GpuInfo Rtx4070 = Gpu("NVIDIA GeForce RTX 4070", 0x10DE, 0x2786, 12288);
    public static readonly GpuInfo Rtx5090 = Gpu("NVIDIA GeForce RTX 5090", 0x10DE, 0x2B85, 32768);
    public static readonly GpuInfo Gtx1060 = Gpu("NVIDIA GeForce GTX 1060 6GB", 0x10DE, 0x1C03, 6144);
    public static readonly GpuInfo Rx9070 = Gpu("AMD Radeon RX 9070", 0x1002, 0x7550, 16191);
    public static readonly GpuInfo Rx6700 = Gpu("AMD Radeon RX 6700 XT", 0x1002, 0x73DF, 12288);
    public static readonly GpuInfo IntelIris = Gpu("Intel(R) Iris(R) Xe Graphics", 0x8086, 0x46A6, 128);

    [Fact]
    public void MultipleGpuSelection_PrefersDiscreteAdapter()
    {
        var gpus = new[]
        {
            Gpu("Intel(R) UHD Graphics 770", 0x8086, 0x4680, 128) with { AdapterIndex = 0, AdapterLuid = 10 },
            Rtx3070 with { AdapterIndex = 1, AdapterLuid = 20 },
            Gpu("Microsoft Basic Render Driver", 0x1414, 0x008C, 0, software: true) with { AdapterIndex = 2, AdapterLuid = 30 },
        };
        var selected = DxgiGpuDetector.SelectDefault(gpus, null);
        Assert.NotNull(selected);
        Assert.Equal(0x10DEu, selected!.VendorId);
        // Preferred adapter LUID is honoured
        var preferred = DxgiGpuDetector.SelectDefault(gpus, "10");
        Assert.Equal(0x8086u, preferred!.VendorId);
        // Unknown LUID falls back to discrete GPU
        Assert.Equal(0x10DEu, DxgiGpuDetector.SelectDefault(gpus, "999")!.VendorId);
    }

    [Fact]
    public void GpuOverrideParsing_SupportsSeveralAdapters()
    {
        var gpus = SystemInfoProvider.ParseGpuOverrides("intel:0x4680:Intel UHD Graphics 770:128;nvidia:0x2488:NVIDIA GeForce RTX 3070:8192");
        Assert.Equal(2, gpus.Count);
        Assert.Equal(GpuVendor.Intel, gpus[0].Vendor);
        Assert.Equal(GpuVendor.Nvidia, gpus[1].Vendor);
        Assert.Equal(0x2488u, gpus[1].DeviceId);
        Assert.Equal(8192, gpus[1].DedicatedVideoMemoryMb);
    }

    [Fact]
    public void Capabilities_AreDerivedFromVendorIdAndGeneration()
    {
        var rtx = HardwareSupport.Analyze(Rtx3070);
        Assert.True(rtx.DlssSuperResolution);
        Assert.True(rtx.Dlaa);
        Assert.True(rtx.TransformerModel);
        Assert.True(rtx.CnnModel);
        Assert.False(rtx.NvidiaNeuralRendering);
        Assert.False(rtx.DlssFrameGeneration);
        Assert.Contains("nvidia-rtx20plus", rtx.Tags);

        var rtx50 = HardwareSupport.Analyze(Rtx5090);
        Assert.True(rtx50.NvidiaNeuralRendering);
        Assert.True(rtx50.DlssFrameGeneration);
        Assert.Contains("nvidia-rtx50plus", rtx50.Tags);

        var gtx = HardwareSupport.Analyze(Gtx1060);
        Assert.False(gtx.DlssSuperResolution);
        Assert.Contains("nvidia-legacy", gtx.Tags);

        var amd = HardwareSupport.Analyze(Rx9070);
        Assert.True(amd.AmdNrCandidate);
        Assert.Contains("amd-rdna4", amd.Tags);
        Assert.Contains("amd-rdna2plus", amd.Tags);

        var intel = HardwareSupport.Analyze(IntelIris);
        Assert.False(intel.DlssSuperResolution);
        Assert.False(intel.AmdNrCandidate);
    }

    [Fact]
    public void Catalog_LoadsAndIsValid_AllProfilesRespectPolicy()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        Assert.True(catalog.Profiles.Count >= 13);
        Assert.All(catalog.Profiles, p => Assert.False(p.FrameGeneration));
        // NVIDIA profiles never force NgxDll; AMD profiles always use AMDNR as provider
        foreach (var n in catalog.ForBackend(GraphicsBackend.Nvidia))
        {
            Assert.False(n.Kcddlss.ContainsKey("NgxDll"));
            Assert.Equal("0", n.Kcddlss["FrameGeneration"]);
        }
        foreach (var a in catalog.ForBackend(GraphicsBackend.Amd))
        {
            Assert.Equal(@"AMDNR\OptiScaler.dll", a.Kcddlss["NgxDll"]);
            Assert.Equal("false", a.Amdnr["FrameGen.Enabled"]);
            Assert.Equal("false", a.Amdnr["DlssNr.AmdFinalImage"]);
        }
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaDlaa));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaUltraQuality));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaQuality));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaBalanced));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaPerformance));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaUltraPerformance));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaCustom));
        Assert.NotNull(catalog.Find(ProfileKeys.NvidiaNrExperimental));
        Assert.NotNull(catalog.Find(ProfileKeys.AmdFsrOnly));
        Assert.NotNull(catalog.Find(ProfileKeys.AmdQuality));
        Assert.NotNull(catalog.Find(ProfileKeys.AmdFoveated));
        Assert.NotNull(catalog.Find(ProfileKeys.AmdAfterUpscaling));
        Assert.NotNull(catalog.Find(ProfileKeys.AmdCustom));
    }

    [Fact]
    public void AMDProfiles_CarryAllReferenceManagedSettings()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var quality = catalog.Get(ProfileKeys.AmdQuality);
        Assert.Equal("ffx_12", quality.Amdnr["Upscalers.Dx11Upscaler"]);
        Assert.Equal("AMDNR\\OptiScaler", quality.Amdnr["Libraries.OptiDllPath"]);
        Assert.Equal("true", quality.Amdnr["DlssNr.Enabled"]);
        Assert.Equal("mochizuki", quality.Amdnr["DlssNr.NrBackend"]);
        Assert.Equal("pre", quality.Amdnr["DlssNr.AmdPlacement"]);
        Assert.Equal("100", quality.Amdnr["DlssNr.AmdModelScale"]);
        Assert.Equal("1", quality.Amdnr["DlssNr.Passes"]);
        Assert.Equal("false", quality.Amdnr["DlssNr.AmdFoveatedNr"]);
        Assert.Equal(50, quality.Amdnr.Count);
        Assert.Equal("post", catalog.Get(ProfileKeys.AmdAfterUpscaling).Amdnr["DlssNr.AmdPlacement"]);
        Assert.Equal("true", catalog.Get(ProfileKeys.AmdFoveated).Amdnr["DlssNr.AmdFoveatedNr"]);
        Assert.Equal("false", catalog.Get(ProfileKeys.AmdFsrOnly).Amdnr["DlssNr.Enabled"]);
        // Balanced/Performance (Mochi 85/70%) are intentionally not offered as profiles
        Assert.DoesNotContain(catalog.Profiles, p => p.Key.Contains("balanced") && p.Backend == GraphicsBackend.Amd);
        Assert.DoesNotContain(catalog.Profiles, p => p.Key.Contains("performance") && p.Backend == GraphicsBackend.Amd);
    }

    [Theory]
    [InlineData("nvidia-dlaa", "NVIDIA GeForce RTX 3070", CompatibilityStatus.Supported)]
    [InlineData("nvidia-quality", "NVIDIA GeForce RTX 3070", CompatibilityStatus.Supported)]
    [InlineData("nvidia-nr-experimental", "NVIDIA GeForce RTX 3070", CompatibilityStatus.Unsupported)]
    [InlineData("nvidia-nr-experimental", "NVIDIA GeForce RTX 5090", CompatibilityStatus.Experimental)]
    [InlineData("nvidia-quality", "NVIDIA GeForce GTX 1060 6GB", CompatibilityStatus.Unsupported)]
    [InlineData("nvidia-quality", "AMD Radeon RX 9070", CompatibilityStatus.Unsupported)]
    [InlineData("amd-quality", "AMD Radeon RX 9070", CompatibilityStatus.Supported)]
    [InlineData("amd-foveated", "AMD Radeon RX 6700 XT", CompatibilityStatus.Experimental)]
    [InlineData("amd-quality", "NVIDIA GeForce RTX 3070", CompatibilityStatus.Unsupported)]
    [InlineData("amd-quality", "Intel(R) Iris(R) Xe Graphics", CompatibilityStatus.Unsupported)]
    public void ProfileCompatibility_Matrix(string profileKey, string gpuName, CompatibilityStatus expected)
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var gpu = gpuName switch
        {
            "NVIDIA GeForce RTX 3070" => Rtx3070,
            "NVIDIA GeForce RTX 5090" => Rtx5090,
            "NVIDIA GeForce GTX 1060 6GB" => Gtx1060,
            "AMD Radeon RX 9070" => Rx9070,
            "AMD Radeon RX 6700 XT" => Rx6700,
            _ => IntelIris,
        };
        var status = HardwareSupport.CheckProfileCompatibility(gpu, catalog.Get(profileKey), out var reason);
        Assert.Equal(expected, status);
        Assert.False(string.IsNullOrWhiteSpace(reason));
    }

    [Fact]
    public void Recommender_ChoosesByGpuAndDisplay()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        DisplayInfo d1080 = new() { Width = 1920, Height = 1080, RefreshRate = 60, IsPrimary = true };
        DisplayInfo d4k = new() { Width = 3840, Height = 2160, RefreshRate = 60, IsPrimary = true };
        Assert.Equal(ProfileKeys.NvidiaQuality, ProfileRecommender.Recommend(catalog, Rtx3070, d1080)!.Key);
        Assert.Equal(ProfileKeys.NvidiaPerformance, ProfileRecommender.Recommend(catalog, Rtx3070, d4k)!.Key);
        Assert.Equal(ProfileKeys.AmdQuality, ProfileRecommender.Recommend(catalog, Rx9070, d4k)!.Key);
        Assert.Equal(ProfileKeys.AmdFoveated, ProfileRecommender.Recommend(catalog, Rx9070, d1080)!.Key);
        Assert.Equal(ProfileKeys.AmdFoveated, ProfileRecommender.Recommend(catalog, Rx6700, d4k)!.Key);
        Assert.Null(ProfileRecommender.Recommend(catalog, IntelIris, d1080));
    }

    [Fact]
    public void CompatibilityAnalyzer_BlocksMismatchesAndKeepsBackendsIsolated()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var game = new GameInstallation { RootPath = @"X:\Game", BinDirectory = @"X:\Game\Bin\Win64", ExecutablePath = @"X:\Game\Bin\Win64\KingdomCome.exe", Status = CompatibilityStatus.Supported, GameVersion = "1.9.8" };
        var hw = new HardwareSnapshot { SelectedGpu = Rtx3070, Displays = [new DisplayInfo { Width = 1920, Height = 1080, IsPrimary = true }] };
        var good = CompatibilityAnalyzer.Analyze(game, hw, catalog.Get(ProfileKeys.NvidiaQuality));
        Assert.True(good.CanInstall);
        Assert.Equal(CompatibilityStatus.Supported, good.OverallStatus);
        Assert.Equal(GraphicsBackend.Nvidia, good.Backend);
        Assert.Contains(good.UnavailableFeatures, f => f.Contains("Neural Rendering"));

        var wrong = CompatibilityAnalyzer.Analyze(game, hw, catalog.Get(ProfileKeys.AmdQuality));
        Assert.False(wrong.CanInstall);
        Assert.Equal(CompatibilityStatus.Unsupported, wrong.OverallStatus);

        var nr = CompatibilityAnalyzer.Analyze(game, hw, catalog.Get(ProfileKeys.NvidiaNrExperimental));
        Assert.False(nr.CanInstall);

        var noGame = CompatibilityAnalyzer.Analyze(null, hw, catalog.Get(ProfileKeys.NvidiaQuality));
        Assert.False(noGame.CanInstall);
    }

    [Fact]
    public void ComponentResolver_ResolvesDependenciesAndBackendIsolation()
    {
        var catalog = ComponentCatalog.LoadEmbedded();
        var profiles = ProfileCatalog.LoadEmbedded();

        var nv = ComponentResolver.Resolve(catalog, GraphicsBackend.Nvidia, profiles.Get(ProfileKeys.NvidiaQuality), Rtx3070);
        Assert.True(nv.SupportsProfile);
        Assert.Equal(["nvidia-dlss-runtime", "kcddlss-nvidia"], nv.Required.Select(c => c.Id));
        Assert.DoesNotContain(nv.Required, c => c.Id.StartsWith("amdnr", StringComparison.OrdinalIgnoreCase));
        Assert.DoesNotContain(nv.Optional, c => c.Id == "nvidia-dlssnr" && c.AcquisitionMethod != AcquisitionMethod.ManualAcquisitionRequired);

        var amdFsr = ComponentResolver.Resolve(catalog, GraphicsBackend.Amd, profiles.Get(ProfileKeys.AmdFsrOnly), Rx9070);
        Assert.True(amdFsr.SupportsProfile);
        Assert.Equal(["kcddlss-amd", "amdnr-main", "amdnr-mochi"], amdFsr.Required.Select(c => c.Id));
        Assert.Empty(amdFsr.UserProvided);

        var amdQuality = ComponentResolver.Resolve(catalog, GraphicsBackend.Amd, profiles.Get(ProfileKeys.AmdQuality), Rx9070);
        Assert.Equal(["kcddlss-amd", "amdnr-main", "amdnr-mochi", "mochi-model-weights"], amdQuality.Required.Select(c => c.Id));
        Assert.Single(amdQuality.UserProvided);
        Assert.Equal(4, amdQuality.UserProvided[0].Files.Count);
        // Dependency ordering: amdnr-main comes before amdnr-mochi
        Assert.True(amdQuality.Required.ToList().FindIndex(c => c.Id == "amdnr-main") < amdQuality.Required.ToList().FindIndex(c => c.Id == "amdnr-mochi"));

        var nr = ComponentResolver.Resolve(catalog, GraphicsBackend.Nvidia, profiles.Get(ProfileKeys.NvidiaNrExperimental), Rtx3070);
        Assert.False(nr.SupportsProfile);

        var wrongGpu = ComponentResolver.Resolve(catalog, GraphicsBackend.Nvidia, profiles.Get(ProfileKeys.NvidiaQuality), Rx9070);
        Assert.False(wrongGpu.SupportsProfile);
    }
}
