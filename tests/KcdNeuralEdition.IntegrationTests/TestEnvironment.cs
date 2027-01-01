using System.IO.Compression;
using System.Text;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Install;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.Platform;
using KcdNeuralEdition.Infrastructure.State;

namespace KcdNeuralEdition.IntegrationTests;

public sealed class TestLogger : IAppLogger
{
    public List<string> Lines { get; } = [];
    public string? LogFilePath => null;
    public event Action<string>? LineWritten;
    public void Log(InstallerLogLevel level, string category, string message)
    {
        var line = $"[{level}] [{category}] {message}";
        lock (Lines) Lines.Add(line);
        LineWritten?.Invoke(line);
    }
    public void Debug(string c, string m) => Log(InstallerLogLevel.Debug, c, m);
    public void Info(string c, string m) => Log(InstallerLogLevel.Info, c, m);
    public void Warn(string c, string m) => Log(InstallerLogLevel.Warning, c, m);
    public void Error(string c, string m) => Log(InstallerLogLevel.Error, c, m);
}

/// <summary>
/// Self-contained test environment: temporary app-data and game directories, synthetic component archives with
/// known SHA-256 (no network, no real binaries, no model weights) and an NVIDIA or AMD GPU override.
/// </summary>
public sealed class TestEnvironment : IDisposable
{
    public string BaseDir { get; }
    public string DataDir { get; }
    public string GameRoot { get; }
    public string BinDir { get; }
    public string FixturesDir { get; }
    public string WeightsDir { get; }
    public AppPaths Paths { get; }
    public ComponentCatalog Catalog { get; }
    public ProfileCatalog Profiles { get; }
    public TestLogger Logger { get; } = new();
    public ComponentStore Store { get; }
    public InstallationService Service { get; }
    public TestLogger Echo => Logger;
    public GameInstallation Game { get; }
    public HardwareSnapshot Hardware { get; private set; }
    public int DownloadCalls { get; private set; }
    public Func<ComponentDefinition, string, Exception?>? DownloadFailure { get; set; }
    public bool CorruptNextDownload { get; set; }

    public const string AsiOra = "ASI-ORIGINAL-CONTENT";
    public const string LoaderOriginal = "ULO-ORIGINAL-CONTENT";
    public const string DlssOriginal = "DLSS-ORIGINAL-CONTENT";
    public const string ProviderAmd = "PROVIDER-AMDNR-CONTENT";
    public const string MochiRuntime = "MOCHI-RUNTIME-CONTENT";

    public TestEnvironment(string? subPath = null, string gpuOverride = "nvidia:0x2488:NVIDIA GeForce RTX 3070:8192", string display = "1920x1080", bool createGame = true)
    {
        BaseDir = Path.Combine(Path.GetTempPath(), "kcdne-it-" + Guid.NewGuid().ToString("N"));
        DataDir = Path.Combine(BaseDir, "appdata");
        FixturesDir = Path.Combine(BaseDir, "fixtures");
        WeightsDir = Path.Combine(FixturesDir, "weights");
        GameRoot = Path.Combine(BaseDir, "game", subPath ?? "KingdomComeDeliverance");
        BinDir = Path.Combine(GameRoot, "Bin", "Win64");
        Directory.CreateDirectory(FixturesDir);
        Directory.CreateDirectory(WeightsDir);
        Directory.CreateDirectory(DataDir);
        if (createGame)
        {
            Directory.CreateDirectory(BinDir);
            Directory.CreateDirectory(Path.Combine(GameRoot, "Data"));
            Directory.CreateDirectory(Path.Combine(GameRoot, "Engine"));
            File.WriteAllText(Path.Combine(BinDir, "KingdomCome.exe"), "EXE-" + Guid.NewGuid().ToString("N"));
            File.WriteAllText(Path.Combine(BinDir, "WHGame.dll"), "WHGAME-" + Guid.NewGuid().ToString("N"));
        }

        Paths = new AppPaths(DataDir);
        Paths.EnsureCreated();
        BuildFixtureArchives();
        Catalog = ComponentCatalog.Load(BuildTestManifestJson());
        Profiles = ProfileCatalog.LoadEmbedded();
        Store = new ComponentStore(Paths, Logger, httpClient: null, downloadOverride: DownloadOverrideAsync);
        var hardware = ParseHardware(gpuOverride, display);
        Hardware = hardware;
        Service = new InstallationService(Paths, Catalog, Profiles, Store, Logger,
            hardwareProvider: () => Hardware,
            detector: new GameDetector(),
            guard: new GameProcessGuard(),
            conflictDetector: new ConflictDetector(new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
            {
                ["KCDDLSS.asi"] = Hashing.Sha256HexOfText(AsiOra),
                ["version.dll"] = Hashing.Sha256HexOfText(LoaderOriginal),
                ["nvngx_dlss.dll"] = Hashing.Sha256HexOfText(DlssOriginal),
                [@"AMDNR\OptiScaler.dll"] = Hashing.Sha256HexOfText(ProviderAmd),
                [@"AMDNR\MochizukiNrRuntime.dll"] = Hashing.Sha256HexOfText(MochiRuntime),
            }),
            backups: new BackupService(Paths, Logger));
        Game = new GameInstallation
        {
            RootPath = GameRoot,
            BinDirectory = BinDir,
            ExecutablePath = Path.Combine(BinDir, "KingdomCome.exe"),
            CoreLibraryPath = Path.Combine(BinDir, "WHGame.dll"),
            Platform = DetectionPlatform.Steam,
            // Fixture binaries are synthetic, so the version label deliberately differs from the real "1.9.8"
            // (which would trigger the original-binary hash guard in VerifyAsync).
            GameVersion = "1.9.8-fixture",
            BuildId = "22623230",
            Status = CompatibilityStatus.Supported,
            StatusReason = "fixture",
            DetectionSource = "integration-test",
            IsCompleteStructure = true,
        };
        Service.GameResolverOverride = root => string.Equals(Path.GetFullPath(root).TrimEnd('\\'), Path.GetFullPath(GameRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase) ? Game : null;
    }

    public static HardwareSnapshot ParseHardware(string gpuOverride, string display)
    {
        var gpus = SystemInfoProvider.ParseGpuOverrides(gpuOverride);
        var parts = display.Split('x');
        return new HardwareSnapshot
        {
            Gpus = gpus,
            SelectedGpu = gpus.FirstOrDefault(),
            Displays = [new DisplayInfo { DeviceName = "\\\\.\\DISPLAY1", Width = int.Parse(parts[0]), Height = int.Parse(parts[1]), RefreshRate = 60, IsPrimary = true }],
            OsVersion = "10.0.26200",
            CpuName = "Test CPU",
            CpuLogicalCores = 8,
        };
    }

    public void UseHardware(string gpuOverride, string display = "1920x1080") => Hardware = ParseHardware(gpuOverride, display);

    public InstallOptions Options(string profileKey, bool dryRun = false, bool offline = false, bool adopt = false, string? weights = null, Dictionary<string, string>? custom = null)
        => new()
        {
            GameRoot = GameRoot,
            ProfileKey = profileKey,
            DryRun = dryRun,
            Offline = offline,
            AdoptExisting = adopt,
            UserWeightsDirectory = weights,
            CustomSettings = custom,
            HardwareOverride = Hardware,
        };

    private string FixtureArchive(string name, params (string Entry, byte[] Content)[] entries)
    {
        var path = Path.Combine(FixturesDir, name);
        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            var e = zip.CreateEntry(entryName);
            using var s = e.Open();
            s.Write(content);
        }
        return path;
    }

    public string ArchivePath(string archiveName) => Path.Combine(FixturesDir, archiveName);

    private static byte[] B(string s) => Encoding.UTF8.GetBytes(s);

    private void BuildFixtureArchives()
    {
        var kcdIni = "; KCD DLSS settings\r\nMode = Auto\r\nPreset = Transformer\r\nSharpness = 0\r\nFrameGeneration = 0\r\n";
        FixtureArchive("test-kcddlss-nvidia.zip",
            ("KCDDLSS/install/KCDDLSS.asi", B(AsiOra)),
            ("KCDDLSS/install/nvngx_dlss.dll", B(DlssOriginal)),
            ("KCDDLSS/install/version.dll", B(LoaderOriginal)),
            ("KCDDLSS/install/Ultimate-ASI-Loader-LICENSE.txt", B("MIT UAL")),
            ("KCDDLSS/install/NVIDIA-DLSS-LICENSE.txt", B("NVIDIA LICENSE")),
            ("KCDDLSS/install/KCDDLSS.ini", B(kcdIni)),
            ("KCDDLSS/install/FrameGeneration/not-installed.dll", B("FG SHOULD NOT BE EXTRACTED")));
        FixtureArchive("test-kcddlss-amd.zip",
            ("KCDDLSS-OptiScaler/install/KCDDLSS.asi", B(AsiOra)),
            ("KCDDLSS-OptiScaler/install/version.dll", B(LoaderOriginal)),
            ("KCDDLSS-OptiScaler/install/Ultimate-ASI-Loader-LICENSE.txt", B("MIT UAL")));
        var baseIni = string.Join("\r\n",
            "; OptiScaler configuration (test fixture)",
            "[Upscalers]",
            "; upscaler selection",
            "Dx11Upscaler = auto",
            "",
            "[DlssNr]",
            "; neural rendering",
            "Enabled = false",
            "Passes = 1",
            "AmdModelScale = 100.000000",
            "",
            "[FrameGen]",
            "Enabled = auto",
            "");
        FixtureArchive("test-amdnr-main.zip",
            ("OptiScaler.dll", B(ProviderAmd)),
            ("OptiScaler.ini", B(baseIni)),
            ("LICENSE", B("AMDNR LICENSE")),
            ("dlssnr-amd/shaders/shared.txt", B("BASE-ARCHIVE-VERSION")),
            ("OptiScaler/amd_fidelityfx_upscaler_dx12.dll", B("FSR 4.1.2 FIXTURE")),
            ("OptiScaler/D3D12_OptiScaler/D3D12Core.dll", B("D3D12 CORE")));
        FixtureArchive("test-amdnr-mochi.zip",
            ("MochizukiNrRuntime.dll", B(MochiRuntime)),
            ("dlssnr-amd/LICENSE-DLSSNR-AMD.txt", B("MOCHI LICENSE")),
            ("dlssnr-amd/aco/rdna4/kernel.bin", B("ACO")),
            ("dlssnr-amd/shaders/shared.txt", B("MOCHI-OVERLAY-VERSION")),
            ("model-tools/dlssnr_extract_model.exe", B("EXTRACTOR")));
        foreach (var (name, content) in WeightFiles)
        {
            File.WriteAllText(Path.Combine(WeightsDir, name), content);
        }
    }

    public static readonly (string Name, string Content)[] WeightFiles =
    [
        ("CC_SILVER_AARDWOLD.bin", "WEIGHT-A"),
        ("CC_SILVER_AARDWOLD_OPTIMIZED.bin", "WEIGHT-B"),
        ("CC_SILVER_AARDWOLD_OPTIMIZED_INT4.bin", "WEIGHT-C"),
        ("CC_SMALL_FP8.bin", "WEIGHT-D"),
    ];

    private string BuildTestManifestJson()
    {
        static string Hex(string s) => Hashing.Sha256HexOfText(s);
        string Info(string archive) => JsonUtil.Serialize(new { sizeBytes = new FileInfo(ArchivePath(archive)).Length, sha256 = Hashing.Sha256Hex(ArchivePath(archive)) });
        var nv = JsonUtil.Deserialize<Dictionary<string, object>>(Info("test-kcddlss-nvidia.zip"))!;
        var amdKcd = JsonUtil.Deserialize<Dictionary<string, object>>(Info("test-kcddlss-amd.zip"))!;
        var amdMain = JsonUtil.Deserialize<Dictionary<string, object>>(Info("test-amdnr-main.zip"))!;
        var amdMochi = JsonUtil.Deserialize<Dictionary<string, object>>(Info("test-amdnr-mochi.zip"))!;

        object Comp(string id, string name, string archive, Dictionary<string, object> info, object[] files, string[] required, string[] deps, string acquisition = "OfficialDownload", string hardware = "nvidia-rtx20plus", string author = "Test Author", string project = "https://example.invalid/project", string license = "Test license") => new
        {
            id,
            name,
            version = "1.0.0",
            author,
            projectUrl = project,
            downloadUrl = acquisition == "OfficialDownload" ? $"https://test.invalid/{archive}" : null,
            archiveName = acquisition == "OfficialDownload" ? archive : null,
            sizeBytes = acquisition == "OfficialDownload" ? info["sizeBytes"] : 0,
            sha256 = acquisition == "OfficialDownload" ? info["sha256"] : null,
            license,
            dependencies = deps,
            supportedHardware = new[] { hardware },
            acquisitionMethod = acquisition,
            verificationStatus = "HardwareVerified",
            files,
            requiredFiles = required,
        };

        var weights = WeightFiles.Select(w => new { destination = $"AMDNR/dlssnr-amd/{w.Name}", sha256 = Hex(w.Content), sizeBytes = Encoding.UTF8.GetByteCount(w.Content) }).ToArray();
        var components = new object[]
        {
            Comp("kcddlss-nvidia", "KCDDLSS NVIDIA fixture", "test-kcddlss-nvidia.zip", nv, new object[]
            {
                new { archivePath = "KCDDLSS/install/KCDDLSS.asi", destination = "KCDDLSS.asi", sha256 = Hex(AsiOra), sizeBytes = AsiOra.Length },
                new { archivePath = "KCDDLSS/install/nvngx_dlss.dll", destination = "nvngx_dlss.dll", sha256 = Hex(DlssOriginal), sizeBytes = DlssOriginal.Length },
                new { archivePath = "KCDDLSS/install/version.dll", destination = "version.dll", sha256 = Hex(LoaderOriginal), sizeBytes = LoaderOriginal.Length },
                new { archivePath = "KCDDLSS/install/Ultimate-ASI-Loader-LICENSE.txt", destination = "Ultimate-ASI-Loader-LICENSE.txt" },
                new { archivePath = "KCDDLSS/install/NVIDIA-DLSS-LICENSE.txt", destination = "NVIDIA-DLSS-LICENSE.txt" },
            }, new[] { "KCDDLSS.asi", "nvngx_dlss.dll", "version.dll", "Ultimate-ASI-Loader-LICENSE.txt", "NVIDIA-DLSS-LICENSE.txt" }, Array.Empty<string>()),
            Comp("kcddlss-amd", "KCDDLSS AMD fixture", "test-kcddlss-amd.zip", amdKcd, new object[]
            {
                new { archivePath = "KCDDLSS-OptiScaler/install/KCDDLSS.asi", destination = "KCDDLSS.asi", sha256 = Hex(AsiOra) },
                new { archivePath = "KCDDLSS-OptiScaler/install/version.dll", destination = "version.dll", sha256 = Hex(LoaderOriginal) },
                new { archivePath = "KCDDLSS-OptiScaler/install/Ultimate-ASI-Loader-LICENSE.txt", destination = "Ultimate-ASI-Loader-LICENSE.txt" },
            }, new[] { "KCDDLSS.asi", "version.dll", "Ultimate-ASI-Loader-LICENSE.txt" }, Array.Empty<string>(), "OfficialDownload", "amd-rdna2plus"),
            Comp("amdnr-main", "AMDNR main fixture", "test-amdnr-main.zip", amdMain, new object[]
            {
                new { fromPrefix = "*", destinationPrefix = "AMDNR" },
            }, new[] { "AMDNR/OptiScaler.dll", "AMDNR/OptiScaler.ini", "AMDNR/LICENSE" }, Array.Empty<string>(), "OfficialDownload", "amd-rdna2plus"),
            Comp("amdnr-mochi", "AMDNR Mochi fixture", "test-amdnr-mochi.zip", amdMochi, new object[]
            {
                new { fromPrefix = "*", destinationPrefix = "AMDNR" },
            }, new[] { "AMDNR/MochizukiNrRuntime.dll", "AMDNR/model-tools/dlssnr_extract_model.exe" }, new[] { "amdnr-main" }, "OfficialDownload", "amd-rdna2plus"),
            new
            {
                id = "mochi-model-weights", name = "Mochi model weights fixture", version = "0.1.1", author = "User", projectUrl = "https://example.invalid/amdnr",
                downloadUrl = (string?)null, archiveName = (string?)null, sizeBytes = 0, sha256 = (string?)null, license = "User-provided", dependencies = new[] { "amdnr-mochi" },
                supportedHardware = new[] { "amd-rdna2plus" }, acquisitionMethod = "UserProvidedFile", verificationStatus = "HardwareVerified", files = Array.Empty<object>(),
                requiredFiles = WeightFiles.Select(w => $"AMDNR/dlssnr-amd/{w.Name}").ToArray(),
                userProvidedArtifact = new { id = "mochi-model-weights", name = "Mochi model weights", description = "fixture", files = weights },
            },
            new
            {
                id = "nvidia-dlssnr", name = "NVIDIA DLSS NR fixture", version = "310.x", author = "NVIDIA", projectUrl = "https://example.invalid/dlss",
                downloadUrl = (string?)null, archiveName = (string?)null, sizeBytes = 0, sha256 = (string?)null, license = "NVIDIA proprietary", dependencies = Array.Empty<string>(),
                supportedHardware = new[] { "nvidia-rtx50plus" }, acquisitionMethod = "ManualAcquisitionRequired", verificationStatus = "Unsupported", files = Array.Empty<object>(), requiredFiles = Array.Empty<string>(),
            },
        };
        return JsonUtil.Serialize(new { schema = 1, project = "KCD Neural Edition test fixture", components });
    }

    private async Task DownloadOverrideAsync(string url, string? partPath, CancellationToken ct)
    {
        var name = url[(url.LastIndexOf('/') + 1)..];
        var component = Catalog.Components.FirstOrDefault(c => string.Equals(c.ArchiveName, name, StringComparison.OrdinalIgnoreCase));
        DownloadCalls++;
        await Task.Yield();
        ct.ThrowIfCancellationRequested();
        if (component is not null && DownloadFailure is not null)
        {
            var ex = DownloadFailure(component, url);
            if (ex is not null) throw ex;
        }
        var source = Path.Combine(FixturesDir, name);
        if (!File.Exists(source))
        {
            throw new FileNotFoundException("fixture archive missing: " + name);
        }
        if (CorruptNextDownload)
        {
            CorruptNextDownload = false;
            File.WriteAllText(partPath!, "corrupted-bytes");
            return;
        }
        File.Copy(source, partPath!, overwrite: true);
    }

    public IEnumerable<string> GameFilesRelative() => Directory.EnumerateFiles(BinDir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(BinDir, f)).OrderBy(f => f);

    public void Dispose()
    {
        GameProcessGuard.SimulateRunning = null;
        try
        {
            if (Directory.Exists(BaseDir)) Directory.Delete(BaseDir, true);
        }
        catch { }
    }
}
