using System.Text;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Diagnostics;
using KcdNeuralEdition.Infrastructure.Install;
using Xunit;

namespace KcdNeuralEdition.IntegrationTests;

public class Alpha2FlowTests
{
    private const string VerifiedNvidiaLog = """
        10:00:00.000 KCD DLSS 2.0.5
        10:00:00.001 config: KCDDLSS.ini MipBias 1, ObjectMV 1, Probe 0, Sharpness 0%, Jitter 1, VelocityPatch 1, DLSS 1, MenuRows 1, Mode 2 (-1 auto), Preset 0/0, MipBiasOffset -1000 milli, Prereq 1, GIFullRes 1, InventoryFix 1, NgxDll "", Exec ""
        10:00:00.002 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
        10:00:00.003 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
        10:00:00.006 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
        10:00:05.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
        10:00:05.100 exec(ini): mode Quality: native 1920x1080 -> render 1280x720 (NGX optimal settings)
        10:00:05.200 dlss: render preset Transformer: this mode gets preset K (value 11), K in every mode on RTX 20 / 30
        10:00:05.300 dlss: CreateFeature 1280x720 -> 1920x1080 Quality, flags 0x4a: result 0x1
        10:00:05.400 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
        10:00:12.000 dlss: 1000 frames upscaled so far, 0 errors
        """;

    [Fact]
    public async Task StaleLogFromBeforeInstallation_IsNotReportedAsRuntimeVerified()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var logPath = Path.Combine(env.BinDir, "KCDDLSS.log");
        File.WriteAllText(logPath, VerifiedNvidiaLog, Encoding.UTF8);

        // Fresh log (written after the manifest was updated) genuinely verifies the run.
        var fresh = await env.Service.DiagnoseAsync(env.Game);
        Assert.Equal(RunState.RuntimeVerified, fresh.Run.State);
        Assert.False(fresh.Run.StaleLogDetected);

        // The same log left over from before a reinstall/reconfigure must not count as evidence.
        File.SetLastWriteTimeUtc(logPath, DateTime.UtcNow.AddMinutes(-30));
        var stale = await env.Service.DiagnoseAsync(env.Game);
        Assert.Equal(RunState.NotTested, stale.Run.State);
        Assert.True(stale.Run.StaleLogDetected);
        Assert.Contains("before the current installation", stale.Run.Summary, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(stale.Checks, c => c.Id == "runtime" && c.Passed);
    }

    [Fact]
    public async Task RunAnalyzer_StaleTimestampCheck_HasTwoSecondTolerance()
    {
        var profile = ProfileCatalog.LoadEmbedded().Get(ProfileKeys.NvidiaQuality);
        var parsed = KcddlssLogParser.Parse(VerifiedNvidiaLog);
        var installTime = new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero);
        // one second older than install time is tolerated (file-system granularity)
        var tolerated = RunAnalyzer.Analyze(profile, parsed, null, 1920, 1080, installTime, installTime.AddSeconds(-1));
        Assert.False(tolerated.StaleLogDetected);
        Assert.Equal(RunState.RuntimeVerified, tolerated.State);
        var stale = RunAnalyzer.Analyze(profile, parsed, null, 1920, 1080, installTime, installTime.AddSeconds(-10));
        Assert.True(stale.StaleLogDetected);
        Assert.Equal(RunState.NotTested, stale.State);
    }

    [Fact]
    public async Task PendingJournal_IsReportedByVerify_AndRecoveredByRecoverInterrupted()
    {
        using var env = new TestEnvironment();
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        var iniPath = Path.Combine(env.BinDir, "KCDDLSS.ini");
        var originalIni = File.ReadAllText(iniPath);
        // Simulate the rollback copy a real reconfiguration creates before overwriting KCDDLSS.ini.
        var rollbackBackup = env.Service.CreateBackupNow(env.Game);
        var backupRecord = rollbackBackup.Files.Single(f => f.RelativePath == "KCDDLSS.ini");
        var newIni = originalIni.Replace("Mode = Quality", "Mode = DLAA");
        File.WriteAllText(iniPath, newIni);

        var journal = new InstallJournal
        {
            InstallId = env.Game.InstallKey,
            GameRoot = env.GameRoot,
            BackupId = rollbackBackup.BackupId,
            ProfileKey = ProfileKeys.NvidiaDlaa,
            Backend = GraphicsBackend.Nvidia,
            StartedUtc = DateTimeOffset.UtcNow,
            PreviousManifest = manifest,
            Entries =
            [
                new JournalEntry
                {
                    RelativePath = "KCDDLSS.ini", Operation = "Overwrite", ExpectedSha256 = Hashing.Sha256HexOfText(newIni), Applied = true, Verified = true,
                    HadPreviousFile = true, BackupId = rollbackBackup.BackupId, BackupRelativePath = backupRecord.BackupRelativePath,
                    PreviousSha256 = Hashing.Sha256HexOfText(originalIni),
                },
            ],
        };
        JsonUtil.SaveFile(env.Paths.JournalFile(env.Game.InstallKey), journal);

        var info = env.Service.GetRecoveryInfo(env.Game);
        Assert.True(info.Pending);
        Assert.Equal(ProfileKeys.NvidiaDlaa, info.ProfileKey);
        Assert.Equal(1, info.EntryCount);
        Assert.Equal(1, info.AppliedCount);

        var verify = await env.Service.VerifyAsync(env.Game);
        Assert.False(verify.Success);
        Assert.Contains(verify.Issues, i => i.Code == "RECOVERY_REQUIRED");

        var recovered = env.Service.RecoverInterrupted(env.Game);
        Assert.True(recovered.Success, recovered.Message);
        Assert.False(env.Service.HasPendingJournal(env.Game.InstallKey));
        Assert.Equal(ProfileKeys.NvidiaQuality, env.Service.LoadManifest(env.Game.InstallKey)!.ActiveProfileKey);
        Assert.True(File.Exists(iniPath));
        Assert.Equal(originalIni, File.ReadAllText(iniPath)); // previous configuration restored, not deleted
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        // Idempotent when there is nothing to recover.
        Assert.True(env.Service.RecoverInterrupted(env.Game).Success);
    }

    [Fact]
    public async Task Rollback_FailsSafely_WhenBackupFileIsMissing()
    {
        using var env = new TestEnvironment();
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"), "Mode = Performance\n");
        Assert.True((await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality))).Success);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        var iniRecord = manifest.Files.Single(f => f.RelativePath == "KCDDLSS.ini");
        Assert.NotNull(iniRecord.BackupId);
        // Remove the backup file, change the game file and write a journal claiming the change was applied.
        var backupPath = env.Service.Backups.GetBackupFilePath(env.Game.InstallKey, iniRecord.BackupId!, iniRecord.BackupRelativePath!);
        File.Delete(backupPath);
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"), "Mode = DLAA\n");
        var journal = new InstallJournal
        {
            InstallId = env.Game.InstallKey,
            GameRoot = env.GameRoot,
            BackupId = iniRecord.BackupId!,
            ProfileKey = ProfileKeys.NvidiaDlaa,
            Backend = GraphicsBackend.Nvidia,
            StartedUtc = DateTimeOffset.UtcNow,
            PreviousManifest = manifest,
            Entries =
            [
                new JournalEntry
                {
                    RelativePath = "KCDDLSS.ini", Operation = "Overwrite", Applied = true, Verified = true,
                    HadPreviousFile = true, BackupId = iniRecord.BackupId, BackupRelativePath = iniRecord.BackupRelativePath,
                    PreviousSha256 = iniRecord.PreSha256,
                },
            ],
        };
        JsonUtil.SaveFile(env.Paths.JournalFile(env.Game.InstallKey), journal);

        Assert.False(env.Service.RecoverJournal(env.Game.InstallKey));
        Assert.True(File.Exists(env.Paths.JournalFile(env.Game.InstallKey))); // journal kept so recovery can be retried
        Assert.Equal("Mode = DLAA\n", File.ReadAllText(Path.Combine(env.BinDir, "KCDDLSS.ini")));
    }

    [Fact]
    public async Task RestoreBackup_RemovesCurrentIntegration_AndRestoresTheSnapshotConsistently()
    {
        using var env = new TestEnvironment();
        var iniPath = Path.Combine(env.BinDir, "KCDDLSS.ini");
        File.WriteAllText(iniPath, "; user original\r\nMode = Performance\r\n");
        var installed = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaQuality));
        Assert.True(installed.Success, installed.Message);
        Assert.NotNull(installed.BackupId);
        Assert.True(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));

        var restored = await env.Service.RestoreBackupAsync(env.Game, installed.BackupId!);
        Assert.True(restored.Success, restored.Message);
        Assert.Contains("KCDDLSS.ini", restored.RestoredFiles);
        Assert.Equal("; user original\r\nMode = Performance\r\n", File.ReadAllText(iniPath));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "nvngx_dlss.dll")));
        Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));

        // Invalid/traversal backup ids are rejected.
        Assert.False((await env.Service.RestoreBackupAsync(env.Game, "..\\..\\other")).Success);
    }

    [Fact]
    public async Task UserProfile_CanBeInstalledAndVerified_ThroughTheSameEngine()
    {
        using var env = new TestEnvironment();
        var store = new UserProfileStore(Path.Combine(env.DataDir, "profiles"), ProfileCatalog.LoadEmbedded());
        var created = store.CreateFromBase(ProfileKeys.NvidiaQuality, "My DLAA");
        store.UpdateOverrides(created.Key, new Dictionary<string, string> { ["Mode"] = "DLAA", ["Preset"] = "CNN", ["Sharpness"] = "0.6" }, null);
        var catalog = store.BuildCatalog();
        env.Service.UpdateProfiles(catalog);

        var result = await env.Service.InstallAsync(env.Options(created.Key));
        Assert.True(result.Success, result.Message);
        Assert.Equal(created.Key, env.Service.LoadManifest(env.Game.InstallKey)!.ActiveProfileKey);
        var ini = Core.Ini.IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("DLAA", ini.Get("Mode"));
        Assert.Equal("CNN", ini.Get("Preset"));
        Assert.Equal("0.6", ini.Get("Sharpness"));
        Assert.Equal("0", ini.Get("FrameGeneration"));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
    }

    [Fact]
    public async Task CustomProfileOverrides_ArePersisted_UsedByVerifyAnalyzeAndRepair()
    {
        using var env = new TestEnvironment();
        var overrides = new Dictionary<string, string> { ["Mode"] = "DLAA", ["Preset"] = "CNN", ["Sharpness"] = "0.3" };
        var installed = await env.Service.InstallAsync(env.Options(ProfileKeys.NvidiaCustom, custom: overrides));
        Assert.True(installed.Success, installed.Message);
        var manifest = env.Service.LoadManifest(env.Game.InstallKey)!;
        Assert.Equal("DLAA", manifest.KcddlssOverrides["Mode"]);
        Assert.Equal("CNN", manifest.KcddlssOverrides["Preset"]);
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);

        // Runtime analysis must expect the custom DLAA/CNN values, not the catalog defaults.
        var log = """
            10:00:00.000 KCD DLSS 2.0.5
            10:00:00.001 config: KCDDLSS.ini MipBias 1, ObjectMV 1, Probe 0, Sharpness 0%, Jitter 1, VelocityPatch 1, DLSS 1, MenuRows 1, Mode 2 (-1 auto), Preset 0/0, MipBiasOffset -1000 milli, Prereq 1, GIFullRes 1, InventoryFix 1, NgxDll "", Exec ""
            10:00:00.002 NGX core from the driver: C:\WINDOWS\System32\DriverStore\nv_dispi.inf\_nvngx.dll
            10:00:00.003 NGX exports: Init_ProjectID yes, Init_Ext yes, Shutdown1 yes, GetCapabilityParameters yes, AllocateParameters yes, Create/Release/Evaluate yes
            10:00:00.006 env: adapter 0: "NVIDIA GeForce RTX 3070", vendor 0x10de, device 0x2488, 8017 MB, 1 display
            10:00:05.000 NVSDK_NGX_D3D11_Init_ProjectID: result 0x1
            10:00:05.100 exec(ini): mode DLAA: native 1920x1080 -> render 1920x1080 (DLSS at the output size)
            10:00:05.200 dlss: render preset CNN: this mode gets preset F (value 6)
            10:00:05.300 dlss: CreateFeature 1920x1080 -> 1920x1080 DLAA, flags 0x4a: result 0x1
            10:00:05.400 dlss: frame 0 evaluated and copied to the target; samplers with mip bias 0, jitter 0/0 mpx
            10:00:12.000 dlss: 1000 frames upscaled so far, 0 errors
            """;
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.log"), log, Encoding.UTF8);
        var diagnosis = await env.Service.DiagnoseAsync(env.Game);
        Assert.Equal(RunState.RuntimeVerified, diagnosis.Run.State);
        Assert.Empty(diagnosis.Run.CriteriaFailed);

        // Repair keeps the custom overrides instead of reverting to the catalog defaults.
        File.WriteAllText(Path.Combine(env.BinDir, "KCDDLSS.ini"), "Mode = Performance\nPreset = Transformer\nSharpness = 0\nFrameGeneration = 0\n");
        Assert.False((await env.Service.VerifyAsync(env.Game)).Success);
        var repaired = await env.Service.RepairAsync(env.Game);
        Assert.True(repaired.Success, repaired.Message);
        var ini = Core.Ini.IniDocument.Load(Path.Combine(env.BinDir, "KCDDLSS.ini"));
        Assert.Equal("DLAA", ini.Get("Mode"));
        Assert.Equal("CNN", ini.Get("Preset"));
        Assert.Equal("0.3", ini.Get("Sharpness"));
        Assert.True((await env.Service.VerifyAsync(env.Game)).Success);
    }

    [Fact]
    public async Task JunctionInsideBinDirectory_IsRefused_AndNothingIsWrittenOutside()
    {
        using var env = new TestEnvironment(gpuOverride: "amd:0x7550:AMD Radeon RX 9070:16191", display: "3840x2160");
        var outside = Path.Combine(env.BaseDir, "outside");
        Directory.CreateDirectory(outside);
        var junction = Path.Combine(env.BinDir, "AMDNR");
        var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{outside}\"")
        {
            UseShellExecute = false,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = true,
        };
        using (var proc = System.Diagnostics.Process.Start(psi)!)
        {
            proc.WaitForExit(5000);
        }
        if (!Directory.Exists(junction) || !PathSafety.IsReparsePoint(junction))
        {
            return; // junction creation unavailable in this environment
        }
        try
        {
            var result = await env.Service.InstallAsync(env.Options(ProfileKeys.AmdFsrOnly));
            Assert.False(result.Success);
            Assert.True(result.RolledBack);
            Assert.Contains("symbolic link or junction", result.Message, StringComparison.OrdinalIgnoreCase);
            Assert.Empty(Directory.EnumerateFileSystemEntries(outside));
            Assert.Null(env.Service.LoadManifest(env.Game.InstallKey));
            Assert.False(File.Exists(Path.Combine(env.BinDir, "KCDDLSS.asi")));
        }
        finally
        {
            try { Directory.Delete(junction); } catch { }
        }
    }
}
