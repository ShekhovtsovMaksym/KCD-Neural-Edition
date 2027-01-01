using System.Security.Cryptography;
using System.Text;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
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
using KcdNeuralEdition.Infrastructure.State;

namespace KcdNeuralEdition.Infrastructure.Install;

/// <summary>
/// Transactional installation engine shared by the GUI and the CLI.
/// Sequence: validate game/compatibility/process/access/space/dependencies → acquire → stage → conflicts → backup → plan → apply (journaled) → verify → manifest.
/// Any failure rolls the game directory back to the previous state.
/// </summary>
public sealed partial class InstallationService
{
    private readonly AppPaths _paths;
    private readonly ComponentCatalog _components;
    private ProfileCatalog _profiles;
    private readonly ComponentStore _store;
    private readonly IAppLogger _logger;
    private readonly ConflictDetector _conflictDetector;
    private readonly BackupService _backups;
    private readonly Func<HardwareSnapshot> _hardwareProvider;
    private readonly GameDetector _detector;
    private readonly GameProcessGuard _guard;

    public InstallationService(AppPaths paths, ComponentCatalog components, ProfileCatalog profiles, ComponentStore store, IAppLogger logger,
        Func<HardwareSnapshot>? hardwareProvider = null, GameDetector? detector = null, GameProcessGuard? guard = null,
        ConflictDetector? conflictDetector = null, BackupService? backups = null)
    {
        _paths = paths;
        _components = components;
        _profiles = profiles;
        _store = store;
        _logger = logger;
        _conflictDetector = conflictDetector ?? new ConflictDetector();
        _backups = backups ?? new BackupService(paths, logger);
        _guard = guard ?? new GameProcessGuard();
        _hardwareProvider = hardwareProvider ?? (() => SystemInfoProvider.Detect(null));
        _detector = detector ?? new GameDetector();
    }

    public AppPaths Paths => _paths;
    public BackupService Backups => _backups;
    public ConflictDetector Conflicts => _conflictDetector;

    /// <summary>Replaces the in-memory profile catalog after user profiles were created, imported or deleted.</summary>
    public void UpdateProfiles(ProfileCatalog profiles) => _profiles = profiles;

    /// <summary>Test seam: lets automated tests map a fixture game directory to a validated installation.</summary>
    public Func<string, GameInstallation?>? GameResolverOverride { get; set; }

    public InstallManifest? LoadManifest(string installKey)
    {
        var file = _paths.InstallManifestFile(installKey);
        if (!File.Exists(file))
        {
            return null;
        }
        try
        {
            return JsonUtil.Deserialize<InstallManifest>(File.ReadAllText(file));
        }
        catch (Exception ex)
        {
            _logger.Error("install", $"Could not read installation manifest {file}: {ex.Message}");
            return null;
        }
    }

    public InstallManifest? LoadManifest(GameInstallation game) => LoadManifest(game.InstallKey);

    private void SaveManifest(string installKey, InstallManifest manifest)
    {
        Directory.CreateDirectory(_paths.InstallDirectory(installKey));
        JsonUtil.SaveFile(_paths.InstallManifestFile(installKey), manifest);
    }

    private void DeleteManifest(string installKey)
    {
        var file = _paths.InstallManifestFile(installKey);
        if (File.Exists(file))
        {
            File.Delete(file);
        }
    }

    // ------------------------------------------------------------------ Install

    public async Task<InstallResult> InstallAsync(InstallOptions options, IProgress<ProgressReport>? progress = null, CancellationToken ct = default)
    {
        progress ??= new Progress<ProgressReport>();
        try
        {
            return await InstallCoreAsync(options, progress, ct).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            _logger.Warn("install", "Operation cancelled by user.");
            return new InstallResult { Success = false, Cancelled = true, ExitCode = ExitCodes.Cancelled, Message = "Operation cancelled." };
        }
        catch (ComponentException cex)
        {
            _logger.Error("install", "Component error: " + cex.Message);
            return new InstallResult { Success = false, ExitCode = cex.ExitCode, Message = cex.Message, Errors = [cex.Message] };
        }
        catch (Exception ex)
        {
            _logger.Error("install", "Unexpected failure: " + ex);
            return new InstallResult { Success = false, ExitCode = ExitCodes.InstallFailed, Message = ex.Message, Errors = [ex.Message] };
        }
    }

    private sealed record DesiredFile(string RelativePath, string ComponentId, string StagedPath, string Sha256, long SizeBytes, bool IsConfig);

    private async Task<InstallResult> InstallCoreAsync(InstallOptions options, IProgress<ProgressReport> progress, CancellationToken ct)
    {
        void Report(string stage, string message, double? percent = null)
        {
            progress.Report(new ProgressReport { Stage = stage, Message = message, Percent = percent });
            _logger.Info(stage, message);
        }

        // 1. Game validation
        var game = ResolveGame(options.GameRoot);
        if (game is null)
        {
            return Fail(ExitCodes.GameNotFound, "No complete Kingdom Come: Deliverance installation was found at the specified path.");
        }
        if (game.Status is CompatibilityStatus.Unsupported or CompatibilityStatus.Unknown)
        {
            return Fail(ExitCodes.Unsupported, $"Game installation is not supported: {game.StatusReason}");
        }

        // 2. Profile and compatibility
        var profile = _profiles.Find(options.ProfileKey);
        if (profile is null)
        {
            return Fail(ExitCodes.InvalidArguments, $"Unknown profile '{options.ProfileKey}'.");
        }
        var backend = profile.Backend;
        if (options.Backend != GraphicsBackend.None && options.Backend != backend)
        {
            return Fail(ExitCodes.InvalidArguments, $"Profile '{profile.Key}' belongs to backend {backend}, not {options.Backend}.");
        }

        var hardware = options.HardwareOverride ?? _hardwareProvider();
        var compatibility = CompatibilityAnalyzer.Analyze(game, hardware, profile);
        if (!compatibility.CanInstall)
        {
            var reason = compatibility.Reasons.FirstOrDefault() ?? $"Profile '{profile.Key}' is not compatible with this GPU.";
            return new InstallResult
            {
                Success = false,
                DryRun = options.DryRun,
                ExitCode = ExitCodes.Unsupported,
                Message = reason,
                Errors = [.. compatibility.Reasons],
            };
        }

        // Custom per-profile overrides
        IReadOnlyDictionary<string, string>? kcdOverrides = null;
        IReadOnlyDictionary<string, string>? amdOverrides = null;
        if (options.CustomSettings is { Count: > 0 } && !profile.IsCustom)
        {
            return Fail(ExitCodes.InvalidArguments, $"Settings overrides are only accepted for custom profiles; '{profile.Key}' is not a custom profile.");
        }
        if (options.CustomSettings is { Count: > 0 })
        {
            var kcd = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var amd = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var kv in options.CustomSettings)
            {
                if (kv.Key.Contains('.')) amd[kv.Key] = kv.Value; else kcd[kv.Key] = kv.Value;
            }
            try
            {
                if (kcd.Count > 0)
                {
                    ConfigGenerator.EffectiveKcddlssSettings(profile, kcd);
                    kcdOverrides = kcd;
                }
                if (amd.Count > 0)
                {
                    ConfigGenerator.EffectiveAmdnrSettings(profile, amd);
                    amdOverrides = amd;
                }
            }
            catch (InvalidOperationException ex)
            {
                return Fail(ExitCodes.InvalidArguments, ex.Message);
            }
        }

        // Components
        var resolution = ComponentResolver.Resolve(_components, backend, profile, hardware.SelectedGpu);
        if (!resolution.SupportsProfile)
        {
            return Fail(ExitCodes.Unsupported, resolution.Reason ?? "The selected profile is not installable.");
        }

        var installKey = game.InstallKey;

        // 3. Crash recovery: finish or roll back an interrupted transaction before touching anything.
        if (File.Exists(_paths.JournalFile(installKey)))
        {
            Report("recover", "Interrupted transaction detected: rolling back from journal...");
            RecoverJournal(installKey);
        }

        // 4. Running processes
        if (_guard.IsGameRunning())
        {
            return Fail(ExitCodes.Conflict, "Kingdom Come: Deliverance is running. Close the game and try again.");
        }

        var previousManifest = LoadManifest(installKey);

        // 5. Backend switch: cleanly remove the other backend first (never mix AMD and NVIDIA configurations).
        var switchingBackend = previousManifest is not null && previousManifest.Backend != backend;
        if (switchingBackend && !options.DryRun)
        {
            Report("switch", $"Removing previous {previousManifest!.Backend} backend before installing {backend}...");
            var removal = await UninstallCoreAsync(game, hardware, progress, ct).ConfigureAwait(false);
            if (!removal.Success)
            {
                return Fail(ExitCodes.InstallFailed, "Could not remove the previous backend: " + string.Join("; ", removal.Errors));
            }
            previousManifest = null;
        }

        // 6. Conflict detection
        var conflicts = _conflictDetector.Detect(game, backend, previousManifest);
        var blocking = conflicts.Where(c => c.IsBlocking).ToList();
        var adoptable = conflicts.Where(c => c.CanAdopt && c.Kind == ConflictKind.KnownCompatibleComponent).ToList();
        if (blocking.Count > 0)
        {
            return new InstallResult
            {
                Success = false,
                DryRun = options.DryRun,
                ExitCode = ExitCodes.Conflict,
                Message = "Conflicting files were found and were not modified: " + string.Join("; ", blocking.Select(b => b.RelativePath)),
                Errors = blocking.Select(b => b.Description).ToList(),
                Plan = new InstallPlan
                {
                    GameRoot = game.RootPath, InstallId = installKey, Backend = backend, ProfileKey = profile.Key,
                    Operations = [], Components = [], Conflicts = conflicts, CanProceed = false, IsDryRun = options.DryRun,
                    BlockingReasons = blocking.Select(b => b.Description).ToList(),
                },
            };
        }
        if (adoptable.Count > 0 && !options.AdoptExisting && !options.DryRun)
        {
            return new InstallResult
            {
                Success = false,
                DryRun = false,
                ExitCode = ExitCodes.Conflict,
                Message = "Existing compatible components were found (adoption required): " + string.Join(", ", adoptable.Select(a => a.RelativePath)) + ". Re-run with adoption enabled (CLI: --adopt-existing).",
                Errors = adoptable.Select(a => a.Description).ToList(),
                Plan = new InstallPlan
                {
                    GameRoot = game.RootPath, InstallId = installKey, Backend = backend, ProfileKey = profile.Key,
                    Operations = [], Components = [], Conflicts = conflicts, CanProceed = false, RequiresAdoption = true, IsDryRun = false,
                    BlockingReasons = ["adopt-existing required"],
                },
            };
        }

        // 7. Dry-run: no downloads, no staging, no writes.
        if (options.DryRun)
        {
            var dryComponents = resolution.Required.Select(c => new ComponentPlan
            {
                Definition = c,
                Acquisition = c.AcquisitionMethod,
                IsCached = c.AcquisitionMethod == AcquisitionMethod.OfficialDownload && _store.FindVerifiedArchive(c, options.DownloadsDirectory) is not null,
                NeedsDownload = c.AcquisitionMethod == AcquisitionMethod.OfficialDownload && _store.FindVerifiedArchive(c, options.DownloadsDirectory) is null,
                Status = c.AcquisitionMethod == AcquisitionMethod.UserProvidedFile ? "User-provided file required" : "Official download",
            }).ToList();
            var dryWarnings = new List<string>();
            if (switchingBackend) dryWarnings.Add($"Existing {previousManifest!.Backend} backend will be removed first (backend isolation).");
            if (adoptable.Count > 0) dryWarnings.Add("Existing known components will be adopted with a verified backup: " + string.Join(", ", adoptable.Select(a => a.RelativePath)));
            if (previousManifest?.ActiveProfileKey == profile.Key) dryWarnings.Add("The same profile is already configured; applying it again is idempotent.");
            var plan = new InstallPlan
            {
                GameRoot = game.RootPath,
                InstallId = installKey,
                Backend = backend,
                ProfileKey = profile.Key,
                Operations = [],
                Components = dryComponents,
                Conflicts = conflicts,
                CanProceed = true,
                RequiresAdoption = adoptable.Count > 0,
                IsDryRun = true,
                Warnings = dryWarnings,
                Summary = $"Dry run: {backend} backend, profile '{profile.DisplayName()}', {resolution.Required.Count} component(s). No changes were made.",
            };
            return new InstallResult { Success = true, DryRun = true, ExitCode = ExitCodes.Success, Message = plan.Summary, Plan = plan };
        }

        // 8. Access rights
        if (!GameProcessGuard.CanWriteToDirectory(game.BinDirectory, out var accessError))
        {
            return Fail(ExitCodes.InstallFailed, accessError);
        }
        if (!GameProcessGuard.CanWriteToDirectory(_paths.StagingDirectory, out var dataAccessError))
        {
            return Fail(ExitCodes.InstallFailed, dataAccessError);
        }

        // 9. Components: acquire (download / cache / user-provided weights)
        var archives = new Dictionary<string, VerifiedArchive>(StringComparer.OrdinalIgnoreCase);
        var staged = new List<StagedFile>();
        var userWeightFiles = new List<StagedFile>();
        var runId = DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss-fff");
        var stagingRoot = Path.Combine(_paths.StagingDirectory, installKey, runId);
        Directory.CreateDirectory(stagingRoot);

        try
        {
            var componentIndex = 0;
            foreach (var comp in resolution.Required)
            {
                ct.ThrowIfCancellationRequested();
                componentIndex++;
                if (comp.AcquisitionMethod == AcquisitionMethod.OfficialDownload)
                {
                    Report("download", $"Acquiring {comp.Name} {comp.Version} ({componentIndex}/{resolution.Required.Count})...");
                    var archive = await _store.AcquireAsync(comp, options.Offline, options.DownloadsDirectory, progress, ct).ConfigureAwait(false);
                    archives[comp.Id] = archive;
                    Report("stage", $"Extracting {comp.Name} with explicit manifest rules...");
                    var files = ArchiveExtractor.ExtractSelected(archive.ArchivePath, comp, stagingRoot, ct);
                    staged.AddRange(files);
                    _logger.Info("stage", $"Staged {files.Count} file(s) for {comp.Id}");
                }
                else if (comp.AcquisitionMethod == AcquisitionMethod.UserProvidedFile)
                {
                    Report("weights", $"Checking user-provided files for {comp.Name}...");
                    var artifact = _components.GetUserArtifact(comp.Id);
                    if (artifact is null)
                    {
                        return Fail(ExitCodes.ComponentError, $"Component '{comp.Id}' has no user-provided artifact definition.");
                    }
                    var files = StageUserProvidedWeights(artifact, comp.Id, game, options.UserWeightsDirectory, stagingRoot, ct);
                    if (!files.Success)
                    {
                        return Fail(ExitCodes.ComponentError, files.Error ?? "Required user-provided model weights are missing or invalid.");
                    }
                    userWeightFiles.AddRange(files.Files);
                }
                else
                {
                    return Fail(ExitCodes.Unsupported, $"Component '{comp.Id}' requires manual acquisition and cannot be installed automatically.");
                }
            }

            // 10. Configuration files (generated into staging)
            var configFiles = new List<StagedFile>();
            configFiles.AddRange(BuildConfigFiles(profile, game, stagingRoot, kcdOverrides, amdOverrides));

            staged.AddRange(userWeightFiles);
            // Configuration files replace any same-named file extracted from an archive (e.g. AMDNR\OptiScaler.ini).
            foreach (var cf in configFiles)
            {
                staged.RemoveAll(s => string.Equals(s.RelativePath, cf.RelativePath, StringComparison.OrdinalIgnoreCase));
            }
            staged.AddRange(configFiles);
            // Layered components may legitimately ship the same file path (AMDNR base archive + Mochi overlay).
            // Extraction order is dependency order, so the later component wins; keep exactly one staged entry per path.
            var stagedByPath = new Dictionary<string, StagedFile>(StringComparer.OrdinalIgnoreCase);
            foreach (var s in staged)
            {
                stagedByPath[s.RelativePath] = s;
            }
            staged = stagedByPath.Values.ToList();

            // 11. Disk space check
            long stagedBytes = staged.Sum(s => s.SizeBytes);
            long backupBytes = 0;
            foreach (var s in staged)
            {
                var dest = Path.Combine(game.BinDirectory, s.RelativePath);
                if (File.Exists(dest))
                {
                    backupBytes += new FileInfo(dest).Length;
                }
            }
            const long slack = 64L * 1024 * 1024;
            var freeGame = GameProcessGuard.GetAvailableFreeSpace(game.BinDirectory);
            var freeData = GameProcessGuard.GetAvailableFreeSpace(_paths.DataRoot);
            if (freeGame > 0 && freeGame < backupBytes + slack)
            {
                return Fail(ExitCodes.InstallFailed, $"Not enough free space on the game drive ({freeGame / 1048576} MB available, about {(backupBytes + slack) / 1048576} MB required).");
            }
            if (freeData > 0 && freeData < stagedBytes + slack * 4)
            {
                return Fail(ExitCodes.InstallFailed, $"Not enough free space for staging and backups ({freeData / 1048576} MB available, about {(stagedBytes + slack * 4) / 1048576} MB required).");
            }

            // 12. Build operations and ownership/backup decisions
            var previousRecords = previousManifest?.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase)
                                  ?? new Dictionary<string, InstalledFileRecord>(StringComparer.OrdinalIgnoreCase);
            var operations = new List<PlannedOperation>();
            var newBackupNeeded = new List<(string Rel, string Full)>();
            var now = DateTimeOffset.UtcNow;

            // Deterministic order: component files first, config last.
            var orderedDesired = staged.OrderBy(s => s.ComponentId.StartsWith("config:", StringComparison.OrdinalIgnoreCase) ? 1 : 0).ThenBy(s => s.RelativePath, StringComparer.OrdinalIgnoreCase).ToList();

            foreach (var s in orderedDesired)
            {
                var dest = Path.Combine(game.BinDirectory, s.RelativePath);
                var exists = File.Exists(dest);
                var curHash = exists ? Hashing.Sha256Hex(dest) : null;
                previousRecords.TryGetValue(s.RelativePath, out var prev);
                var isConfig = s.ComponentId.StartsWith("config:", StringComparison.OrdinalIgnoreCase);

                FilePreState preState;
                string? preSha = null;
                bool hasBackup = false;
                string? backupId = null;
                string? backupRel = null;
                bool requiresNewBackup = false;

                if (prev is not null)
                {
                    preState = prev.PreState;
                    preSha = prev.PreSha256;
                    hasBackup = prev.HasBackup;
                    backupId = prev.BackupId;
                    backupRel = prev.BackupRelativePath;
                    if (hasBackup)
                    {
                        var bp = backupId is not null && backupRel is not null ? _backups.GetBackupFilePath(installKey, backupId, backupRel) : null;
                        if (bp is null || !File.Exists(bp))
                        {
                            return Fail(ExitCodes.InstallFailed, $"Backup for '{s.RelativePath}' is missing ({bp}). Cannot safely overwrite this file.");
                        }
                        if (preSha is not null && !string.Equals(Hashing.Sha256Hex(bp), preSha, StringComparison.OrdinalIgnoreCase))
                        {
                            return Fail(ExitCodes.InstallFailed, $"Backup for '{s.RelativePath}' failed integrity verification.");
                        }
                    }
                    else if (exists)
                    {
                        // The file was added by an earlier KCD Neural Edition installation and is now being reconfigured.
                        // Capture its current content so a failed/cancelled apply can roll back to the previous configuration.
                        requiresNewBackup = true;
                        preSha = curHash;
                    }
                }
                else if (exists)
                {
                    preState = FilePreState.Existed;
                    preSha = curHash;
                    requiresNewBackup = true;
                }
                else
                {
                    preState = FilePreState.DidNotExist;
                }

                if (exists && curHash == s.Sha256 && prev is not null)
                {
                    continue; // already identical and owned by this installation
                }

                if (requiresNewBackup && exists)
                {
                    newBackupNeeded.Add((s.RelativePath, dest));
                }

                operations.Add(new PlannedOperation
                {
                    Kind = exists ? InstallOperationKind.Overwrite : InstallOperationKind.Add,
                    RelativePath = s.RelativePath,
                    ComponentId = s.ComponentId,
                    SourcePath = s.StagedPath,
                    ExpectedSha256 = s.Sha256,
                    SizeBytes = s.SizeBytes,
                    PreState = preState,
                    PreSha256 = preSha,
                    RequiresBackup = exists && (preState != FilePreState.DidNotExist || requiresNewBackup),
                    IsConfig = isConfig,
                    Description = isConfig ? "Configuration file" : "Component file",
                });
            }

            // 13. Create and verify backup
            BackupManifest? newBackup = null;
            if (newBackupNeeded.Count > 0)
            {
                Report("backup", $"Creating verified backup of {newBackupNeeded.Count} existing file(s)...");
                newBackup = _backups.CreateBackup(installKey, game.RootPath, hardware.SelectedGpu, Environment.MachineName,
                    switchingBackend ? "backend-switch" : previousManifest is null ? "first-install" : "reconfigure", newBackupNeeded);
                if (!_backups.VerifyBackup(newBackup, out var backupErrors))
                {
                    return Fail(ExitCodes.InstallFailed, "Backup verification failed: " + string.Join("; ", backupErrors));
                }
                var backupMap = newBackup.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase);
                operations = operations.Select(op =>
                {
                    if (op.RequiresBackup && op.PreState != FilePreState.DidNotExist && backupMap.TryGetValue(op.RelativePath, out var bf))
                    {
                        return op with { BackupId = newBackup.BackupId, BackupRelativePath = bf.BackupRelativePath };
                    }
                    return op;
                }).ToList();
            }

            var effectiveBackupId = newBackup?.BackupId ?? previousManifest?.BackupId;

            // Build the future manifest
            var futureFiles = BuildFutureFileRecords(operations, orderedDesired, previousRecords, previousManifest, newBackup, installKey, now, game, out var filesWithoutOperation);
            // Files already owned and identical are not in operations; keep them.
            var allRecords = new List<InstalledFileRecord>();
            var opMap = operations.ToDictionary(o => o.RelativePath, StringComparer.OrdinalIgnoreCase);
            foreach (var s in orderedDesired)
            {
                if (opMap.ContainsKey(s.RelativePath))
                {
                    continue;
                }
                if (previousRecords.TryGetValue(s.RelativePath, out var prev))
                {
                    allRecords.Add(prev with { PostSha256 = s.Sha256, SizeBytes = s.SizeBytes, ModifiedUtc = now });
                }
            }
            allRecords.AddRange(futureFiles);

            var newDirectories = DetectDirectoriesToCreate(game.BinDirectory, operations.Select(o => o.RelativePath));
            var manifest = new InstallManifest
            {
                InstallId = installKey,
                GameRoot = game.RootPath,
                GameFingerprint = game.CoreLibraryPath is not null ? GameDetector.SafeHash(game.CoreLibraryPath) ?? string.Empty : string.Empty,
                GameVersion = game.GameVersion,
                MachineName = Environment.MachineName,
                GpuVendor = hardware.SelectedGpu?.Vendor ?? GpuVendor.Unknown,
                GpuName = hardware.SelectedGpu?.Name ?? string.Empty,
                GpuDeviceId = hardware.SelectedGpu?.DeviceId ?? 0,
                Backend = backend,
                ActiveProfileKey = profile.Key,
                KcddlssOverrides = kcdOverrides is null ? [] : new Dictionary<string, string>(kcdOverrides, StringComparer.OrdinalIgnoreCase),
                AmdnrOverrides = amdOverrides is null ? [] : new Dictionary<string, string>(amdOverrides, StringComparer.OrdinalIgnoreCase),
                AppVersion = AppInfo.Version,
                InstalledUtc = previousManifest?.InstalledUtc ?? now,
                UpdatedUtc = now,
                BackupId = effectiveBackupId,
                Files = allRecords.OrderBy(f => f.RelativePath, StringComparer.OrdinalIgnoreCase).ToList(),
                Components = resolution.Required.Select(c => new InstalledComponentRecord
                {
                    Id = c.Id,
                    Version = c.Version,
                    ArchiveSha256 = archives.TryGetValue(c.Id, out var a) ? Hashing.NormalizeSha256(c.Sha256) : "user-provided",
                }).ToList(),
                CreatedDirectories = (previousManifest?.CreatedDirectories ?? []).Union(newDirectories, StringComparer.OrdinalIgnoreCase).OrderBy(d => d.Length).ToList(),
                Notes = [],
            };

            // 14. Journal + apply
            var journal = new InstallJournal
            {
                InstallId = installKey,
                GameRoot = game.RootPath,
                BackupId = effectiveBackupId ?? string.Empty,
                ProfileKey = profile.Key,
                Backend = backend,
                StartedUtc = now,
                PreviousManifest = previousManifest,
                Entries = operations.Select(op => new JournalEntry
                {
                    RelativePath = op.RelativePath,
                    Operation = op.Kind.ToString(),
                    StagedPath = op.SourcePath,
                    ExpectedSha256 = op.ExpectedSha256,
                    PreviousSha256 = op.PreSha256,
                    HadPreviousFile = op.RequiresBackup,
                    BackupVerified = op.RequiresBackup,
                    BackupId = op.BackupId,
                    BackupRelativePath = op.BackupRelativePath,
                }).ToList(),
            };
            SaveJournal(installKey, journal);

            try
            {
                Report("apply", $"Applying {operations.Count} change(s) to {game.BinDirectory}...");
                var appliedPaths = new List<string>();
                var dirsCreatedSoFar = new List<string>();
                for (var i = 0; i < journal.Entries.Count; i++)
                {
                    ct.ThrowIfCancellationRequested();
                    var entry = journal.Entries[i];
                    var dest = PathSafety.CombineUnderRoot(game.BinDirectory, entry.RelativePath);
                    var reparsePoint = PathSafety.FindReparsePointUnderRoot(game.BinDirectory, dest);
                    if (reparsePoint is not null)
                    {
                        throw new IOException($"Refusing to write through a symbolic link or junction: {reparsePoint}");
                    }
                    var destDir = Path.GetDirectoryName(dest)!;
                    if (!Directory.Exists(destDir))
                    {
                        // record every new directory level relative to Bin\Win64
                        var missing = new List<string>();
                        var d = destDir;
                        while (!string.IsNullOrEmpty(d) && !Directory.Exists(d) && PathSafety.IsWithinRoot(game.BinDirectory, d) && !string.Equals(Path.GetFullPath(d).TrimEnd('\\'), Path.GetFullPath(game.BinDirectory).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
                        {
                            missing.Add(Path.GetRelativePath(game.BinDirectory, d));
                            d = Path.GetDirectoryName(d)!;
                        }
                        Directory.CreateDirectory(destDir);
                        dirsCreatedSoFar.AddRange(missing);
                    }
                    var tmp = dest + ".kcdne.tmp";
                    try
                    {
                        File.Copy(entry.StagedPath!, tmp, overwrite: true);
                        File.Move(tmp, dest, overwrite: true);
                    }
                    catch
                    {
                        try { if (File.Exists(tmp)) File.Delete(tmp); } catch { }
                        throw;
                    }
                    var hash = Hashing.Sha256Hex(dest);
                    if (!string.Equals(hash, entry.ExpectedSha256, StringComparison.OrdinalIgnoreCase))
                    {
                        throw new IOException($"Hash verification after copy failed for '{entry.RelativePath}'.");
                    }
                    entry.Applied = true;
                    entry.Verified = true;
                    appliedPaths.Add(entry.RelativePath);
                    journal.Entries[i] = entry;
                    SaveJournal(installKey, journal);
                    progress.Report(new ProgressReport
                    {
                        Stage = "apply",
                        Message = $"Applied {entry.RelativePath}",
                        Percent = (i + 1) * 100.0 / Math.Max(1, journal.Entries.Count),
                    });
                }

                if (dirsCreatedSoFar.Count > 0)
                {
                    manifest = manifest with
                    {
                        CreatedDirectories = manifest.CreatedDirectories.Union(dirsCreatedSoFar, StringComparer.OrdinalIgnoreCase).OrderBy(d => d.Length).ToList(),
                    };
                }

                // 15. Verify the complete result before committing the manifest
                Report("verify", "Verifying installed files and configuration...");
                var verifyErrors = VerifyManifestFiles(manifest, game, profile, kcdOverrides, amdOverrides);
                if (verifyErrors.Count > 0)
                {
                    throw new IOException("Post-install verification failed: " + string.Join("; ", verifyErrors.Take(4)));
                }

                // 16. Commit manifest, close journal, cleanup staging
                SaveManifest(installKey, manifest);
                journal.Completed = true;
                SaveJournal(installKey, journal);
                TryDeleteJournal(installKey);
                TryDeleteDirectory(stagingRoot);

                // Keep the verified downloaded archives in cache for repair/offline use; nothing else is retained in staging.
                Report("done", $"Profile '{profile.Key}' installed and verified ({backend} backend).");
                return new InstallResult
                {
                    Success = true,
                    ExitCode = ExitCodes.Success,
                    Message = $"Installed profile '{profile.DisplayName()}' ({profile.Code}). {appliedPaths.Count} file(s) written, verified and recorded.",
                    Manifest = manifest,
                    BackupId = effectiveBackupId,
                    AppliedFiles = appliedPaths,
                    Plan = new InstallPlan
                    {
                        GameRoot = game.RootPath, InstallId = installKey, Backend = backend, ProfileKey = profile.Key,
                        Operations = operations, Components = [], Conflicts = conflicts, CanProceed = true, IsDryRun = false,
                        Warnings = adoptable.Count > 0 ? ["Adopted existing compatible components with a verified backup."] : [],
                    },
                };
            }
            catch (Exception ex)
            {
                _logger.Error("apply", $"Installation failed during apply: {ex.Message}. Rolling back...");
                var rolledBack = TryRollbackJournal(installKey, journal, game);
                if (rolledBack)
                {
                    TryDeleteJournal(installKey);
                }
                TryDeleteDirectory(stagingRoot);
                if (ex is OperationCanceledException)
                {
                    return new InstallResult
                    {
                        Success = false, Cancelled = true, ExitCode = ExitCodes.Cancelled,
                        Message = "Operation cancelled; applied changes were rolled back.",
                        RolledBack = rolledBack, Errors = ["Cancelled by user."],
                    };
                }
                return new InstallResult
                {
                    Success = false, ExitCode = ExitCodes.InstallFailed,
                    Message = ex.Message, Errors = [ex.Message], RolledBack = rolledBack, BackupId = effectiveBackupId,
                };
            }
        }
        finally
        {
            TryDeleteIfEmpty(stagingRoot);
        }
    }

    private GameInstallation? ResolveGame(string gameRoot)
    {
        if (string.IsNullOrWhiteSpace(gameRoot))
        {
            return null;
        }
        if (GameResolverOverride is not null)
        {
            return GameResolverOverride(gameRoot);
        }
        if (_detector.IsExcludedPath(gameRoot))
        {
            return null;
        }
        // Re-validate the recorded game root directly so tests can use temporary game fixtures in any directory.
        var direct = _detector.TryValidate(gameRoot, DetectionPlatform.Steam, "Configured path", null, null, out _);
        if (direct is not null && direct.Status == CompatibilityStatus.Supported && !_detector.IsExcludedPath(gameRoot))
        {
            return direct;
        }
        var manual = _detector.ResolveManualPath(gameRoot);
        if (manual is not null && !_detector.IsExcludedPath(manual.RootPath) && manual.Status is CompatibilityStatus.Supported or CompatibilityStatus.Experimental)
        {
            return manual;
        }
        // The same folder may have been detected through Steam/GOG/Epic metadata (e.g. a known build id in the
        // Steam appmanifest). Reuse that validated result instead of rejecting it because the raw hash is unknown.
        try
        {
            var normalized = Path.GetFullPath(gameRoot).TrimEnd('\\', '/');
            var detected = _detector.DetectAll().Installations.FirstOrDefault(i =>
                string.Equals(Path.GetFullPath(i.RootPath).TrimEnd('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(Path.GetFullPath(i.BinDirectory).TrimEnd('\\', '/'), normalized, StringComparison.OrdinalIgnoreCase));
            if (detected is not null && detected.Status is CompatibilityStatus.Supported or CompatibilityStatus.Experimental && !_detector.IsExcludedPath(detected.RootPath))
            {
                return detected;
            }
        }
        catch
        {
            // Detection is best-effort here; fall through to the direct result.
        }
        return direct ?? manual;
    }

    private static InstallResult Fail(int exitCode, string message) => new()
    {
        Success = false,
        ExitCode = exitCode,
        Message = message,
        Errors = [message],
    };

    private (bool Success, List<StagedFile> Files, string? Error) StageUserProvidedWeights(UserProvidedArtifact artifact, string componentId, GameInstallation game, string? userDirectory, string stagingRoot, CancellationToken ct)
    {
        var stagedFiles = new List<StagedFile>();
        var missing = new List<string>();
        var invalid = new List<string>();
        var userDir = Path.Combine(stagingRoot, "__user__");
        foreach (var f in artifact.Files)
        {
            ct.ThrowIfCancellationRequested();
            var fileName = Path.GetFileName(f.Destination.Replace('/', '\\'));
            string? source = null;
            // 1) existing installation file with the expected hash
            var existing = Path.Combine(game.BinDirectory, f.Destination.Replace('/', '\\'));
            if (File.Exists(existing) && string.Equals(Hashing.Sha256Hex(existing), Hashing.NormalizeSha256(f.Sha256), StringComparison.OrdinalIgnoreCase))
            {
                source = existing;
            }
            // 2) user-provided directory
            if (source is null && !string.IsNullOrWhiteSpace(userDirectory) && Directory.Exists(userDirectory))
            {
                var candidate = Directory.EnumerateFiles(userDirectory, fileName, SearchOption.AllDirectories).FirstOrDefault();
                if (candidate is not null)
                {
                    var hash = Hashing.Sha256Hex(candidate);
                    var size = new FileInfo(candidate).Length;
                    if (string.Equals(hash, Hashing.NormalizeSha256(f.Sha256), StringComparison.OrdinalIgnoreCase) && (f.SizeBytes == 0 || size == f.SizeBytes))
                    {
                        source = candidate;
                    }
                    else
                    {
                        invalid.Add($"{fileName} (SHA-256 or size mismatch)");
                        continue;
                    }
                }
            }
            if (source is null)
            {
                if (!invalid.Any(i => i.StartsWith(fileName, StringComparison.OrdinalIgnoreCase))) missing.Add(fileName);
                continue;
            }
            var stagedPath = Path.Combine(userDir, f.Destination.Replace('/', '\\'));
            Directory.CreateDirectory(Path.GetDirectoryName(stagedPath)!);
            if (!string.Equals(Path.GetFullPath(source), Path.GetFullPath(stagedPath), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(source, stagedPath, overwrite: true);
            }
            stagedFiles.Add(new StagedFile
            {
                ComponentId = componentId,
                RelativePath = f.Destination.Replace('/', '\\'),
                StagedPath = stagedPath,
                Sha256 = Hashing.NormalizeSha256(f.Sha256),
                SizeBytes = new FileInfo(stagedPath).Length,
            });
        }
        if (missing.Count > 0 || invalid.Count > 0)
        {
            var parts = new List<string>();
            if (missing.Count > 0) parts.Add("missing: " + string.Join(", ", missing));
            if (invalid.Count > 0) parts.Add("invalid: " + string.Join(", ", invalid));
            return (false, stagedFiles, "Mochi 0.1.1 model weights are required for this profile. Import the four .bin files extracted from your own nvngx_dlssnr.dll 310.9.16 (details: docs/09-neural-rendering.md). " + string.Join("; ", parts) + ". Alternatively install the 'amd-fsr-only' profile, which does not require Neural Rendering weights.");
        }
        return (true, stagedFiles, null);
    }

    private List<StagedFile> BuildConfigFiles(ProfileDefinition profile, GameInstallation game, string stagingRoot, IReadOnlyDictionary<string, string>? kcdOverrides, IReadOnlyDictionary<string, string>? amdOverrides)
    {
        var result = new List<StagedFile>();
        var configRoot = Path.Combine(stagingRoot, "__config__");
        Directory.CreateDirectory(configRoot);

        // KCDDLSS.ini: patch the existing file in place when present (preserves user keys, comments and encoding),
        // otherwise generate a fresh file from the built-in template.
        var kcdPath = Path.Combine(configRoot, "KCDDLSS.ini");
        var existingKcd = Path.Combine(game.BinDirectory, "KCDDLSS.ini");
        if (File.Exists(existingKcd))
        {
            try
            {
                var existingDoc = IniDocument.Load(existingKcd);
                ConfigGenerator.ApplyKcddlssSettings(existingDoc, profile, kcdOverrides);
                existingDoc.Save(kcdPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                _logger.Warn("config", $"Could not read existing KCDDLSS.ini ({ex.Message}); generating a new one.");
                File.WriteAllText(kcdPath, ConfigGenerator.BuildKcddlssIniText(profile, kcdOverrides), new UTF8Encoding(false));
            }
        }
        else
        {
            File.WriteAllText(kcdPath, ConfigGenerator.BuildKcddlssIniText(profile, kcdOverrides), new UTF8Encoding(false));
        }
        result.Add(new StagedFile
        {
            ComponentId = "config:kcddlss",
            RelativePath = "KCDDLSS.ini",
            StagedPath = kcdPath,
            Sha256 = Hashing.Sha256Hex(kcdPath),
            SizeBytes = new FileInfo(kcdPath).Length,
        });

        if (profile.Backend == GraphicsBackend.Amd)
        {
            // Patch the official OptiScaler.ini from the staged AMDNR payload, preserving comments and user keys.
            var baseIniPath = Path.Combine(stagingRoot, "AMDNR", "OptiScaler.ini");
            var existingAmdIni = Path.Combine(game.BinDirectory, "AMDNR", "OptiScaler.ini");
            if (!File.Exists(existingAmdIni) && !File.Exists(baseIniPath))
            {
                throw new IOException("AMDNR archive did not provide AMDNR\\OptiScaler.ini; cannot generate AMDNR configuration.");
            }
            var doc = IniDocument.Load(File.Exists(existingAmdIni) ? existingAmdIni : baseIniPath);
            ConfigGenerator.ApplyAmdnrSettings(doc, profile, amdOverrides);
            var stagedIni = Path.Combine(configRoot, "AMDNR", "OptiScaler.ini");
            Directory.CreateDirectory(Path.GetDirectoryName(stagedIni)!);
            doc.Save(stagedIni);
            result.RemoveAll(f => string.Equals(f.RelativePath, @"AMDNR\OptiScaler.ini", StringComparison.OrdinalIgnoreCase));
            result.Add(new StagedFile
            {
                ComponentId = "config:amdnr",
                RelativePath = @"AMDNR\OptiScaler.ini",
                StagedPath = stagedIni,
                Sha256 = Hashing.Sha256Hex(stagedIni),
                SizeBytes = new FileInfo(stagedIni).Length,
            });
        }
        return result;
    }

    private List<InstalledFileRecord> BuildFutureFileRecords(List<PlannedOperation> operations, List<StagedFile> orderedDesired,
        Dictionary<string, InstalledFileRecord> previousRecords, InstallManifest? previousManifest, BackupManifest? newBackup, string installKey,
        DateTimeOffset now, GameInstallation game, out List<InstalledFileRecord> extra)
    {
        extra = [];
        var records = new List<InstalledFileRecord>();
        var newBackupMap = newBackup?.Files.ToDictionary(f => f.RelativePath, StringComparer.OrdinalIgnoreCase) ?? new Dictionary<string, BackupFileRecord>(StringComparer.OrdinalIgnoreCase);
        foreach (var op in operations)
        {
            var staged = orderedDesired.First(s => string.Equals(s.RelativePath, op.RelativePath, StringComparison.OrdinalIgnoreCase));
            var hasBackup = false;
            string? backupId = null;
            string? backupRel = null;
            if (op.RequiresBackup)
            {
                if (op.BackupId is not null && op.BackupRelativePath is not null)
                {
                    hasBackup = true;
                    backupId = op.BackupId;
                    backupRel = op.BackupRelativePath;
                }
                else if (newBackupMap.TryGetValue(op.RelativePath, out var bf))
                {
                    hasBackup = true;
                    backupId = newBackup!.BackupId;
                    backupRel = bf.BackupRelativePath;
                }
                else if (previousRecords.TryGetValue(op.RelativePath, out var prev) && prev.HasBackup)
                {
                    hasBackup = true;
                    backupId = prev.BackupId;
                    backupRel = prev.BackupRelativePath;
                }
            }
            records.Add(new InstalledFileRecord
            {
                RelativePath = op.RelativePath,
                ComponentId = op.ComponentId,
                PreState = op.PreState,
                PreSha256 = op.PreState == FilePreState.DidNotExist ? null : op.PreSha256,
                PostSha256 = op.ExpectedSha256,
                SizeBytes = op.SizeBytes,
                HasBackup = hasBackup,
                BackupId = backupId,
                BackupRelativePath = backupRel,
                IsConfig = op.IsConfig,
                ModifiedUtc = now,
            });
        }
        return records;
    }

    private static List<string> DetectDirectoriesToCreate(string binDirectory, IEnumerable<string> relativePaths)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var rel in relativePaths)
        {
            var dir = Path.GetDirectoryName(Path.Combine(binDirectory, rel));
            while (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir) && PathSafety.IsWithinRoot(binDirectory, dir) &&
                   !string.Equals(Path.GetFullPath(dir).TrimEnd('\\'), Path.GetFullPath(binDirectory).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
            {
                result.Add(Path.GetRelativePath(binDirectory, dir));
                dir = Path.GetDirectoryName(dir);
            }
        }
        return result.OrderBy(d => d.Length).ToList();
    }

    // ------------------------------------------------------------------ Journal helpers

    private void SaveJournal(string installKey, InstallJournal journal)
    {
        Directory.CreateDirectory(_paths.InstallDirectory(installKey));
        JsonUtil.SaveFile(_paths.JournalFile(installKey), journal);
    }

    private void TryDeleteJournal(string installKey)
    {
        try
        {
            var file = _paths.JournalFile(installKey);
            if (File.Exists(file)) File.Delete(file);
        }
        catch { }
    }

    public bool HasPendingJournal(string installKey) => File.Exists(_paths.JournalFile(installKey));

    public RecoveryInfo GetRecoveryInfo(GameInstallation game)
    {
        var file = _paths.JournalFile(game.InstallKey);
        if (!File.Exists(file))
        {
            return new RecoveryInfo { Pending = false };
        }
        try
        {
            var journal = JsonUtil.Deserialize<InstallJournal>(File.ReadAllText(file));
            if (journal is null)
            {
                return new RecoveryInfo { Pending = true, GameRoot = game.RootPath, Error = "Journal file is empty or invalid." };
            }
            return new RecoveryInfo
            {
                Pending = !journal.Completed,
                ProfileKey = journal.ProfileKey,
                Backend = journal.Backend,
                StartedUtc = journal.StartedUtc,
                GameRoot = journal.GameRoot,
                EntryCount = journal.Entries.Count,
                AppliedCount = journal.Entries.Count(e => e.Applied),
            };
        }
        catch (Exception ex)
        {
            return new RecoveryInfo { Pending = true, GameRoot = game.RootPath, Error = ex.Message };
        }
    }

    /// <summary>Public recovery entry point used at startup, in diagnostics and by the CLI --recover command.</summary>
    public CleanupResult RecoverInterrupted(GameInstallation game)
    {
        if (!HasPendingJournal(game.InstallKey))
        {
            return new CleanupResult { Success = true, Message = "No interrupted installation was found; nothing to recover." };
        }
        if (_guard.IsGameRunning())
        {
            return new CleanupResult { Success = false, Message = "Kingdom Come: Deliverance is running. Close the game before recovering an interrupted installation." };
        }
        var info = GetRecoveryInfo(game);
        var ok = RecoverJournal(game.InstallKey);
        if (ok)
        {
            _logger.Info("recover", $"Recovered interrupted installation for profile '{info.ProfileKey ?? "unknown"}' ({info.EntryCount} journal entries).");
            return new CleanupResult
            {
                Success = true,
                Message = $"Interrupted installation ({info.ProfileKey ?? "unknown profile"}) was rolled back to the previous state.",
                RestoredFiles = [],
                RemovedFiles = [],
            };
        }
        return new CleanupResult
        {
            Success = false,
            Message = "Recovery of the interrupted installation did not complete. The journal was kept; fix the reported problem and run recovery again.",
            Errors = [info.Error ?? "One or more files could not be rolled back. See the application log."],
        };
    }

    public bool RecoverJournal(string installKey)
    {
        var file = _paths.JournalFile(installKey);
        if (!File.Exists(file))
        {
            return false;
        }
        try
        {
            var journal = JsonUtil.Deserialize<InstallJournal>(File.ReadAllText(file));
            if (journal is null)
            {
                QuarantineCorruptJournal(file, "empty journal");
                return false;
            }
            if (journal.Completed)
            {
                TryDeleteJournal(installKey);
                return true;
            }
            var bin = Path.Combine(journal.GameRoot, "Bin", "Win64");
            var game = _detector.ResolveManualPath(journal.GameRoot);
            if (game is not null)
            {
                bin = game.BinDirectory;
            }
            var ok = TryRollbackJournal(installKey, journal, game, bin);
            if (ok)
            {
                TryDeleteJournal(installKey);
            }
            return ok;
        }
        catch (Exception ex)
        {
            _logger.Error("recover", $"Journal recovery failed: {ex.Message}");
            if (ex is System.Text.Json.JsonException)
            {
                QuarantineCorruptJournal(file, ex.Message);
            }
            return false;
        }
    }

    private void QuarantineCorruptJournal(string file, string reason)
    {
        try
        {
            var quarantine = file + ".corrupt-" + DateTimeOffset.Now.ToString("yyyyMMdd-HHmmss");
            File.Move(file, quarantine, overwrite: true);
            _logger.Error("recover", $"Journal file is unreadable ({reason}); it was quarantined as {quarantine}. No file was changed by the quarantine.");
        }
        catch (Exception ex)
        {
            _logger.Error("recover", $"Could not quarantine unreadable journal: {ex.Message}");
        }
    }

    private bool TryRollbackJournal(string installKey, InstallJournal journal, GameInstallation? game, string? binOverride = null)
    {
        var bin = binOverride ?? game?.BinDirectory ?? Path.Combine(journal.GameRoot, "Bin", "Win64");
        var ok = true;
        for (var i = journal.Entries.Count - 1; i >= 0; i--)
        {
            var e = journal.Entries[i];
            if (!e.Applied)
            {
                continue;
            }
            try
            {
                var dest = PathSafety.CombineUnderRoot(bin, e.RelativePath);
                var reparsePoint = PathSafety.FindReparsePointUnderRoot(bin, dest);
                if (reparsePoint is not null)
                {
                    _logger.Error("rollback", $"Refusing to roll back through a symbolic link or junction: {reparsePoint}");
                    ok = false;
                    continue;
                }
                if (e.HadPreviousFile && e.BackupId is not null && e.BackupRelativePath is not null)
                {
                    var backupPath = _backups.GetBackupFilePath(installKey, e.BackupId, e.BackupRelativePath);
                    if (File.Exists(backupPath))
                    {
                        var tmp = dest + ".kcdne-rollback.tmp";
                        File.Copy(backupPath, tmp, overwrite: true);
                        File.Move(tmp, dest, overwrite: true);
                        var restoredHash = Hashing.Sha256Hex(dest);
                        if (e.PreviousSha256 is not null && !string.Equals(restoredHash, e.PreviousSha256, StringComparison.OrdinalIgnoreCase))
                        {
                            _logger.Error("rollback", $"Restored file {e.RelativePath} failed SHA-256 verification after rollback.");
                            ok = false;
                        }
                        else
                        {
                            _logger.Info("rollback", $"Restored {e.RelativePath} from backup {e.BackupId}");
                        }
                    }
                    else
                    {
                        _logger.Error("rollback", $"Backup file missing for {e.RelativePath}: {backupPath}");
                        ok = false;
                    }
                }
                else if (File.Exists(dest))
                {
                    File.Delete(dest);
                    _logger.Info("rollback", $"Removed added file {e.RelativePath}");
                }
            }
            catch (Exception ex)
            {
                _logger.Error("rollback", $"Failed to roll back {e.RelativePath}: {ex.Message}");
                ok = false;
            }
        }

        // Remove directories that were created by the failed transaction (only if empty).
        if (game is not null || Directory.Exists(bin))
        {
            foreach (var dir in (journal.PreviousManifest?.CreatedDirectories ?? []).Concat(DetectDirectoriesToCreate(bin, journal.Entries.Select(e => e.RelativePath)))
                         .Distinct(StringComparer.OrdinalIgnoreCase).OrderByDescending(d => d.Length))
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
        }

        // Restore the previous manifest (or remove it if this was the first installation).
        try
        {
            if (journal.PreviousManifest is not null)
            {
                SaveManifest(installKey, journal.PreviousManifest);
            }
            else
            {
                DeleteManifest(installKey);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("rollback", $"Failed to restore manifest: {ex.Message}");
            ok = false;
        }
        return ok;
    }

    private static void TryDeleteDirectory(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path))
            {
                Directory.Delete(path, recursive: true);
            }
        }
        catch { }
    }

    private static void TryDeleteIfEmpty(string path)
    {
        try
        {
            if (!string.IsNullOrEmpty(path) && Directory.Exists(path) && !Directory.EnumerateFileSystemEntries(path).Any())
            {
                Directory.Delete(path);
            }
        }
        catch { }
    }
}

internal static class ProfileExtensions
{
    public static string DisplayName(this ProfileDefinition p) => p.Name;
}
