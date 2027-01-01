using System.IO.Compression;
using System.Text;
using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Ini;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Install;
using Xunit;

namespace KcdNeuralEdition.IntegrationTests;

public class InstallationFlowTests
{
    private static string Read(TestEnvironment env, string rel) => File.ReadAllText(Path.Combine(env.BinDir, rel), Encoding.UTF8);

    [Fact]
    public async Task DryRun_MakesNoChanges()
    {
        using var env = new TestEnvironment();
        var before = env.GameFilesRelative().ToList();
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaPerformance, dryRun: true));
        Assert.True(result.Success);
        Assert.True(result.DryRun);
        Assert.Equal(before, env.GameFilesRelative().ToList());
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
        Assert.Equal(0, env.DownloadCalls);
        Assert.NotNull(result.Plan);
        Assert.Contains(result.Plan!.Components, c => c.Definition.Id == "kcddlss-nvidia");
        Assert.Equal(ExitCodes.Success, result.ExitCode);
    }

    [Fact]
    public async Task NvidiaInstall_CleanGame_CreatesFilesConfigManifest_AndVerifies()
    {
        using var env = new TestEnvironment();
        var progress = new List<ProgressReport>();
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaPerformance), new Progress<ProgressReport>(progress.Add));
        Assert.True(result.Success, result.Message);
        Assert.Equal(ExitCodes.Success, result.ExitCode);
        Assert.False(result.RolledBack);
        Assert.Equal(1, env.DownloadCalls);

        foreach (var f in new[] { "KCDDLSS.asi", "nvngx_dlss.dll", "version.dll", "KCDDLSS.ini", "Ultimate-ASI-Loader-LICENSE.txt", "NVIDIA-DLSS-LICENSE.txt" })
        {
            Assert.True(File.Exists(Path.Combine(env.BinDir, f)), "missing " + f);
        }
        // FrameGeneration files are never extracted
        Assert.False(Directory.Exists(Path.Combine(env.BinDir, "FrameGeneration")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "not-installed.dll")));

        var ini = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("Performance", ini.Get("Mode"));
        Assert.Equal("Transformer", ini.Get("Preset"));
        Assert.Equal("0", ini.Get("FrameGeneration"));
        Assert.Equal("0", ini.Get("Sharpness"));
        Assert.False(ini.ContainsKey("NgxDll"));
        // No AMDNR artifacts under an NVIDIA profile
        Assert.False(Directory.Exists(Path.Combine(env.BinDir, "AMDNR")));

        var manifest = env.Service.LoadManifest(env.Game.InstallKey);
        Assert.NotNull(manifest);
        Assert.Equal(GraphicsBackend.Nvidia, manifest!.Backend);
        Assert.Equal(ProfileKeys.NvidiaPerformance, manifest.ActiveProfileKey);
        Assert.Equal("kcddlss-nvidia", Assert.Single(manifest.Components).Id);
        Assert.Equal(6, manifest.Files.Count);
        Assert.All(manifest.Files, f => Assert.Equal(FilePreState.DidNotExist, f.PreState));
        Assert.All(manifest.Files, f => Assert.False(f.HasBackup));
        Assert.All(manifest.Files, f => Assert.Equal(f.PostSha256, Hashing.Sha256Hex(Path.Combine(env.BinDir, f.RelativePath))));
        Assert.Equal(manifest.Files.Count, manifest.Files.Select(f => f.RelativePath).Distinct(StringComparer.OrdinalIgnoreCase).Count());

        var verify = await env.Service.VerifyAsync(env.Game);
        Assert.True(verify.Success, string.Join("; ", verify.Issues.Select(i => i.Message)));
        Assert.Contains(verify.Passed, p => p.Code == "BACKEND_ISOLATION");
        Assert.Contains(verify.Passed, p => p.Code == "FILES_VERIFIED");
        Assert.False(File.Exists(env.Paths.JournalFile(env.Game.InstallKey)));
        Assert.Contains(progress, p => p.Stage == "download");
        Assert.Contains(progress, p => p.Stage == "apply");
        Assert.Contains(progress, p => p.Stage == "verify");
    }

    [Fact]
    public async Task ReapplySameProfile_IsIdempotent()
    {
        using var env = new TestEnvironment();
        var first = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(first.Success, first.Message);
        var manifest1 = env.Service.LoadManifest(env.Game.InstallKey)!;
        var downloads = env.DownloadCalls;
        var second = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(second.Success, second.Message);
        Assert.Empty(second.AppliedFiles);
        Assert.Equal(downloads, env.DownloadCalls); // verified cache reused
        var manifest2 = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.Equal(manifest1.Files.Select(f => (f.RelativePath, f.PostSha256)), manifest2.Files.Select(f => (f.RelativePath, f.PostSha256)));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
    }

    [Fact]
    public async Task SwitchProfile_UpdatesOnlyConfig_AndPreservesBackups()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var manifest1 = env.Service.LoadManifest(env.Game.InstallKey)!;
        var switched = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaDlaa));
        Assert.True(switched.Success, switched.Message);
        Assert.Equal(["KCDDLSS.ini"], switched.AppliedFiles);
        var manifest2 = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.Equal(ProfileKeys.NvidiaDlaa, manifest2.ActiveProfileKey);
        Assert.Equal(manifest1.InstalledUtc, manifest2.InstalledUtc);
        var ini = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("DLAA", ini.Get("Mode"));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        var custom = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaCustom, custom: new Dictionary<string, string> { ["Preset"] = "CNN", ["Mode"] = "Balanced", ["Sharpness"] = "0.6" }));
        Assert.True(custom.Success, custom.Message);
        var ini2 = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("CNN", ini2.Get("Preset"));
        Assert.Equal("Balanced", ini2.Get("Mode"));
        Assert.Equal("0.6", ini2.Get("Sharpness"));
        var bad = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaCustom, custom: new Dictionary<string, string> { ["FrameGeneration"] = "2" }));
        Assert.False(bad.Success);
        Assert.Equal(ExitCodes.InvalidArguments, bad.ExitCode);
        var overridesOnRegular = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality, custom: new Dictionary<string, string> { ["Mode"] = "DLAA" }));
        Assert.False(overridesOnRegular.Success);
        Assert.Equal(ExitCodes.InvalidArguments, overridesOnRegular.ExitCode);
    }

    [Fact]
    public async Task ExistingUnknownProxyDll_BlocksInstall_WithoutChanges()
    {
        using var env = new TestEnvironment();
        File.WriteAllText(Path.Combine(env.BinDir, "dxgi.dll"), "UNKNOWN MOD PROXY");
        var before = env.GameFilesRelative().ToList();
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.False(result.Success);
        Assert.Equal(ExitCodes.Conflict, result.ExitCode);
        Assert.Contains("dxgi.dll", result.Message);
        Assert.NotNull(result.Plan);
        Assert.Contains(result.Plan!.Conflicts, c => c.RelativePath == "dxgi.dll" && c.Kind == ConflictKind.UnknownProxyDll && c.IsBlocking);
        Assert.Equal(before, env.GameFilesRelative().ToList());
        Assert.Equal("UNKNOWN MOD PROXY", File.ReadAllText(Path.Combine(env.BinDir, "dxgi.dll")));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
        Assert.Equal(0, env.DownloadCalls);
    }

    [Fact]
    public async Task ExistingUnknownKcddlssOrVersionBlocks_ButOtherAsiPluginIsNonBlocking()
    {
        using var env = new TestEnvironment();
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.asi"), "ANOTHER KCDDLSS VERSION");
        var blocked = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.False(blocked.Success);
        Assert.Equal(ExitCodes.Conflict, blocked.ExitCode);
        Assert.Contains(blocked.Plan!.Conflicts, c => c.Kind == ConflictKind.UnknownKcddlssVersion);
        File.Delete(Path.Combine(env.BinDir, "KCDDLSS.asi"));
        File.WriteAllText(Path.Combine(env.BinDir, "SomeOtherPlugin.asi"), "OTHER ASI");
        var ok = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(ok.Success, ok.Message);
        Assert.Equal("OTHER ASI", File.ReadAllText(Path.Combine(env.BinDir, "SomeOtherPlugin.asi")));
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.DoesNotContain(manifest.Files, f => f.RelativePath == "SomeOtherPlugin.asi");
    }

    [Fact]
    public async Task AdoptExistingKnownComponents_RequiresFlag_BacksUp_AndUninstallRestores()
    {
        using var env = new TestEnvironment();
        var asiPath = Path.Combine(env.BinDir, "KCDDLSS.asi");
        var verPath = Path.Combine(env.BinDir, "version.dll");
        File.WriteAllText(asiPath, TestEnvironment.AsiOra);
        File.WriteAllText(verPath, TestEnvironment.LoaderOriginal);

        var refused = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.False(refused.Success);
        Assert.Equal(ExitCodes.Conflict, refused.ExitCode);
        Assert.True(refused.Plan!.RequiresAdoption);
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));

        var adopted = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality, adopt: true));
        Assert.True(adopted.Success, adopted.Message);
        Assert.NotNull(adopted.BackupId);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        var asiRecord = manifest.Files.Single(f => f.RelativePath == "KCDDLSS.asi");
        Assert.Equal(FilePreState.Existed, asiRecord.PreState);
        Assert.True(asiRecord.HasBackup);
        Assert.Equal(Hashing.Sha256HexOfText(TestEnvironment.AsiOra), asiRecord.PreSha256);
        var backup = env.Service.Backups.Load(env.Game.InstallKey, adopted.BackupId!)!;
        Assert.Contains(backup.Files, f => f.RelativePath == "KCDDLSS.asi");
        Assert.Contains(backup.Files, f => f.RelativePath == "version.dll");
        Assert.DoesNotContain(backup.Files, f => f.RelativePath == "nvngx_dlss.dll");
        Assert.Equal(Environment.MachineName, backup.MachineName);
        Assert.Equal(GpuVendor.Nvidia, backup.GpuVendor);
        Assert.Equal(env.GameRoot, backup.GameRoot);
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        var uninstall = await env.Service.UninstallAsync(env.Game);
        Assert.True(uninstall.Success, uninstall.Message);
        Assert.Contains("KCDDLSS.asi", uninstall.RestoredFiles);
        Assert.Contains("version.dll", uninstall.RestoredFiles);
        Assert.Equal(TestEnvironment.AsiOra, File.ReadAllText(asiPath));
        Assert.Equal(TestEnvironment.LoaderOriginal, File.ReadAllText(verPath));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.ini")));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
        Assert.True(File.Exists(asiPath));
    }

    [Fact]
    public async Task Uninstall_RemovesOnlyOwnFiles_RestoresPreExistingConfig_KeepsUserModifiedFiles()
    {
        using var env = new TestEnvironment();
        var userIni = "; my own earlier config\r\nMode = Performance\r\nNgxDll = AMDNR\\OptiScaler.dll\r\nFrameGeneration = 0\r\nUserKey = keepme\r\n";
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"), userIni);
        var installed = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(installed.Success, installed.Message);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        var iniRecord = manifest.Files.Single(f => f.RelativePath == "KCDDLSS.ini");
        Assert.Equal(FilePreState.Existed, iniRecord.PreState);
        Assert.True(iniRecord.HasBackup);
        var installedIni = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("Quality", installedIni.Get("Mode"));
        Assert.Null(installedIni.Get("NgxDll")); // AMD provider removed under NVIDIA profile
        Assert.Equal("keepme", installedIni.Get("UserKey")); // user key preserved!

        // Simulate a user modifying one of the installed files after installation
        File.AppendAllText(Path.Combine(env.BinDir, "Ultimate-ASI-Loader-LICENSE.txt"), "\r\nuser note");
        // And add an unrelated user mod file
        File.WriteAllText(Path.Combine(env.BinDir, "Unrelated.asi"), "USER MOD");

        var result = await env.Service.UninstallAsync(env.Game);
        Assert.True(result.Success, result.Message);
        Assert.Contains("Ultimate-ASI-Loader-LICENSE.txt", result.SkippedFiles.Single(s => s.StartsWith("Ultimate-ASI-Loader-LICENSE.txt") && s.Contains("modified")));
        Assert.True(File.Exists(Path.Combine(env.BinDir, "Ultimate-ASI-Loader-LICENSE.txt")));
        Assert.Equal(userIni, Read(env, "KCDDLSS.ini"));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Assert.Equal("USER MOD", Read(env, "Unrelated.asi"));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));

        var again = await env.Service.UninstallAsync(env.Game);
        Assert.False(again.Success);
    }

    [Fact]
    public async Task Repair_RestoresTamperedFiles_AndVerifyDetectsTampering()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var dll = Path.Combine(env.BinDir, "nvngx_dlss.dll");
        File.WriteAllText(dll, "TAMPERED");
        File.Delete(Path.Combine(env.BinDir, "NVIDIA-DLSS-LICENSE.txt"));
        var verify = await env.Service.VerifyAsync(env.Game);
        Assert.False(verify.Success);
        Assert.Contains(verify.Issues, i => i.Message.Contains("nvngx_dlss.dll"));
        Assert.Contains(verify.Issues, i => i.Message.Contains("NVIDIA-DLSS-LICENSE.txt"));

        var repair = await env.Service.RepairAsync(env.Game);
        Assert.True(repair.Success, repair.Message);
        Assert.Equal(TestEnvironment.DlssOriginal, File.ReadAllText(dll));
        Assert.True(File.Exists(Path.Combine(env.BinDir, "NVIDIA-DLSS-LICENSE.txt")));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
    }

    [Fact]
    public async Task ApplyFailure_RollsBackEverything()
    {
        using var env = new TestEnvironment();
        // Make the config destination impossible to write as a file: an existing directory with that name.
        Directory.CreateDirectory(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        var beforeFiles = Directory.EnumerateFiles(env.BinDir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(env.BinDir, f)).OrderBy(x => x).ToList();
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.False(result.Success);
        Assert.True(result.RolledBack);
        Assert.Equal(ExitCodes.InstallFailed, result.ExitCode);
        // Component files applied before the failure must have been removed again
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "version.dll")));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
        Assert.False(File.Exists(env.Paths.JournalFile(env.Game.InstallKey)));
        var afterFiles = Directory.EnumerateFiles(env.BinDir, "*", SearchOption.AllDirectories).Select(f => Path.GetRelativePath(env.BinDir, f)).OrderBy(x => x).ToList();
        Assert.Equal(beforeFiles, afterFiles);
    }

    [Fact]
    public async Task InterruptedTransaction_IsRecoveredFromJournal()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        var iniPath = Path.Combine(env.BinDir, "KCDDLSS.ini");
        var originalIni = File.ReadAllText(iniPath);
        var newIni = originalIni.Replace("Mode = Quality", "Mode = DLAA");
        File.WriteAllText(iniPath, newIni);

        var journal = new InstallJournal
        {
            InstallId = env.Game.InstallKey,
            GameRoot = env.GameRoot,
            BackupId = manifest.BackupId ?? "",
            ProfileKey = ProfileKeys.NvidiaDlaa,
            Backend = GraphicsBackend.Nvidia,
            StartedUtc = DateTimeOffset.UtcNow,
            PreviousManifest = manifest,
            Entries =
            [
                new JournalEntry { RelativePath = "KCDDLSS.ini", Operation = "Overwrite", ExpectedSha256 = Hashing.Sha256HexOfText(newIni), Applied = true, Verified = true },
            ],
        };
        JsonUtil.SaveFile(env.Paths.JournalFile(env.Game.InstallKey), journal);
        Assert.True(File.Exists(env.Paths.JournalFile(env.Game.InstallKey)));

        var recovered = env.Service.RecoverJournal(env.Game.InstallKey);
        Assert.True(recovered);
        Assert.False(File.Exists(env.Paths.JournalFile(env.Game.InstallKey)));
        // The added config file is removed on rollback (it was added by us in the first install)
        Assert.False(File.Exists(iniPath));
        Assert.Equal(ProfileKeys.NvidiaQuality, env.Service.LoadManifest(env.Game.InstallKey)!.ActiveProfileKey);
    }

    [Fact]
    public async Task OfflineMode_FailsWithoutCache_AndSucceedsWithVerifiedCache()
    {
        using var env = new TestEnvironment();
        var offlineFail = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality, offline: true));
        Assert.False(offlineFail.Success);
        Assert.Equal(ExitCodes.ComponentError, offlineFail.ExitCode);
        Assert.Contains("Offline", offlineFail.Message);

        var comp = env.Catalog.Get("kcddlss-nvidia");
        var imported = env.Store.ImportLocalArchive(comp, env.ArchivePath("test-kcddlss-nvidia.zip"));
        Assert.True(File.Exists(imported.ArchivePath));
        var offlineOk = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality, offline: true));
        Assert.True(offlineOk.Success, offlineOk.Message);
        Assert.Equal(0, env.DownloadCalls);
    }

    [Fact]
    public async Task CorruptDownload_IsRejected_AndTemporaryFailureRetries()
    {
        using var env = new TestEnvironment();
        env.CorruptNextDownload = true;
        var corrupt = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.False(corrupt.Success);
        Assert.Equal(ExitCodes.ComponentError, corrupt.ExitCode);
        Assert.Contains("integrity verification", corrupt.Message);
        Assert.Empty(Directory.Exists(env.Paths.ComponentCacheDirectory) ? Directory.EnumerateFiles(env.Paths.ComponentCacheDirectory, "*", SearchOption.AllDirectories) : []);
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));

        // Transient failures: first two attempts throw, third succeeds
        var attempts = 0;
        env.DownloadFailure = (c, url) =>
        {
            attempts++;
            return attempts <= 2 ? new HttpRequestException("simulated network failure") : null;
        };
        var ok = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(ok.Success, ok.Message);
        Assert.Equal(3, attempts);
    }

    [Fact]
    public async Task ComponentStore_LocalImport_ValidatesHash()
    {
        using var env = new TestEnvironment();
        var comp = env.Catalog.Get("kcddlss-nvidia");
        var wrong = Path.Combine(env.BaseDir, "wrong.zip");
        File.WriteAllText(wrong, "not the archive");
        var ex = Assert.Throws<ComponentException>(() => env.Store.ImportLocalArchive(comp, wrong));
        Assert.Contains("not a valid archive", ex.Message);
        var good = env.Store.ImportLocalArchive(comp, env.ArchivePath("test-kcddlss-nvidia.zip"));
        Assert.True(env.Store.VerifyArchiveFile(comp, good.ArchivePath, out _));
        var found = env.Store.FindVerifiedArchive(comp);
        Assert.NotNull(found);
    }

    [Fact]
    public async Task GameRunning_BlocksInstallAndUninstall()
    {
        using var env = new TestEnvironment();
        try
        {
            GameProcessGuard.SimulateRunning = true;
            var blocked = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
            Assert.False(blocked.Success);
            Assert.Equal(ExitCodes.Conflict, blocked.ExitCode);
            Assert.Contains("running", blocked.Message, StringComparison.OrdinalIgnoreCase);
            GameProcessGuard.SimulateRunning = false;
            Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
            GameProcessGuard.SimulateRunning = true;
            var blockedUninstall = await env.Service.UninstallAsync(env.Game);
            Assert.False(blockedUninstall.Success);
            Assert.Contains("running", blockedUninstall.Message, StringComparison.OrdinalIgnoreCase);
            GameProcessGuard.SimulateRunning = false;
            Assert.True((await env.Service.UninstallAsync(env.Game)).Success);
        }
        finally
        {
            GameProcessGuard.SimulateRunning = false;
        }
    }

    [Fact]
    public async Task CancelledInstall_RollsBackAndReportsCancelled()
    {
        using var env = new TestEnvironment();
        using var cts = new CancellationTokenSource();
        cts.Cancel();
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality), ct: cts.Token);
        Assert.False(result.Success);
        Assert.True(result.Cancelled);
        Assert.Equal(ExitCodes.Cancelled, result.ExitCode);
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
    }

    [Fact]
    public async Task UnsupportedHardwareOrProfile_ReturnsUnsupported()
    {
        using var env = new TestEnvironment();
        var amdProfileOnNvidia = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdQuality));
        Assert.False(amdProfileOnNvidia.Success);
        Assert.Equal(ExitCodes.Unsupported, amdProfileOnNvidia.ExitCode);

        var nr = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaNrExperimental));
        Assert.False(nr.Success);
        Assert.Equal(ExitCodes.Unsupported, nr.ExitCode);

        var intel = new TestEnvironment(gpuOverride: "intel:0x46a6:Intel(R) Iris(R) Xe Graphics:128");
        try
        {
            var none = await intel.Service.InstallAsync(intel.Options(ProfileKeys.NvidiaQuality));
            Assert.False(none.Success);
            Assert.Equal(ExitCodes.Unsupported, none.ExitCode);
        }
        finally { intel.Dispose(); }
    }

    [Fact]
    public async Task AmdBackend_FsrOnly_And_NeuralQuality_WithUserWeights_MatchReferenceConfig()
    {
        using var env = new TestEnvironment(gpuOverride: "amd:0x7550:AMD Radeon RX 9070:16191", display: "3840x2160");
        // FSR-only needs no weights
        var fsr = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdFsrOnly));
        Assert.True(fsr.Success, fsr.Message);
        Assert.True(Directory.Exists(Path.Combine(env.BinDir, "AMDNR")));
        var iniFsr = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal(@"AMDNR\OptiScaler.dll", iniFsr.Get("NgxDll"));
        Assert.Equal("Performance", iniFsr.Get("Mode"));
        Assert.False(env.Profiles.Get(ProfileKeys.AmdFsrOnly).Kcddlss.ContainsKey("BadKey"));
        var amdIniFsr = IniDocument.Load(Path.Combine(env.BinDir, "AMDNR", "OptiScaler.ini"));
        Assert.Equal("ffx_12", amdIniFsr.Get("Dx11Upscaler", "Upscalers"));
        Assert.Equal("false", amdIniFsr.Get("Enabled", "DlssNr"));
        Assert.Equal("AMDNR\\OptiScaler", amdIniFsr.Get("OptiDllPath", "Libraries"));
        Assert.Contains("; OptiScaler configuration (test fixture)", File.ReadAllText(Path.Combine(env.BinDir, "AMDNR", "OptiScaler.ini")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        // Neural Rendering quality without imported weights is refused with a clear error and leaves the FSR-only install intact
        var noWeights = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdQuality));
        Assert.False(noWeights.Success);
        Assert.Equal(ExitCodes.ComponentError, noWeights.ExitCode);
        Assert.Contains("Mochi 0.1.1 model weights", noWeights.Message);
        Assert.Equal(ProfileKeys.AmdFsrOnly, env.Service.LoadManifest(env.Game.InstallKey)!.ActiveProfileKey);
        // A wrong folder is also refused
        var wrongDir = Path.Combine(env.BaseDir, "wrong-weights");
        Directory.CreateDirectory(wrongDir);
        foreach (var w in TestEnvironment.WeightFiles) File.WriteAllText(Path.Combine(wrongDir, w.Name), "WRONG");
        var badWeights = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdQuality, weights: wrongDir));
        Assert.False(badWeights.Success);
        Assert.Equal(ExitCodes.ComponentError, badWeights.ExitCode);
        Assert.Contains("SHA-256", badWeights.Message);

        // With valid weights the profile installs and writes the reference AMDNR settings
        var quality = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdQuality, weights: env.WeightsDir));
        Assert.True(quality.Success, quality.Message);
        var ini = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal(@"AMDNR\OptiScaler.dll", ini.Get("NgxDll"));
        Assert.Equal("Performance", ini.Get("Mode"));
        Assert.Equal("1", ini.Get("ShowInfo"));
        var amdIni = IniDocument.Load(Path.Combine(env.BinDir, "AMDNR", "OptiScaler.ini"));
        Assert.Equal("ffx_12", amdIni.Get("Dx11Upscaler", "Upscalers"));
        Assert.Equal("AMDNR\\OptiScaler", amdIni.Get("OptiDllPath", "Libraries"));
        Assert.Equal("true", amdIni.Get("Enabled", "DlssNr"));
        Assert.Equal("mochizuki", amdIni.Get("NrBackend", "DlssNr"));
        Assert.Equal("pre", amdIni.Get("AmdPlacement", "DlssNr"));
        Assert.Equal("100", amdIni.Get("AmdModelScale", "DlssNr"));
        Assert.Equal("1", amdIni.Get("Passes", "DlssNr"));
        Assert.Equal("false", amdIni.Get("AmdFoveatedNr", "DlssNr"));
        Assert.Equal("false", amdIni.Get("AmdFinalImage", "DlssNr"));
        Assert.Equal("auto", amdIni.Get("MochiModel", "DlssNr"));
        Assert.Equal("false", amdIni.Get("Enabled", "FrameGen"));
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.Equal(GraphicsBackend.Amd, manifest.Backend);
        Assert.Contains(manifest.Files, f => f.RelativePath == @"AMDNR\dlssnr-amd\CC_SILVER_AARDWOLD.bin" && f.ComponentId == "mochi-model-weights");
        Assert.Contains("AMDNR\\OptiScaler.ini", quality.AppliedFiles);
        Assert.Contains(@"AMDNR\dlssnr-amd\CC_SILVER_AARDWOLD.bin", quality.AppliedFiles);
        // Overlapping files shipped by two layered components (AMDNR base + Mochi overlay) are applied once; the overlay wins.
        Assert.Equal(manifest.Files.Count, manifest.Files.Select(f => f.RelativePath).Distinct(StringComparer.OrdinalIgnoreCase).Count());
        var sharedPath = Path.Combine(env.BinDir, "AMDNR", "dlssnr-amd", "shaders", "shared.txt");
        Assert.Equal("MOCHI-OVERLAY-VERSION", File.ReadAllText(sharedPath));
        Assert.Single(manifest.Files, f => f.RelativePath == @"AMDNR\dlssnr-amd\shaders\shared.txt");
        var verify = await env.Service.VerifyAsync(env.Game);
        Assert.True(verify.Success, string.Join("; ", verify.Issues.Select(i => i.Message)));
        Assert.Contains(verify.Passed, p => p.Code == "BACKEND_ISOLATION");

        // Foveated profile switch updates only the managed keys and preserves comments
        var fov = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdFoveated, weights: env.WeightsDir));
        Assert.True(fov.Success, fov.Message);
        var amdIniFov = IniDocument.Load(Path.Combine(env.BinDir, "AMDNR", "OptiScaler.ini"));
        Assert.Equal("true", amdIniFov.Get("AmdFoveatedNr", "DlssNr"));
        Assert.Contains("; OptiScaler configuration (test fixture)", File.ReadAllText(Path.Combine(env.BinDir, "AMDNR", "OptiScaler.ini")));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        // Uninstall removes weights, AMDNR tree and config
        var un = await env.Service.UninstallAsync(env.Game);
        Assert.True(un.Success, un.Message);
        Assert.False(Directory.Exists(Path.Combine(env.BinDir, "AMDNR")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.ini")));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
    }

    [Fact]
    public async Task BackendSwitch_RemovesPreviousBackend_NoConfigurationMixing()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        Assert.True(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));

        env.UseHardware("amd:0x7550:AMD Radeon RX 9070:16191", "3840x2160");
        var amd = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdQuality, weights: env.WeightsDir));
        Assert.True(amd.Success, amd.Message);
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "NVIDIA-DLSS-LICENSE.txt")));
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.Equal(GraphicsBackend.Amd, manifest.Backend);
        Assert.DoesNotContain(manifest.Files, f => f.RelativePath.Contains("nvngx", StringComparison.OrdinalIgnoreCase));
        var ini = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal(@"AMDNR\OptiScaler.dll", ini.Get("NgxDll"));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        // Back to NVIDIA: AMDNR tree and NgxDll disappear
        env.UseHardware("nvidia:0x2488:NVIDIA GeForce RTX 3070:8192", "1920x1080");
        var nv = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(nv.Success, nv.Message);
        Assert.False(Directory.Exists(Path.Combine(env.BinDir, "AMDNR")));
        var iniNv = IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.False(iniNv.ContainsKey("NgxDll"));
        Assert.Equal("Quality", iniNv.Get("Mode"));
        Assert.DoesNotContain(env.Service.LoadManifest(env.Game.InstallKey)!.Files, f => f.RelativePath.StartsWith("AMDNR", StringComparison.OrdinalIgnoreCase));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
    }

    [Theory]
    [InlineData("Путь с пробелами")]
    [InlineData("Kingdom Come — café française")]
    [InlineData("Игра Königstraße éspace")]
    public async Task PathsWithSpacesCyrillicAndFrenchCharacters_Work(string subPath)
    {
        using var env = new TestEnvironment(subPath);
        var result = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(result.Success, result.Message);
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
        var un = await env.Service.UninstallAsync(env.Game);
        Assert.True(un.Success, un.Message);
    }

    [Fact]
    public async Task BackupCrossMachineRestore_IsRefused()
    {
        using var env = new TestEnvironment();
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"), "Mode = Quality\n");
        var installed = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(installed.Success, installed.Message);
        var backupId = installed.BackupId!;

        // Same machine: restore works
        var ok = await env.Service.RestoreBackupAsync(env.Game, backupId);
        Assert.True(ok.Success, ok.Message);
        Assert.Equal("Mode = Quality\n", File.ReadAllText(Path.Combine(env.BinDir, "KCDDLSS.ini")));

        // Tamper the backup metadata to look like it came from another machine/vendor: restore must be refused
        var backupDir = env.Paths.BackupDirectory(env.Game.InstallKey, backupId);
        var manifestPath = Path.Combine(backupDir, "backup-manifest.json");
        var b = JsonUtil.Deserialize<BackupManifest>(File.ReadAllText(manifestPath))!;
        JsonUtil.SaveFile(manifestPath, b with { MachineName = "OTHER-PC" });
        var refused = await env.Service.RestoreBackupAsync(env.Game, backupId);
        Assert.False(refused.Success);
        Assert.Contains("Cross-computer", refused.Message);
        JsonUtil.SaveFile(manifestPath, b with { GpuVendor = GpuVendor.Amd });
        var refusedVendor = await env.Service.RestoreBackupAsync(env.Game, backupId);
        Assert.False(refusedVendor.Success);
        Assert.Contains("cannot be restored", refusedVendor.Message);
        JsonUtil.SaveFile(manifestPath, b);
        Assert.True((await env.Service.RestoreBackupAsync(env.Game, backupId)).Success);
    }

    [Fact]
    public async Task DiagnosticsAndExport_AfterSyntheticLog_AreRuntimeVerifiedAndSanitized()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        // Before any game run the state is Configured / NotTested
        var before = await env.Service.DiagnoseAsync(env.Game);
        Assert.Equal(Core.Models.RunState.NotTested, before.Run.State);
        Assert.Contains(before.Checks, c => c.Id == "installation" && c.Passed);

        // Synthetic NVIDIA NGX native log with the game's own path (fixture root, containing a temp path)
        var log = $$"""
            10:00:00.000 KCD DLSS 2.0.5
            10:00:00.001 config: KCDDLSS.ini MipBias 1, ObjectMV 1, Probe 0, Sharpness 0%, Jitter 1, VelocityPatch 1, DLSS 1, MenuRows 1, Mode 2 (-1 auto), Preset 0/0, MipBiasOffset -1000 milli, Prereq 1, GIFullRes 1, InventoryFix 1, NgxDll "", Exec ""
            10:00:00.002 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
            10:00:00.003 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
            10:00:00.004 env: Windows 10.0 build 26200
            10:00:00.005 env: game {{env.Game.ExecutablePath}}
            10:00:00.006 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
            10:00:05.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
            10:00:05.100 exec(ini): mode Quality: native 1920x1080 -> render 1280x720 (NGX optimal settings)
            10:00:05.200 dlss: render preset Transformer: this mode gets preset K (value 11), K in every mode on RTX 20 / 30
            10:00:05.300 dlss: CreateFeature 1280x720 -> 1920x1080 Quality, flags 0x4a: result 0x1
            10:00:05.400 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
            10:00:12.000 dlss: 1000 frames upscaled so far, 0 errors
            """;
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.log"), log);
        var report = await env.Service.DiagnoseAsync(env.Game);
        Assert.Equal(RunState.RuntimeVerified, report.Run.State);
        Assert.Equal(VerificationStatus.RuntimeVerified, report.Run.Verification);
        Assert.Equal("NVIDIA DLSS (driver NGX)", report.Run.ActiveBackend);
        Assert.False(report.Run.FallbackDetected);
        Assert.Contains(report.Checks, c => c.Id == "runtime" && c.Passed);

        var zipPath = Path.Combine(env.BaseDir, "export", "diag.zip");
        var produced = env.Service.ExportDiagnostics(env.Game, report, zipPath);
        Assert.Equal(zipPath, produced);
        using var zip = ZipFile.OpenRead(zipPath);
        var names = zip.Entries.Select(e => e.FullName).ToList();
        Assert.Contains("summary.json", names);
        Assert.Contains("logs/KCDDLSS.log", names);
        Assert.Contains("logs/KCDDLSS.ini", names);
        Assert.Contains("manifest/install-manifest.json", names);
        Assert.DoesNotContain(names, n => n.EndsWith(".dll") || n.EndsWith(".asi") || n.EndsWith(".exe"));
        var leaks = new List<string>();
        foreach (var entry in zip.Entries)
        {
            using var sr = new StreamReader(entry.Open());
            var text = sr.ReadToEnd();
            if (text.Contains("kcdne-it-", StringComparison.OrdinalIgnoreCase)) leaks.Add(entry.FullName + ": temp path");
            if (text.Contains(Environment.UserName, StringComparison.OrdinalIgnoreCase)) leaks.Add(entry.FullName + ": user name");
            if (text.Contains(Environment.MachineName, StringComparison.OrdinalIgnoreCase)) leaks.Add(entry.FullName + ": machine name");
            if (text.Contains("König", StringComparison.OrdinalIgnoreCase)) leaks.Add(entry.FullName + ": game name leak");
        }
        Assert.True(leaks.Count == 0, "Privacy leaks: " + string.Join("; ", leaks.Distinct()));
        using (var sr = new StreamReader(zip.GetEntry("logs/KCDDLSS.log")!.Open()))
        {
            Assert.Contains("<GAME_ROOT>", sr.ReadToEnd());
        }
    }

    [Fact]
    public async Task GameDetector_IsUsedForManualResolution_AndReferenceExclusionIsEnforced()
    {
        // A game-like folder inside a reference directory is never treated as a local installation.
        using var reference = new TestEnvironment(subPath: Path.Combine("AMD-Reference", "Win64"));
        reference.Service.GameResolverOverride = null;
        Assert.True(reference.Service.Conflicts is not null);
        var detector = new GameDetector([reference.BaseDir]);
        Assert.True(detector.IsExcludedPath(reference.GameRoot));
        var excluded = await reference.Service.InstallAsync(reference.Options(ProfileKeys.NvidiaQuality));
        Assert.False(excluded.Success);
        Assert.Equal(ExitCodes.GameNotFound, excluded.ExitCode);

        // A structurally complete folder with an unrecognised build is rejected as unsupported (never silently installed).
        using var unknown = new TestEnvironment();
        unknown.Service.GameResolverOverride = null;
        var result = await unknown.Service.InstallAsync(unknown.Options(ProfileKeys.NvidiaQuality));
        Assert.False(result.Success);
        Assert.Equal(ExitCodes.Unsupported, result.ExitCode);
        Assert.Contains("not supported", result.Message, StringComparison.OrdinalIgnoreCase);
    }
}
