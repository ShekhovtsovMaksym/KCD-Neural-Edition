using System.IO.Compression;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Diagnostics;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class DiagnosticsTests
{
    // Representative excerpts of real KCDDLSS 2.0.5 log lines (NVIDIA RTX 3070, 1920x1080).
    private const string NvidiaQualityLog = """
        15:14:54.961 KCD DLSS 2.0.5
        15:14:54.961 config: KCDDLSS.ini MipBias 1, ObjectMV 1, Probe 0, Sharpness 0%, Jitter 1, VelocityPatch 1, DLSS 1, MenuRows 1, Mode 2 (-1 auto), Preset 0/0, MipBiasOffset -1000 milli, Prereq 1, GIFullRes 1, InventoryFix 1, NgxDll "", Exec ""
        15:14:56.203 NGX core from the driver: C:\WINDOWS\System32\DriverStore\FileRepository\nv_dispi.inf\...\_nvngx.dll
        15:14:56.203 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        15:14:56.203 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        15:15:03.365 menu: MM_AdvancedGraphics.xml patched in memory: 59259 -> 67997 bytes, Sharpening + DLSS / Upscaling + DLSS Model rows; parsed OK
        15:15:30.725 dlss: the renderer draws on vendor 0x10de "NVIDIA GeForce RTX 3070": upscaler available
        15:15:33.054 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
        15:15:33.054 exec(ini): mode Quality: native 1920x1080 -> render 1280x720 (NGX optimal settings)
        15:15:34.976 dlss: render preset Transformer: this mode gets preset K (value 11), K in every mode on RTX 20 / 30
        15:15:35.056 dlss: CreateFeature 1280x720 -> 1920x1080 Quality, flags 0x4a: result 0x1
        15:15:35.058 dlss: ready, output format 28 (ours 28), 18 jitter phases
        15:15:35.100 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
        15:15:35.501 motion blur: drawn after the upscaler, 1280x720 -> 1920x1080, tiles 20x20
        15:15:41.714 dlss: 1000 frames upscaled so far, 0 errors
        """;

    private const string NvidiaUltraQualityLog = """
        16:00:00.000 KCD DLSS 2.0.5
        16:00:00.001 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
        16:00:00.001 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        16:00:00.001 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        16:00:01.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
        16:00:01.000 exec(ini): mode UltraQuality: native 1920x1080 -> render 1594x896 (factor table, desktop size)
        16:00:01.100 dlss: render preset Transformer: this mode gets preset K (value 11), K in every mode on RTX 20 / 30
        16:00:01.200 dlss: CreateFeature 1594x896 -> 1920x1080 UltraQuality (as Quality), flags 0x4a: result 0x1
        16:00:01.300 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
        """;

    private const string NvidiaCnnLog = """
        16:10:00.000 KCD DLSS 2.0.5
        16:10:00.001 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
        16:10:00.001 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        16:10:00.001 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        16:10:01.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
        16:10:01.000 exec(ini): mode Quality: native 1920x1080 -> render 1280x720 (NGX optimal settings)
        16:10:01.100 dlss: render preset CNN: this mode gets preset E (value 5)
        16:10:01.200 dlss: CreateFeature 1280x720 -> 1920x1080 Quality, flags 0x4a: result 0x1
        16:10:01.300 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
        16:10:08.000 dlss: 1000 frames upscaled so far, 0 errors
        """;

    private const string NvidiaDlaaLog = """
        16:20:00.000 KCD DLSS 2.0.5
        16:20:00.001 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
        16:20:00.001 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        16:20:00.001 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        16:20:01.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
        16:20:01.000 exec(ini): mode DLAA: native 1920x1080 -> render 1920x1080 (DLSS at the output size)
        16:20:01.100 dlss: render preset Transformer: this mode gets preset K (value 11), K in every mode on RTX 20 / 30
        16:20:01.200 dlss: CreateFeature 1920x1080 -> 1920x1080 DLAA, flags 0x4a: result 0x1
        16:20:01.300 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
        """;

    private const string NvidiaWithAmdnrFallbackLog = """
        16:30:00.000 KCD DLSS 2.0.5
        16:30:00.001 NGX provider from KCDDLSS.ini NgxDll: D:\Game\Bin\Win64\AMDNR\OptiScaler.dll
        16:30:00.001 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        16:30:00.001 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        """;

    private static readonly Dictionary<string, string?> AmdQualityLogs = new()
    {
        ["OptiScaler.log"] = """
            [14:08:58.090597] [I] [AMDNR-DIAG] ver=11.0.0-dev (unknown) (20261215_0358_32) win=10.0.26300 proxy=OptiScaler.dll rt_cfg=mochizuki nr_start=on fsr4fast=off bfi=off rr_cfg=auto fg_cfg=NoFG->NoFG quirks=DLSSGFrameLatencyW
            [14:08:57.827494] [I] Util::LoadProxyLibrary amd_fidelityfx_upscaler_dx12.dll loaded from Opti dll path: E:\SteamLibrary\steamapps\common\KingdomComeDeliverance\Bin\Win64\AMDNR\OptiScaler\amd_fidelityfx_upscaler_dx12.dll
            [14:09:24.233145] [I] FFXFeatureDx12::InitFFX FSR upscaler in use: '4.1.2' ([FSR] UpscalerIndex 0 of 4 versions)
            [14:09:24.677486] [I] [AMDNR-PIPELINE-SNAP] rt=mochi009 model=auto place=before in=1920x1080:fmt27 out=3840x2160:rgba8 work=1920x1080:fmt27 fov=off ilv=off perpass=off rr=off fg=none bfi=off reshade=none
            [14:09:26.135543] [W] DlssNr::AmdBridge::Run [NR-FIRST-OUTPUT] AMD neural: mochizuki returned its first output buffer at 1920x1080 (the game presents 0x0).
            """,
        ["lmxxf_backend.log"] = "9780421 [MOCHI009-CABI] loaded version=0.1.1 features=0x127 models_mask=15 direct_d3d12=1\n9781875 [MOCHI009-D3D12] native Direct D3D12 ACO passthrough active at 1920x1080 (0 command-list split, direct GPU exposure=0)\n",
        ["dlssnr_mochi010.log"] = "[14:09:26.075] [d3d12] network CC_SILVER_AARDWOLD (caller) for 1920x1088 (working 1920x1088): 123 dispatches, 23 kernels\n[14:09:30.351] [d3d12] timing: frames 1-300 on the D3D12 network: GPU avg 7.151 ms (min 6.017, max 7.607, 298 samples), CPU record avg 0.117 ms; 1920x1088, 1 feature(s), 0 reset(s), history gate 1\n[14:09:38.898] [d3d12] timing: frames 601-900 on the D3D12 network: GPU avg 7.199 ms (min 6.912, max 7.677, 300 samples), CPU record avg 0.109 ms; 1920x1088, 1 feature(s), 0 reset(s), history gate 1\n",
        ["amd_bridge.log"] = "9780000 thread=23300 AMD neural: Mochi 0.1.0 in-process (Direct D3D12 / Vulkan) - skipping HIP probe\n",
        ["amdnr_crash.log"] = "[CRASH-RUNTIME-START] MochizukiRuntime.dll present=true\n",
    };

    private static ProfileDefinition WithKcddlss(ProfileDefinition p, string key, string value)
    {
        var dict = new Dictionary<string, string>(p.Kcddlss, StringComparer.OrdinalIgnoreCase) { [key] = value };
        return p with { Kcddlss = dict };
    }

    [Fact]
    public void KcddlssParser_ParsesNvidiaQualitySession()
    {
        var a = KcddlssLogParser.Parse(NvidiaQualityLog);
        Assert.True(a.LogPresent);
        Assert.Equal("2.0.5", a.PluginVersion);
        Assert.True(a.IsNvidiaDriverNgx);
        Assert.False(a.IsAmdProvider);
        Assert.Equal("Quality", a.ConfiguredMode);
        Assert.Equal("0x10de", a.AdapterVendorId);
        Assert.Equal("0x2488", a.AdapterDeviceId);
        Assert.Equal(8017, a.AdapterVramMb);
        Assert.Equal("0x1", a.NgxInitResult);
        Assert.True(a.NgxExportsOk);
        Assert.Equal("Quality", a.AppliedMode);
        Assert.Equal((1280, 720), (a.RenderWidth!.Value, a.RenderHeight!.Value));
        Assert.Equal((1920, 1080), (a.OutputWidth!.Value, a.OutputHeight!.Value));
        Assert.True(a.FeatureCreated);
        Assert.Equal("Quality", a.FeatureMode);
        Assert.Equal("Transformer", a.RenderPresetKind);
        Assert.Equal("K", a.RenderPresetLetter);
        Assert.Equal(1000, a.FramesUpscaled);
        Assert.Equal(0, a.Errors);
        Assert.True(a.FirstFrameCopied);
        Assert.True(a.MenuPatched);
        Assert.False(a.FallbackDetected);
        Assert.False(a.FrameGenerationActivitySeen);
        Assert.True(a.MotionBlurAfterUpscaler);
    }

    [Fact]
    public void RunAnalyzer_NvidiaQuality_IsRuntimeVerified()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var analysis = KcddlssLogParser.Parse(NvidiaQualityLog);
        var run = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaQuality), analysis, null, 1920, 1080);
        Assert.Equal(RunState.RuntimeVerified, run.State);
        Assert.Equal(VerificationStatus.RuntimeVerified, run.Verification);
        Assert.True(run.ExpectedBackendConfirmed);
        Assert.True(run.UpscalingActive);
        Assert.False(run.NeuralRenderingActive);
        Assert.False(run.FrameGenerationActive);
        Assert.Empty(run.CriteriaFailed);
    }

    [Fact]
    public void RunAnalyzer_UltraQuality_ParsesSuffixAndVerifies()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var a = KcddlssLogParser.Parse(NvidiaUltraQualityLog);
        Assert.Equal("UltraQuality", a.FeatureMode);
        Assert.Equal((1594, 896), (a.RenderWidth!.Value, a.RenderHeight!.Value));
        var run = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaUltraQuality), a, null, 1920, 1080);
        Assert.Equal(RunState.RuntimeVerified, run.State);
    }

    [Fact]
    public void RunAnalyzer_CnnModel_ExpectsPresetE_AndFlagsWrongModel()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var a = KcddlssLogParser.Parse(NvidiaCnnLog);
        Assert.Equal("CNN", a.RenderPresetKind);
        Assert.Equal("E", a.RenderPresetLetter);
        var qualityTransformer = catalog.Get(ProfileKeys.NvidiaQuality);
        var mismatch = RunAnalyzer.Analyze(qualityTransformer, a, null, 1920, 1080);
        Assert.Equal(RunState.PartiallyWorking, mismatch.State);
        Assert.Contains(mismatch.CriteriaFailed, f => f.Contains("Model preset"));
        var customCnn = WithKcddlss(catalog.Get(ProfileKeys.NvidiaCustom), "Preset", "CNN");
        var match = RunAnalyzer.Analyze(customCnn, a, null, 1920, 1080);
        Assert.Equal(RunState.RuntimeVerified, match.State);
    }

    [Fact]
    public void RunAnalyzer_Dlaa_VerifiesAndWrongModeIsPartiallyWorking()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var a = KcddlssLogParser.Parse(NvidiaDlaaLog);
        var ok = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaDlaa), a, null, 1920, 1080);
        Assert.Equal(RunState.RuntimeVerified, ok.State);
        var wrong = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaQuality), a, null, 1920, 1080);
        Assert.Equal(RunState.PartiallyWorking, wrong.State);
        Assert.Contains(wrong.CriteriaFailed, f => f.Contains("Mode"));
    }

    [Fact]
    public void RunAnalyzer_ForcedAmdProviderUnderNvidiaProfile_IsFallbackFailure()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var a = KcddlssLogParser.Parse(NvidiaWithAmdnrFallbackLog);
        Assert.True(a.IsAmdProvider);
        Assert.False(a.IsNvidiaDriverNgx);
        var run = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaQuality), a, null, 1920, 1080);
        Assert.True(run.FallbackDetected);
        Assert.Equal(RunState.Failed, run.State);
        Assert.Contains(run.FallbackReasons, r => r.Contains("NgxDll"));
    }

    [Fact]
    public void AmdnrParser_ParsesMochiBeforeUpscalingEvidence()
    {
        var a = AmdnrLogParser.Parse(AmdQualityLogs);
        Assert.True(a.OptiScalerLogPresent);
        Assert.Equal("4.1.2", a.FsrVersion);
        Assert.True(a.FsrLoadedFromAmdnrFolder);
        Assert.False(a.FsrLoadedFromLegacyFolder);
        Assert.Equal("mochizuki", a.NrBackend);
        Assert.Equal("mochi009", a.PipelineRuntime);
        Assert.Equal("before", a.PipelinePlacement);
        Assert.Equal("none", a.PipelineFg);
        Assert.False(a.PipelineFoveated);
        Assert.True(a.MochiRuntimeLoaded);
        Assert.Equal("0.1.1", a.MochiRuntimeVersion);
        Assert.True(a.DirectD3D12Aco);
        Assert.Equal("CC_SILVER_AARDWOLD", a.MochiModel);
        Assert.Equal("1920x1088", a.MochiNetworkSize);
        Assert.Equal(7.199, a.MochiGpuMsAvg!.Value, 3);
        Assert.Equal(601, a.MochiTimingFirstFrame);
        Assert.Equal(900, a.MochiTimingLastFrame);
        Assert.Contains("1920x1080", a.NrFirstOutput);
    }

    [Fact]
    public void RunAnalyzer_AmdQuality_IsRuntimeVerified_AndVariantsDetectMismatch()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var a = AmdnrLogParser.Parse(AmdQualityLogs);
        var kcd = KcddlssLogParser.Parse("""
            14:20:42.011 KCD DLSS 2.0.5
            14:20:42.527 NGX provider from KCDDLSS.ini NgxDll: E:\Game\Bin\Win64\AMDNR\OptiScaler.dll
            14:20:42.527 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
            14:20:42.531 env: adapter 0: "AMD Radeon RX 9070", vendor 0x1002, device 0x7550, 16191 MB, 1 display
            14:22:05.829 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
            14:22:07.486 dlss: frame 0: colour 1920x1080 fmt 27, depth 1920x1080 fmt 44, target 3840x2160 fmt 28, renderer 1920x1080 -> 3840x2160, AA mode 0
            14:22:07.929 dlss: CreateFeature 1920x1080 -> 3840x2160 Performance, flags 0x4a: result 0x1
            14:22:18.966 dlss: 1000 frames upscaled so far, 0 errors
            """);
        Assert.True(kcd.IsAmdnrProvider);
        var quality = catalog.Get(ProfileKeys.AmdQuality);
        var run = RunAnalyzer.Analyze(quality, kcd, a, 3840, 2160);
        Assert.Equal(RunState.RuntimeVerified, run.State);
        Assert.True(run.NeuralRenderingActive);
        Assert.Equal(7.199, run.NeuralGpuTimeMs!.Value, 3);
        Assert.False(run.FrameGenerationActive);

        var after = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.AmdAfterUpscaling), kcd, a, 3840, 2160);
        Assert.Equal(RunState.PartiallyWorking, after.State);
        Assert.Contains(after.CriteriaFailed, f => f.Contains("placement", StringComparison.OrdinalIgnoreCase));

        var foveated = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.AmdFoveated), kcd, a, 3840, 2160);
        Assert.Equal(RunState.PartiallyWorking, foveated.State);
        Assert.Contains(foveated.CriteriaFailed, f => f.Contains("Foveated", StringComparison.OrdinalIgnoreCase));

        var fsrOnly = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.AmdFsrOnly), kcd, a, 3840, 2160);
        Assert.Equal(RunState.PartiallyWorking, fsrOnly.State);
        Assert.Contains(fsrOnly.CriteriaFailed, f => f.Contains("OFF"));
    }

    [Fact]
    public void RunAnalyzer_NoLog_IsNotTested_AndAmdProfileWithNvidiaNgxFails()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var none = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.NvidiaQuality), KcddlssLogParser.Parse(null), null, 1920, 1080);
        Assert.Equal(RunState.NotTested, none.State);
        Assert.Equal(VerificationStatus.NotTested, none.Verification);
        var nvidiaLog = KcddlssLogParser.Parse(NvidiaQualityLog);
        var amdProfileOnNvidia = RunAnalyzer.Analyze(catalog.Get(ProfileKeys.AmdFsrOnly), nvidiaLog, new AmdnrLogAnalysis(), 3840, 2160);
        Assert.Equal(RunState.Failed, amdProfileOnNvidia.State);
        Assert.True(amdProfileOnNvidia.FallbackDetected);
    }

    [Fact]
    public void PrivacySanitizer_RemovesPersonalData()
    {
        var ctx = new SanitizationContext
        {
            GameRoot = @"D:\SteamLibrary\steamapps\common\KingdomComeDeliverance",
            UserProfilePath = @"C:\Users\John Doe",
            ComputerName = "DESKTOP-SECRET",
            UserName = "John Doe",
            AppDataPath = @"C:\Users\John Doe\AppData\Local\KCD-Neural-Edition",
        };
        var raw = "env: machine \"DESKTOP-SECRET\" \"System Product Name\"\npath D:\\SteamLibrary\\steamapps\\common\\KingdomComeDeliverance\\Bin\\Win64\\KCDDLSS.asi\nuser C:\\Users\\John Doe\\AppData\\Local\\AMDNR\\cache token=abc123secret mail john.doe@example.com ip 192.168.1.50 other C:\\Users\\Jane\\Documents";
        var clean = PrivacySanitizer.Sanitize(raw, ctx);
        Assert.DoesNotContain("DESKTOP-SECRET", clean);
        Assert.DoesNotContain("John Doe", clean);
        Assert.DoesNotContain("Jane", clean);
        Assert.DoesNotContain("abc123secret", clean);
        Assert.DoesNotContain("john.doe@example.com", clean);
        Assert.DoesNotContain("192.168.1.50", clean);
        Assert.Contains("<GAME_ROOT>", clean);
        Assert.Contains("<USER_PROFILE>", clean);
        Assert.Contains("<HOST>", clean);
        Assert.Contains("<REDACTED>", clean);
        Assert.Contains("<EMAIL>", clean);
        Assert.Contains("<IP>", clean);
    }

    [Fact]
    public void DiagnosticArchiveBuilder_SanitizesTextAndRejectsUnexpectedBinaries()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kcdne-diag-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var zipPath = Path.Combine(dir, "diag.zip");
            var ctx = new SanitizationContext { GameRoot = @"D:\Games\KCD", UserProfilePath = @"C:\Users\Alice", ComputerName = "PC-ALICE", UserName = "Alice" };
            DiagnosticArchiveBuilder.Build(new DiagnosticArchiveInput
            {
                OutputZipPath = zipPath,
                SummaryJson = "{\"gameRoot\":\"D:\\\\Games\\\\KCD\",\"user\":\"C:\\\\Users\\\\Alice\"}",
                Sanitization = ctx,
                TextFiles = new Dictionary<string, string?>
                {
                    ["logs/KCDDLSS.log"] = "env: game D:\\Games\\KCD\\Bin\\Win64\\KingdomCome.exe machine PC-ALICE",
                    ["logs/empty.log"] = null,
                    ["../escape.log"] = "should be rejected",
                },
                BinaryFiles = new Dictionary<string, byte[]>
                {
                    ["images/screenshot.png"] = [1, 2, 3],
                    ["payload/nvngx_dlssnr.dll"] = [4, 5, 6],
                    ["payload/CC_SILVER_AARDWOLD.bin"] = [7, 8, 9],
                },
            });
            using var zip = ZipFile.OpenRead(zipPath);
            var names = zip.Entries.Select(e => e.FullName).ToList();
            Assert.Contains("summary.json", names);
            Assert.Contains("logs/KCDDLSS.log", names);
            Assert.Contains("images/screenshot.png", names);
            Assert.DoesNotContain("payload/nvngx_dlssnr.dll", names);
            Assert.DoesNotContain("payload/CC_SILVER_AARDWOLD.bin", names);
            Assert.DoesNotContain(names, n => n.Contains("..") || n.Contains("empty"));
            using var reader = new StreamReader(zip.GetEntry("logs/KCDDLSS.log")!.Open());
            var log = reader.ReadToEnd();
            Assert.DoesNotContain("Alice", log);
            Assert.DoesNotContain("D:\\Games\\KCD", log);
            Assert.Contains("<GAME_ROOT>", log);
            Assert.Contains("<HOST>", log);
            using var sr = new StreamReader(zip.GetEntry("summary.json")!.Open());
            Assert.DoesNotContain("D:\\\\Games", sr.ReadToEnd());
        }
        finally { Directory.Delete(dir, true); }
    }

    [Fact]
    public void Json_SerializationIsCamelCase_AndRoundTrips()
    {
        var profile = ProfileCatalog.LoadEmbedded().Get(ProfileKeys.NvidiaQuality);
        var json = JsonUtil.Serialize(profile);
        Assert.Contains("\"key\": \"nvidia-quality\"", json);
        var back = JsonUtil.Deserialize<ProfileDefinition>(json);
        Assert.NotNull(back);
        Assert.Equal(profile.Key, back!.Key);
        Assert.Equal("Quality", back.Kcddlss["Mode"]);
    }
}
