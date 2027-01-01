using System.Text;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Configuration;
using KcdNeuralEdition.Core.Ini;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Diagnostics;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Diagnostics;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.Platform;

namespace KcdNeuralEdition.Infrastructure.Install;

public sealed partial class InstallationService
{
    // ------------------------------------------------------------------ Uninstall / restore

    public Task<CleanupResult> UninstallAsync(GameInstallation game, IProgress<ProgressReport>? progress = null, CancellationToken ct = default)
        => Task.Run(() => UninstallCoreAsync(game, null, progress ?? new Progress<ProgressReport>(), ct), ct);

    private async Task<CleanupResult> UninstallCoreAsync(GameInstallation game, HardwareSnapshot? hardware, IProgress<ProgressReport> progress, CancellationToken ct)
    {
        await Task.Yield();
        var installKey = game.InstallKey;
        if (File.Exists(_paths.JournalFile(installKey)))
        {
            RecoverJournal(installKey);
        }
        var manifest = LoadManifest(installKey);
        if (manifest is null)
        {
            return new CleanupResult { Success = false, Message = "Nothing to uninstall: no installation manifest for this game." };
        }
        if (_guard.IsGameRunning())
        {
            return new CleanupResult { Success = false, Message = "Kingdom Come: Deliverance is running. Close the game first." };
        }

        var removed = new List<string>();
        var restored = new List<string>();
        var skipped = new List<string>();
        var errors = new List<string>();
        var bin = game.BinDirectory;
        var total = manifest.Files.Count;
        var index = 0;
        var now = DateTimeOffset.UtcNow;

        foreach (var record in manifest.Files.OrderByDescending(f => f.RelativePath.Length))
        {
            ct.ThrowIfCancellationRequested();
            index++;
            progress.Report(new ProgressReport { Stage = "uninstall", Message = $"Removing {record.RelativePath}", Percent = index * 100.0 / Math.Max(1, total) });
            var dest = PathSafety.CombineUnderRoot(bin, record.RelativePath);
            var reparsePoint = PathSafety.FindReparsePointUnderRoot(bin, dest);
            if (reparsePoint is not null)
            {
                errors.Add($"Refusing to touch '{record.RelativePath}' through a symbolic link or junction: {reparsePoint}");
                continue;
            }
            if (!File.Exists(dest))
            {
                skipped.Add(record.RelativePath + " (already absent)");
                continue;
            }
            var current = Hashing.Sha256Hex(dest);
            if (!string.Equals(current, record.PostSha256, StringComparison.OrdinalIgnoreCase))
            {
                skipped.Add(record.RelativePath + " (modified by user; kept)");
                continue;
            }
            if (record.PreState == FilePreState.DidNotExist)
            {
                try
                {
                    File.Delete(dest);
                    removed.Add(record.RelativePath);
                }
                catch (Exception ex)
                {
                    errors.Add($"Could not remove {record.RelativePath}: {ex.Message}");
                }
            }
            else
            {
                // Restore the pre-installation file from its verified backup.
                string? backupPath = null;
                if (record.BackupId is not null && record.BackupRelativePath is not null)
                {
                    backupPath = _backups.GetBackupFilePath(installKey, record.BackupId, record.BackupRelativePath);
                }
                if (backupPath is null || !File.Exists(backupPath))
                {
                    errors.Add($"Backup for '{record.RelativePath}' is missing; the file was left untouched.");
                    continue;
                }
                if (record.PreSha256 is not null && !string.Equals(Hashing.Sha256Hex(backupPath), record.PreSha256, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"Backup for '{record.RelativePath}' failed integrity check; the file was left untouched.");
                    continue;
                }
                try
                {
                    var tmp = dest + ".kcdne-restore.tmp";
                    File.Copy(backupPath, tmp, overwrite: true);
                    File.Move(tmp, dest, overwrite: true);
                    restored.Add(record.RelativePath);
                }
                catch (Exception ex)
                {
                    errors.Add($"Could not restore {record.RelativePath}: {ex.Message}");
                }
            }
        }

        // Remove only directories that were created by this installation and are empty.
        foreach (var dir in manifest.CreatedDirectories.OrderByDescending(d => d.Length))
        {
            try
            {
                var full = PathSafety.CombineUnderRoot(bin, dir);
                if (Directory.Exists(full) && !Directory.EnumerateFileSystemEntries(full).Any())
                {
                    Directory.Delete(full);
                }
            }
            catch { }
        }

        if (errors.Count == 0)
        {
            DeleteManifest(installKey);
            TryDeleteDirectory(_paths.InstallDirectory(installKey));
            _logger.Info("uninstall", $"Uninstalled {manifest.Backend} / {manifest.ActiveProfileKey}: {removed.Count} removed, {restored.Count} restored, {skipped.Count} skipped.");
            return new CleanupResult
            {
                Success = true,
                Message = $"Integration removed: {removed.Count} file(s) deleted, {restored.Count} original file(s) restored, {skipped.Count} skipped.",
                RemovedFiles = removed,
                RestoredFiles = restored,
                SkippedFiles = skipped,
            };
        }
        _logger.Error("uninstall", "Uninstall finished with errors: " + string.Join("; ", errors));
        return new CleanupResult
        {
            Success = false,
            Message = "Uninstall did not complete cleanly; the installation manifest was kept so the operation can be retried.",
            RemovedFiles = removed,
            RestoredFiles = restored,
            SkippedFiles = skipped,
            Errors = errors,
        };
    }

    public async Task<CleanupResult> RepairAsync(GameInstallation game, IProgress<ProgressReport>? progress = null, CancellationToken ct = default)
    {
        progress ??= new Progress<ProgressReport>();
        var manifest = LoadManifest(game);
        if (manifest is null)
        {
            return new CleanupResult { Success = false, Message = "Nothing to repair: the integration is not installed." };
        }
        var profile = _profiles.Find(manifest.ActiveProfileKey);
        if (profile is null)
        {
            return new CleanupResult { Success = false, Message = $"Active profile '{manifest.ActiveProfileKey}' is unknown to this version." };
        }
        progress.Report(new ProgressReport { Stage = "repair", Message = $"Re-applying profile '{profile.Key}' from verified archives...", Percent = 5 });
        var hardware = _hardwareProvider();
        Dictionary<string, string>? custom = null;
        if (manifest.KcddlssOverrides.Count > 0 || manifest.AmdnrOverrides.Count > 0)
        {
            custom = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in manifest.KcddlssOverrides) custom[kv.Key] = kv.Value;
            foreach (var kv in manifest.AmdnrOverrides) custom[kv.Key] = kv.Value;
        }
        var options = new InstallOptions
        {
            GameRoot = game.RootPath,
            ProfileKey = profile.Key,
            Backend = manifest.Backend,
            Offline = false,
            AdoptExisting = true,
            HardwareOverride = hardware,
            CustomSettings = custom,
        };
        var result = await InstallCoreAsync(options, progress, ct).ConfigureAwait(false);
        return new CleanupResult
        {
            Success = result.Success,
            Message = result.Message,
            RemovedFiles = [],
            RestoredFiles = [],
            SkippedFiles = [],
            Errors = result.Errors,
        };
    }

    public BackupManifest CreateBackupNow(GameInstallation game, HardwareSnapshot? hardware = null)
    {
        hardware ??= _hardwareProvider();
        var installKey = game.InstallKey;
        var manifest = LoadManifest(installKey);
        var files = new List<(string, string)>();
        var names = new HashSet<string>(ConflictDetector.ProxyDllNames, StringComparer.OrdinalIgnoreCase) { "KCDDLSS.asi", "KCDDLSS.ini", "nvngx_dlss.dll", "Ultimate-ASI-Loader-LICENSE.txt", "NVIDIA-DLSS-LICENSE.txt" };
        foreach (var n in names)
        {
            var p = Path.Combine(game.BinDirectory, n);
            if (File.Exists(p)) files.Add((n, p));
        }
        if (manifest is not null)
        {
            foreach (var f in manifest.Files)
            {
                var p = Path.Combine(game.BinDirectory, f.RelativePath);
                if (File.Exists(p) && !files.Any(x => string.Equals(x.Item1, f.RelativePath, StringComparison.OrdinalIgnoreCase)))
                {
                    files.Add((f.RelativePath, p));
                }
            }
        }
        var backup = _backups.CreateBackup(installKey, game.RootPath, hardware.SelectedGpu, Environment.MachineName, "manual", files);
        return backup;
    }

    public Task<CleanupResult> RestoreBackupAsync(GameInstallation game, string backupId, CancellationToken ct = default)
        => Task.Run(() => RestoreBackupCoreAsync(game, backupId, ct), ct);

    /// <summary>Restores a verified backup snapshot of this game. If an integration is currently installed it is removed
    /// first (own files only, verified backups), so the game folder is never left in a mixed half-restored state.</summary>
    private async Task<CleanupResult> RestoreBackupCoreAsync(GameInstallation game, string backupId, CancellationToken ct)
    {
        await Task.Yield();
        var installKey = game.InstallKey;
        if (_guard.IsGameRunning())
        {
            return new CleanupResult { Success = false, Message = "Kingdom Come: Deliverance is running. Close the game first." };
        }
        if (string.IsNullOrWhiteSpace(backupId) || backupId.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || backupId.Contains("..", StringComparison.Ordinal))
        {
            return new CleanupResult { Success = false, Message = "Invalid backup id." };
        }
        var backup = _backups.Load(installKey, backupId);
        if (backup is null)
        {
            return new CleanupResult { Success = false, Message = $"Backup '{backupId}' was not found." };
        }
        if (!string.Equals(backup.InstallId, installKey, StringComparison.OrdinalIgnoreCase))
        {
            return new CleanupResult { Success = false, Message = "Backup belongs to a different installation." };
        }
        var hardware = _hardwareProvider();
        var currentVendor = hardware.SelectedGpu?.Vendor ?? (backup.GpuVendor == GpuVendor.Unknown ? GpuVendor.Unknown : backup.GpuVendor);
        if (!BackupService.CanRestoreOnThisMachine(backup, game.RootPath, Environment.MachineName, currentVendor, out var reason))
        {
            return new CleanupResult { Success = false, Message = reason, Errors = [reason] };
        }
        if (!_backups.VerifyBackup(backup, out var backupErrors))
        {
            return new CleanupResult { Success = false, Message = "Backup integrity check failed: " + string.Join("; ", backupErrors), Errors = backupErrors };
        }
        if (LoadManifest(installKey) is not null)
        {
            var uninstall = await UninstallCoreAsync(game, hardware, new Progress<ProgressReport>(), ct).ConfigureAwait(false);
            if (!uninstall.Success)
            {
                return new CleanupResult
                {
                    Success = false,
                    Message = "Could not remove the current integration before restoring the backup; nothing was restored from the selected backup. " + uninstall.Message,
                    Errors = uninstall.Errors,
                };
            }
        }
        var restored = new List<string>();
        var errors = new List<string>();
        foreach (var f in backup.Files.Where(f => f.ExistedBefore))
        {
            ct.ThrowIfCancellationRequested();
            var src = _backups.GetBackupFilePath(installKey, backupId, f.BackupRelativePath);
            var dest = PathSafety.CombineUnderRoot(game.BinDirectory, f.RelativePath);
            try
            {
                var reparsePoint = PathSafety.FindReparsePointUnderRoot(game.BinDirectory, dest);
                if (reparsePoint is not null)
                {
                    errors.Add($"{f.RelativePath}: refusing to restore through a symbolic link or junction ({reparsePoint}).");
                    continue;
                }
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                var tmp = dest + ".kcdne-restore.tmp";
                File.Copy(src, tmp, overwrite: true);
                File.Move(tmp, dest, overwrite: true);
                var hash = Hashing.Sha256Hex(dest);
                if (!string.Equals(hash, f.Sha256, StringComparison.OrdinalIgnoreCase))
                {
                    errors.Add($"{f.RelativePath}: restored file failed SHA-256 verification.");
                    continue;
                }
                restored.Add(f.RelativePath);
                f.Restored = true;
            }
            catch (Exception ex)
            {
                errors.Add($"{f.RelativePath}: {ex.Message}");
            }
        }
        try
        {
            JsonUtil.SaveFile(Path.Combine(_paths.BackupDirectory(installKey, backupId), "backup-manifest.json"), backup);
        }
        catch { }
        return new CleanupResult
        {
            Success = errors.Count == 0,
            Message = errors.Count == 0 ? $"Restored {restored.Count} file(s) from backup {backupId}." : "Restore completed with errors.",
            RestoredFiles = restored,
            Errors = errors,
        };
    }

    // ------------------------------------------------------------------ Verification

    public async Task<VerificationResult> VerifyAsync(GameInstallation game)
    {
        await Task.Yield();
        var result = new VerificationResult();
        if (HasPendingJournal(game.InstallKey))
        {
            var recovery = GetRecoveryInfo(game);
            result.Issues.Add(new VerificationIssue
            {
                Code = "RECOVERY_REQUIRED",
                Message = $"An interrupted installation transaction was found (profile '{recovery.ProfileKey ?? "unknown"}', {recovery.EntryCount} entries). Run recovery (--recover) before treating the installation as valid.",
            });
        }
        var manifest = LoadManifest(game);
        if (manifest is null)
        {
            result.Issues.Add(new VerificationIssue { Code = "NOT_INSTALLED", Message = "No KCD Neural Edition installation manifest exists for this game." });
            return result;
        }
        var profile = _profiles.Find(manifest.ActiveProfileKey);
        if (profile is null)
        {
            result.Issues.Add(new VerificationIssue { Code = "UNKNOWN_PROFILE", Message = $"Active profile '{manifest.ActiveProfileKey}' is not in the catalog." });
            return result;
        }
        CheckOriginalGameFiles(game, result);
        foreach (var err in VerifyManifestFiles(manifest, game, profile, manifest.KcddlssOverrides, manifest.AmdnrOverrides))
        {
            result.Issues.Add(new VerificationIssue { Code = "FILE_VERIFY", Message = err, IsError = true });
        }
        if (result.Issues.Count == 0)
        {
            result.Passed.Add(new VerificationIssue
            {
                Code = "FILES_VERIFIED",
                Message = $"{manifest.Files.Count} installed file(s) match the manifest SHA-256 and the active profile '{profile.Key}' configuration is correct.",
                IsError = false,
            });
        }

        // Backend isolation checks
        if (manifest.Backend == GraphicsBackend.Nvidia)
        {
            if (manifest.Files.Any(f => f.RelativePath.StartsWith("AMDNR", StringComparison.OrdinalIgnoreCase)))
            {
                result.Issues.Add(new VerificationIssue { Code = "BACKEND_MIX", Message = "NVIDIA installation manifest references AMDNR files (backend isolation violated)." });
            }
            else
            {
                result.Passed.Add(new VerificationIssue { Code = "BACKEND_ISOLATION", Message = "NVIDIA backend contains no AMDNR components.", IsError = false });
            }
        }
        else if (manifest.Backend == GraphicsBackend.Amd)
        {
            if (manifest.Files.Any(f => f.RelativePath.Contains("nvngx", StringComparison.OrdinalIgnoreCase)))
            {
                result.Issues.Add(new VerificationIssue { Code = "BACKEND_MIX", Message = "AMD installation manifest references NVIDIA DLLs (backend isolation violated)." });
            }
            else
            {
                result.Passed.Add(new VerificationIssue { Code = "BACKEND_ISOLATION", Message = "AMD backend contains no NVIDIA DLSS files.", IsError = false });
            }
        }

        // Conflicts (blocking ones make verification fail)
        var conflicts = _conflictDetector.Detect(game, manifest.Backend, manifest);
        foreach (var c in conflicts.Where(c => c.IsBlocking))
        {
            result.Issues.Add(new VerificationIssue { Code = "CONFLICT", Message = c.Description, RelativePath = c.RelativePath });
        }
        return result;
    }

    private static void CheckOriginalGameFiles(GameInstallation game, VerificationResult result)
    {
        try
        {
            if (game.CoreLibraryPath is not null && File.Exists(game.CoreLibraryPath))
            {
                var hash = GameDetector.SafeHash(game.CoreLibraryPath);
                if (hash is not null && KnownGameBuilds.KnownCoreLibrarySha256.ContainsKey(hash))
                {
                    result.Passed.Add(new VerificationIssue { Code = "ORIGINAL_WHGAME", Message = "WHGame.dll matches the known original 1.9.8 binary.", IsError = false });
                }
                else if (game.GameVersion == "1.9.8")
                {
                    result.Issues.Add(new VerificationIssue { Code = "ORIGINAL_WHGAME", Message = "WHGame.dll differs from the known original 1.9.8 binary.", RelativePath = "WHGame.dll" });
                }
            }
            if (File.Exists(game.ExecutablePath))
            {
                var hash = GameDetector.SafeHash(game.ExecutablePath);
                if (hash is not null && KnownGameBuilds.KnownExecutableSha256.ContainsKey(hash))
                {
                    result.Passed.Add(new VerificationIssue { Code = "ORIGINAL_EXE", Message = "KingdomCome.exe matches the known original 1.9.8 binary.", IsError = false });
                }
                else if (game.GameVersion == "1.9.8")
                {
                    result.Issues.Add(new VerificationIssue { Code = "ORIGINAL_EXE", Message = "KingdomCome.exe differs from the known original 1.9.8 binary.", RelativePath = "KingdomCome.exe" });
                }
            }
        }
        catch { }
    }

    /// <summary>Returns a list of error strings. Empty means everything matches the manifest and profile configuration.</summary>
    public List<string> VerifyManifestFiles(InstallManifest manifest, GameInstallation game, ProfileDefinition profile,
        IReadOnlyDictionary<string, string>? kcdOverrides, IReadOnlyDictionary<string, string>? amdOverrides)
    {
        var errors = new List<string>();
        var installKey = manifest.InstallId;
        foreach (var f in manifest.Files)
        {
            var dest = Path.Combine(game.BinDirectory, f.RelativePath);
            if (!File.Exists(dest))
            {
                errors.Add($"Missing installed file: {f.RelativePath}");
                continue;
            }
            var hash = Hashing.Sha256Hex(dest);
            if (!string.Equals(hash, f.PostSha256, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"File modified since installation: {f.RelativePath}");
            }
            if (f.HasBackup && f.BackupId is not null && f.BackupRelativePath is not null)
            {
                var bp = _backups.GetBackupFilePath(installKey, f.BackupId, f.BackupRelativePath);
                if (!File.Exists(bp) || (f.PreSha256 is not null && !string.Equals(Hashing.Sha256Hex(bp), f.PreSha256, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add($"Backup verification failed for: {f.RelativePath}");
                }
            }
        }

        // Config semantic verification
        var kcdPath = Path.Combine(game.BinDirectory, "KCDDLSS.ini");
        if (!File.Exists(kcdPath))
        {
            errors.Add("KCDDLSS.ini is missing.");
        }
        else
        {
            var doc = IniDocument.Load(kcdPath);
            var expected = ConfigGenerator.EffectiveKcddlssSettings(profile, kcdOverrides);
            errors.AddRange(ConfigGenerator.CompareKcddlssSettings(expected, doc).Select(d => "KCDDLSS.ini: " + d));
            if (doc.Get("FrameGeneration") != "0")
            {
                errors.Add("KCDDLSS.ini: FrameGeneration must be 0.");
            }
            if (profile.Backend == GraphicsBackend.Nvidia && doc.ContainsKey("NgxDll"))
            {
                errors.Add("KCDDLSS.ini: NgxDll must not be present under an NVIDIA profile.");
            }
        }
        if (profile.Backend == GraphicsBackend.Amd)
        {
            var amdPath = Path.Combine(game.BinDirectory, "AMDNR", "OptiScaler.ini");
            if (!File.Exists(amdPath))
            {
                errors.Add("AMDNR\\OptiScaler.ini is missing.");
            }
            else
            {
                var doc = IniDocument.Load(amdPath);
                var expected = ConfigGenerator.EffectiveAmdnrSettings(profile, amdOverrides);
                errors.AddRange(ConfigGenerator.CompareAmdnrSettings(expected, doc).Select(d => "AMDNR\\OptiScaler.ini: " + d));
            }
        }
        return errors;
    }

    // ------------------------------------------------------------------ Diagnostics

    public RunAnalysis AnalyzeLogs(GameInstallation game, ProfileDefinition? profile)
    {
        var hw = _hardwareProvider();
        var display = hw.PrimaryDisplay ?? SystemInfoProvider.DetectPrimaryDisplay();
        var manifest = LoadManifest(game);
        var kcdPath = Path.Combine(game.BinDirectory, "KCDDLSS.log");
        var kcd = KcddlssLogParser.Parse(GameLogCollector.ReadKcddlssLog(game.BinDirectory));
        var kcdLogTimestamp = GameLogCollector.GetLastWriteTimeUtc(kcdPath);
        var amdLogs = GameLogCollector.ReadAmdnrLogs(game.BinDirectory);
        var amd = AmdnrLogParser.Parse(amdLogs);
        var effectiveProfile = ApplyManifestOverrides(profile, manifest);
        return RunAnalyzer.Analyze(effectiveProfile, kcd, amd, display.Width, display.Height, manifest?.UpdatedUtc, kcdLogTimestamp);
    }

    private static ProfileDefinition? ApplyManifestOverrides(ProfileDefinition? profile, InstallManifest? manifest)
    {
        if (profile is null || manifest is null || (manifest.KcddlssOverrides.Count == 0 && manifest.AmdnrOverrides.Count == 0))
        {
            return profile;
        }
        var kcd = new Dictionary<string, string>(profile.Kcddlss, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in manifest.KcddlssOverrides)
        {
            if (ConfigGenerator.ManagedKcddlssKeys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
            {
                kcd[kv.Key] = kv.Value;
            }
        }
        var amd = new Dictionary<string, string>(profile.Amdnr, StringComparer.OrdinalIgnoreCase);
        foreach (var kv in manifest.AmdnrOverrides) amd[kv.Key] = kv.Value;
        var requiresNr = profile.Backend == GraphicsBackend.Amd && amd.TryGetValue("DlssNr.Enabled", out var enabled) && string.Equals(enabled, "true", StringComparison.OrdinalIgnoreCase);
        return profile with { Kcddlss = kcd, Amdnr = amd, RequiresNeuralModel = requiresNr };
    }

    public async Task<DiagnosticReport> DiagnoseAsync(GameInstallation game)
    {
        var manifest = LoadManifest(game);
        var profile = manifest is not null ? _profiles.Find(manifest.ActiveProfileKey) : null;
        var hw = _hardwareProvider();
        var run = AnalyzeLogs(game, profile);
        var checks = new List<DiagnosticCheck>();

        var verification = await VerifyAsync(game).ConfigureAwait(false);
        checks.Add(new DiagnosticCheck
        {
            Id = "installation",
            Title = "Installation verification",
            Passed = verification.Issues.Count == 0,
            Detail = verification.Issues.Count == 0 ? $"OK ({manifest!.Files.Count} files verified)" : string.Join("; ", verification.Issues.Take(3).Select(i => i.Message)),
        });

        if (manifest is not null)
        {
            var resolution = ComponentResolver.Resolve(_components, manifest.Backend, profile, hw.SelectedGpu);
            var missingComponents = new List<string>();
            foreach (var comp in resolution.Required)
            {
                if (comp.AcquisitionMethod != AcquisitionMethod.OfficialDownload) continue;
                if (!comp.RequiredFiles.All(r => File.Exists(Path.Combine(game.BinDirectory, r.Replace('/', '\\')))))
                {
                    missingComponents.Add(comp.Id);
                }
            }
            checks.Add(new DiagnosticCheck
            {
                Id = "dependencies",
                Title = "Dependency check",
                Passed = missingComponents.Count == 0,
                Detail = missingComponents.Count == 0 ? $"OK ({resolution.Required.Count} component(s) resolved)" : "Missing required files for: " + string.Join(", ", missingComponents),
            });

            checks.Add(new DiagnosticCheck
            {
                Id = "configuration",
                Title = "Configuration check",
                Passed = verification.Issues.All(i => !i.Code.StartsWith("FILE_VERIFY", StringComparison.Ordinal)),
                Detail = verification.Issues.Count == 0 ? $"OK (profile {profile?.Key})" : (profile is null ? "Active profile unknown" : $"Profile {profile.Key} configured; see installation issues"),
            });
        }
        else
        {
            checks.Add(new DiagnosticCheck { Id = "dependencies", Title = "Dependency check", Passed = false, Detail = "Integration is not installed.", IsWarning = true });
        }

        var conflicts = _conflictDetector.Detect(game, manifest?.Backend ?? GraphicsBackend.None, manifest);
        checks.Add(new DiagnosticCheck
        {
            Id = "conflicts",
            Title = "Conflict scan",
            Passed = conflicts.All(c => !c.IsBlocking),
            Detail = conflicts.Count == 0 ? "No conflicting files detected" : string.Join("; ", conflicts.Take(3).Select(c => c.Description)),
        });

        checks.Add(new DiagnosticCheck
        {
            Id = "runtime",
            Title = "Last run analysis",
            Passed = run.State == RunState.RuntimeVerified,
            IsWarning = run.State == RunState.NotTested,
            Detail = run.Summary,
        });
        if (run.FallbackDetected)
        {
            checks.Add(new DiagnosticCheck { Id = "fallback", Title = "Upscaler fallback", Passed = false, Detail = string.Join("; ", run.FallbackReasons.Take(3)) });
        }

        return new DiagnosticReport
        {
            AppVersion = AppInfo.Version,
            ProfileKey = manifest?.ActiveProfileKey,
            Backend = manifest?.Backend.ToString(),
            Checks = checks,
            Run = run,
            LogFilesPresent = GameLogCollector.ListPresentLogs(game.BinDirectory).ToList(),
        };
    }

    public string ExportDiagnostics(GameInstallation game, DiagnosticReport report, string? outputZipPath = null, HardwareSnapshot? hardware = null)
    {
        var manifest = LoadManifest(game);
        var hw = hardware ?? _hardwareProvider();
        var textFiles = new Dictionary<string, string?>();
        foreach (var name in new[] { "KCDDLSS.log", "KCDDLSS.ini" })
        {
            textFiles["logs/" + name] = GameLogCollector.ReadShared(Path.Combine(game.BinDirectory, name));
        }
        foreach (var name in new[] { "OptiScaler.log", "lmxxf_backend.log", "dlssnr_mochi010.log", "amd_bridge.log", "OptiScaler.ini" })
        {
            var content = GameLogCollector.ReadShared(Path.Combine(game.BinDirectory, "AMDNR", name));
            if (content is not null)
            {
                textFiles["logs/AMDNR__" + name] = content;
            }
        }
        foreach (var kv in textFiles) { }
        textFiles["manifest/install-manifest.json"] = manifest is null ? null : JsonUtil.Serialize(manifest);
        textFiles["system-info.json"] = JsonUtil.Serialize(new
        {
            OsVersion = hw.OsVersion,
            OsBuild = hw.OsBuild,
            Cpu = hw.CpuName,
            CpuLogicalCores = hw.CpuLogicalCores,
            MemoryGb = Math.Round(hw.TotalPhysicalMemoryBytes / 1073741824.0, 1),
            Gpus = hw.Gpus.Select(g => new { g.Name, VendorId = $"0x{g.VendorId:x4}", DeviceId = $"0x{g.DeviceId:x4}", VramMb = g.DedicatedVideoMemoryMb, g.DriverVersion, g.DriverVersionFriendly, g.FeatureLevels, g.IsIntegrated, g.IsSoftware }),
            SelectedGpu = hw.SelectedGpu?.Name,
            Displays = hw.Displays,
            Game = new { Version = game.GameVersion, Platform = game.Platform.ToString(), game.BinDirectory },
            Note = "Personal paths, host and user names are replaced with placeholders before export.",
        });
        textFiles["diagnostic-report.json"] = DiagnosticArchiveBuilder.SerializeSummary(report);

        var zipPath = outputZipPath ?? Path.Combine(_paths.DiagnosticsDirectory, $"diagnostics-{DateTimeOffset.Now:yyyyMMdd-HHmmss}.zip");
        var context = new SanitizationContext
        {
            GameRoot = game.RootPath,
            UserProfilePath = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
            ComputerName = Environment.MachineName,
            UserName = Environment.UserName,
            AppDataPath = _paths.DataRoot,
        };
        DiagnosticArchiveBuilder.Build(new DiagnosticArchiveInput
        {
            OutputZipPath = zipPath,
            SummaryJson = JsonUtil.Serialize(new
            {
                GeneratedUtc = report.GeneratedUtc,
                App = $"{AppInfo.ProductName} {report.AppVersion}",
                report.ProfileKey,
                report.Backend,
                Checks = report.Checks.Select(c => new { c.Id, c.Title, c.Passed, c.IsWarning, c.Detail }),
                Run = new { State = report.Run.State.ToString(), report.Run.Verification, report.Run.Summary, report.Run.ActiveBackend, report.Run.FallbackDetected, report.Run.CriteriaMet, report.Run.CriteriaFailed, report.Run.FallbackReasons, report.Run.StaleLogDetected, report.Run.LogLastWriteUtc, report.Run.InstallUpdatedUtc },
                Logs = report.LogFilesPresent,
            }),
            Sanitization = context,
            TextFiles = textFiles,
        });
        _logger.Info("diagnostics", $"Diagnostic archive exported to {zipPath}");
        return zipPath;
    }
}
