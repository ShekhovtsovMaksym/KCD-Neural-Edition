using System.Globalization;
using System.Text;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Hosting;

namespace KcdNeuralEdition.Cli;

/// <summary>Command-line front-end. Shares KcdNeuralEngine (the same engine as the WPF application).</summary>
public static class CliRunner
{
    public static async Task<int> RunAsync(string[] args, TextWriter stdout, TextWriter stderr, KcdNeuralEngine? engine = null, CancellationToken ct = default)
    {
        CliOptions options;
        try
        {
            options = CliParser.Parse(args);
        }
        catch (CliParseException ex)
        {
            stderr.WriteLine("error: " + ex.Message);
            return ExitCodes.InvalidArguments;
        }

        if (options.Help || args.Length == 0)
        {
            stdout.WriteLine(CliParser.HelpText);
            return options.Help ? ExitCodes.Success : ExitCodes.InvalidArguments;
        }
        if (options.Version)
        {
            stdout.WriteLine($"{AppInfo.ProductName} {AppInfo.Version}");
            return ExitCodes.Success;
        }
        if (options.Commands.Count == 0)
        {
            stderr.WriteLine("error: no command specified. Use --help for usage.");
            return ExitCodes.InvalidArguments;
        }
        var distinctCommands = options.Commands.Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (distinctCommands.Count > 1)
        {
            stderr.WriteLine("error: only one command can be used at a time: " + string.Join(", ", distinctCommands.Where(c => c != "__conflict__")));
            return ExitCodes.InvalidArguments;
        }

        try
        {
            engine ??= KcdNeuralEngine.Create();
            if (!string.IsNullOrWhiteSpace(options.Language))
            {
                engine.Localization.SetCulture(options.Language);
            }
            if (options.Verbose)
            {
                engine.Logger.EchoToConsole = true;
                engine.Logger.ConsoleWriter = stderr;
            }
            var command = options.Commands[0];
            var output = await ExecuteAsync(command, options, engine, stdout, stderr, ct).ConfigureAwait(false);
            if (options.Output is not null && command is not ("export-diagnostics" or "diagnose"))
            {
                try
                {
                    var path = Path.GetFullPath(options.Output);
                    Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                    File.WriteAllText(path, JsonUtil.Serialize(output.Payload, indented: true));
                    if (!options.Json) stdout.WriteLine("Result written to: " + path);
                }
                catch (Exception ex)
                {
                    stderr.WriteLine("error: could not write output file: " + ex.Message);
                }
            }
            if (options.Json)
            {
                stdout.WriteLine(JsonUtil.Serialize(output.Payload));
            }
            return output.ExitCode;
        }
        catch (OperationCanceledException)
        {
            stderr.WriteLine("Cancelled.");
            return ExitCodes.Cancelled;
        }
        catch (Exception ex)
        {
            if (options.Json)
            {
                stdout.WriteLine(JsonUtil.Serialize(new { success = false, error = ex.Message, exitCode = ExitCodes.GeneralError }));
            }
            stderr.WriteLine("error: " + ex.Message);
            return ExitCodes.GeneralError;
        }
    }

    // ------------------------------------------------------------------ helpers

    private sealed record CommandOutcome(int ExitCode, object Payload)
    {
        public static CommandOutcome From(int exitCode, object payload) => new(exitCode, payload);
    }

    private static bool TryGetGame(KcdNeuralEngine engine, CliOptions options, out GameInstallation? game, out GameDetectionResult detection)
    {
        detection = engine.DetectGame();
        game = null;
        if (!string.IsNullOrWhiteSpace(options.GamePath))
        {
            var manual = engine.Detector.ResolveManualPath(options.GamePath);
            if (manual is not null)
            {
                game = manual;
                return true;
            }
        }
        game = detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported)
               ?? detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental)
               ?? detection.Installations.FirstOrDefault();
        return game is not null;
    }

    private static async Task<CommandOutcome> ExecuteAsync(string command, CliOptions options, KcdNeuralEngine engine, TextWriter stdout, TextWriter stderr, CancellationToken ct)
    {
        var human = options.Json ? stderr : stdout;
        switch (command)
        {
            case "detect":
            {
                var detection = engine.DetectGame();
                var hardware = engine.DetectHardware();
                var recommended = engine.RecommendedProfile(hardware.SelectedGpu, hardware.PrimaryDisplay);
                var payload = new
                {
                    success = detection.Installations.Count > 0,
                    exitCode = detection.Installations.Count > 0 ? ExitCodes.Success : ExitCodes.GameNotFound,
                    game = detection.Installations.Select(g => new { g.RootPath, g.BinDirectory, g.Platform, g.GameVersion, g.BuildId, Status = g.Status.ToString(), g.StatusReason, g.DetectionSource }),
                    rejected = detection.Rejected.Select(r => new { r.Path, r.Reason, r.Source }),
                    hardware = new
                    {
                        hardware.OsVersion, hardware.OsBuild, hardware.CpuName, hardware.CpuLogicalCores,
                        MemoryGb = Math.Round(hardware.TotalPhysicalMemoryBytes / 1073741824.0, 1),
                        gpus = hardware.Gpus.Select(g => new { g.AdapterIndex, g.Name, VendorId = $"0x{g.VendorId:x4}", DeviceId = $"0x{g.DeviceId:x4}", g.DedicatedVideoMemoryMb, g.DriverVersion, g.DriverVersionFriendly, g.FeatureLevels, g.IsIntegrated, g.IsSoftware, g.AdapterLuid }),
                        selectedGpu = hardware.SelectedGpu?.Name,
                        displays = hardware.Displays,
                        capabilities = HardwareSupport.Analyze(hardware.SelectedGpu),
                        recommendedProfile = recommended?.Key,
                    },
                    exitCodeValue = detection.Installations.Count > 0 ? ExitCodes.Success : ExitCodes.GameNotFound,
                };
                human.WriteLine($"Game: {(detection.Installations.Count > 0 ? detection.Installations[0].RootPath + " (" + detection.Installations[0].GameVersion + ", " + detection.Installations[0].Platform + ", " + detection.Installations[0].Status + ")" : "not found")}");
                foreach (var r in detection.Rejected.Where(r => r.Source.Contains("Excluded", StringComparison.OrdinalIgnoreCase) || r.Reason.Contains("incomplete", StringComparison.OrdinalIgnoreCase)))
                {
                    human.WriteLine($"  rejected: {r.Path} — {r.Reason}");
                }
                if (hardware.SelectedGpu is { } gpu)
                {
                    human.WriteLine($"GPU: {gpu.Name} | vendor 0x{gpu.VendorId:x4} device 0x{gpu.DeviceId:x4} | {gpu.DedicatedVideoMemoryMb} MB | driver {gpu.DriverVersion} ({gpu.DriverVersionFriendly ?? "n/a"}) | feature levels: {string.Join(", ", gpu.FeatureLevels)}");
                }
                if (hardware.PrimaryDisplay is { } d)
                {
                    human.WriteLine($"Display: {d.Width}x{d.Height} @ {d.RefreshRate} Hz");
                }
                if (recommended is not null)
                {
                    human.WriteLine($"Recommended profile: {recommended.Key} ({recommended.Name})");
                }
                return CommandOutcome.From(detection.Installations.Count > 0 ? ExitCodes.Success : ExitCodes.GameNotFound, payload);
            }
            case "status":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    var nf = new { success = false, exitCode = ExitCodes.GameNotFound, error = "Game installation not found." };
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, nf);
                }
                var hardware = engine.DetectHardware();
                var manifest = engine.CurrentManifest(game);
                var verification = await engine.Installer.VerifyAsync(game!).ConfigureAwait(false);
                var profile = manifest is not null ? engine.Profiles.Find(manifest.ActiveProfileKey) : null;
                var run = engine.Installer.AnalyzeLogs(game!, profile);
                var recovery = engine.Installer.GetRecoveryInfo(game!);
                var recommended = engine.RecommendedProfile(hardware.SelectedGpu, hardware.PrimaryDisplay);
                var payload = new
                {
                    success = true, exitCode = ExitCodes.Success,
                    game = new { game!.RootPath, game.GameVersion, Platform = game.Platform.ToString(), Status = game.Status.ToString() },
                    gpu = hardware.SelectedGpu,
                    display = hardware.PrimaryDisplay,
                    installed = manifest is not null,
                    backend = manifest?.Backend.ToString(),
                    activeProfile = manifest?.ActiveProfileKey,
                    profileName = profile?.Name,
                    state = manifest is null ? "NotInstalled" : "Configured",
                    recovery,
                    verification = new { staticVerified = verification.Success, issues = verification.Issues },
                    runtime = new { State = run.State.ToString(), Verification = run.Verification.ToString(), run.Summary, run.ActiveBackend, run.FallbackDetected, run.CriteriaMet, run.CriteriaFailed, run.FallbackReasons, run.StaleLogDetected, run.LogLastWriteUtc, run.InstallUpdatedUtc },
                    backupId = manifest?.BackupId,
                    backups = manifest is null ? [] : engine.Installer.Backups.ListBackups(game.InstallKey).Select(b => new { b.BackupId, b.CreatedUtc, b.Reason, Files = b.Files.Count }),
                    recommendedProfile = recommended?.Key,
                };
                human.WriteLine($"Game: {game.RootPath} ({game.GameVersion}, {game.Platform}, {game.Status})");
                if (recovery.Pending)
                {
                    human.WriteLine($"Recovery required: interrupted installation of profile '{recovery.ProfileKey ?? "unknown"}' ({recovery.AppliedCount}/{recovery.EntryCount} entries applied). Run --recover.");
                }
                if (manifest is null)
                {
                    human.WriteLine("Integration: NOT INSTALLED");
                }
                else
                {
                    human.WriteLine($"Integration: INSTALLED — backend {manifest.Backend}, profile {manifest.ActiveProfileKey} ({profile?.Name})");
                    human.WriteLine($"Static verification: {(verification.Success ? "OK" : verification.Issues.Count + " issue(s)")}");
                    if (run.StaleLogDetected) human.WriteLine($"Runtime: NOT TESTED — {run.Summary}");
                    else human.WriteLine($"Runtime: {run.State} — {run.Summary}");
                    human.WriteLine($"Backup: {manifest.BackupId ?? "none"}");
                }
                return CommandOutcome.From(ExitCodes.Success, payload);
            }
            case "list-profiles":
            {
                var hardware = engine.DetectHardware();
                var display = hardware.PrimaryDisplay;
                var list = engine.Profiles.Profiles.Select(p =>
                {
                    var compat = HardwareSupport.CheckProfileCompatibility(hardware.SelectedGpu, p, out var reason);
                    var mode = p.Backend == GraphicsBackend.Nvidia && p.Kcddlss.TryGetValue("Mode", out var m) ? ResolutionCalculator.ParseMode(m) : UpscaleMode.Performance;
                    var res = display is not null && p.Backend == GraphicsBackend.Nvidia ? ResolutionCalculator.Calculate(display.Width, display.Height, mode) : null;
                    return new
                    {
                        p.Key, p.Code, p.Name, Backend = p.Backend.ToString(), Compatibility = compat.ToString(), reason,
                        p.IsRecommended, p.IsExperimental, p.IsCustom, p.IsInstallableProfile, p.RequiresNeuralModel,
                        p.RelativeQuality, p.RelativeLoad, p.Upscaler, p.NeuralRendering, p.FrameGeneration, Verification = p.Verification.ToString(),
                        p.KnownLimitations,
                        renderResolution = res is null ? null : $"{res.RenderWidth}x{res.RenderHeight}",
                        outputResolution = display is null ? null : $"{display.Width}x{display.Height}",
                        components = engine.ResolveComponents(p, hardware.SelectedGpu).Required.Select(c => c.Id),
                    };
                }).ToList();
                human.WriteLine($"{"Key",-26} {"Code",-10} {"Backend",-8} {"Compat",-13} {"Name"}");
                foreach (var p in list)
                {
                    human.WriteLine($"{p.Key,-26} {p.Code,-10} {p.Backend,-8} {p.Compatibility,-13} {p.Name}");
                }
                return CommandOutcome.From(ExitCodes.Success, new { success = true, exitCode = ExitCodes.Success, profiles = list });
            }
            case "install":
            {
                if (!TryGetGame(engine, options, out var game, out var detection))
                {
                    var nf = new { success = false, exitCode = ExitCodes.GameNotFound, error = "Game installation not found. Use --game-path." };
                    human.WriteLine("Game installation not found. Use --game-path to specify it.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, nf);
                }
                var hardware = engine.DetectHardware();
                var profile = options.Profile is not null ? engine.Profiles.Find(options.Profile) : engine.RecommendedProfile(hardware.SelectedGpu, hardware.PrimaryDisplay);
                if (profile is null)
                {
                    human.WriteLine($"Profile not found: {options.Profile ?? "(recommended)"}");
                    return CommandOutcome.From(options.Profile is not null ? ExitCodes.InvalidArguments : ExitCodes.Unsupported, new { success = false, exitCode = options.Profile is not null ? ExitCodes.InvalidArguments : ExitCodes.Unsupported, error = "Profile unavailable." });
                }
                var custom = ParseSetValues(options.SetValues);
                if (custom.Error is not null)
                {
                    human.WriteLine(custom.Error);
                    return CommandOutcome.From(ExitCodes.InvalidArguments, new { success = false, exitCode = ExitCodes.InvalidArguments, error = custom.Error });
                }
                var installOptions = new InstallOptions
                {
                    GameRoot = options.GamePath ?? game!.RootPath,
                    ProfileKey = profile.Key,
                    Backend = profile.Backend,
                    DryRun = options.DryRun,
                    Offline = options.Offline,
                    AdoptExisting = options.AdoptExisting,
                    DownloadsDirectory = engine.Settings.Current.DownloadsDirectory,
                    CustomSettings = custom.Values,
                    UserWeightsDirectory = options.UserWeights,
                    HardwareOverride = hardware,
                    SelectedGpuLuid = engine.Settings.Current.SelectedAdapterLuid,
                };
                var progress = new Progress<ProgressReport>(p =>
                {
                    if (p.Stage == "download" && p.TotalBytes is > 0)
                    {
                        human.WriteLine($"  [{p.Stage}] {p.Message} {p.Percent:0}% ({p.BytesReceived / 1048576} / {p.TotalBytes / 1048576} MB)");
                    }
                    else if (p.Stage != "apply" || p.Percent is null || p.Percent >= 100)
                    {
                        human.WriteLine($"  [{p.Stage}] {p.Message}");
                    }
                });
                var result = await engine.Installer.InstallAsync(installOptions, progress, ct).ConfigureAwait(false);
                human.WriteLine(result.Message);
                if (result.Plan is { IsDryRun: true } plan)
                {
                    human.WriteLine($"  Backend: {plan.Backend}, profile: {plan.ProfileKey}, dry-run: {plan.IsDryRun}");
                    foreach (var c in plan.Components)
                    {
                        human.WriteLine($"  Component: {c.Definition.Id} {c.Definition.Version} — {c.Status}{(c.IsCached ? " (cached)" : "")}");
                    }
                    foreach (var c in plan.Conflicts)
                    {
                        human.WriteLine($"  Conflict: {c.RelativePath} [{c.Kind}] {c.Description}");
                    }
                    foreach (var w in plan.Warnings) human.WriteLine($"  Note: {w}");
                }
                return CommandOutcome.From(result.ExitCode, result);
            }
            case "verify":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var result = await engine.Installer.VerifyAsync(game!).ConfigureAwait(false);
                if (engine.CurrentManifest(game) is null)
                {
                    human.WriteLine("Integration is not installed.");
                    return CommandOutcome.From(ExitCodes.NotInstalled, new { success = false, exitCode = ExitCodes.NotInstalled, verification = result });
                }
                human.WriteLine(result.Success ? $"Verification OK: {string.Join("; ", result.Passed.Select(p => p.Message).Take(3))}" : $"Verification failed: {result.Issues.Count} issue(s)");
                foreach (var i in result.Issues) human.WriteLine($"  [{i.Code}] {i.Message}");
                return CommandOutcome.From(result.Success ? ExitCodes.Success : ExitCodes.VerificationFailed, new { success = result.Success, exitCode = result.Success ? ExitCodes.Success : ExitCodes.VerificationFailed, verification = result });
            }
            case "diagnose":
            case "export-diagnostics":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var report = await engine.Installer.DiagnoseAsync(game!).ConfigureAwait(false);
                string? zip = null;
                if (command == "export-diagnostics" || !string.IsNullOrWhiteSpace(options.Output))
                {
                    zip = engine.Installer.ExportDiagnostics(game!, report, options.Output);
                }
                human.WriteLine($"Diagnostics for profile: {report.ProfileKey ?? "(not installed)"} — backend: {report.Backend ?? "none"}");
                foreach (var c in report.Checks)
                {
                    human.WriteLine($"  [{(c.Passed ? "OK" : c.IsWarning ? "WARN" : "FAIL")}] {c.Title}: {c.Detail}");
                }
                human.WriteLine($"  Active backend (last run): {report.Run.ActiveBackend ?? "n/a"}");
                human.WriteLine($"  Runtime state: {report.Run.State} — {report.Run.Summary}");
                if (report.Run.FallbackDetected) human.WriteLine("  Fallback detected: " + string.Join("; ", report.Run.FallbackReasons.Take(3)));
                if (zip is not null) human.WriteLine("Diagnostic archive: " + zip);
                var ok = report.Checks.All(c => c.Passed || c.IsWarning);
                return CommandOutcome.From(command == "export-diagnostics" ? (zip is not null ? ExitCodes.Success : ExitCodes.GeneralError) : (ok ? ExitCodes.Success : ExitCodes.VerificationFailed),
                    new { success = ok, exitCode = ok ? ExitCodes.Success : ExitCodes.VerificationFailed, report, diagnosticArchive = zip });
            }
            case "repair":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                if (engine.CurrentManifest(game) is null)
                {
                    human.WriteLine("Integration is not installed; nothing to repair.");
                    return CommandOutcome.From(ExitCodes.NotInstalled, new { success = false, exitCode = ExitCodes.NotInstalled, message = "Not installed." });
                }
                var result = await engine.Installer.RepairAsync(game!, progress: null, ct).ConfigureAwait(false);
                human.WriteLine(result.Message);
                return CommandOutcome.From(result.Success ? ExitCodes.Success : ExitCodes.InstallFailed, new { success = result.Success, exitCode = result.Success ? ExitCodes.Success : ExitCodes.InstallFailed, result });
            }
            case "check-updates":
            {
                var hardware = engine.DetectHardware();
                var detection = engine.DetectGame();
                var game = detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported)
                           ?? detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental);
                var manifest = game is not null ? engine.CurrentManifest(game) : null;
                var result = await engine.Updates.CheckAsync(game, manifest, hardware, options.UpdateFeed, ct).ConfigureAwait(false);
                human.WriteLine(result.Message);
                if (result.FeedSource is not null) human.WriteLine($"Feed: {result.FeedSource}");
                foreach (var item in result.Items)
                {
                    human.WriteLine($"  [{item.Status}] {item.Kind} {item.Id}: {item.CurrentVersion} -> {item.AvailableVersion} ({item.Channel}, compatibility {item.Compatibility})");
                    if (!string.IsNullOrWhiteSpace(item.Changelog)) human.WriteLine("      " + item.Changelog);
                }
                var code = result.Success ? ExitCodes.Success : ExitCodes.GeneralError;
                return CommandOutcome.From(code, new { success = result.Success, exitCode = code, result });
            }
            case "skip-update":
            {
                var spec = options.SkipUpdate ?? string.Empty;
                var at = spec.LastIndexOf('@');
                if (at <= 0 || at == spec.Length - 1)
                {
                    human.WriteLine("Invalid --skip-update value. Use id@version, for example app@0.1.0-alpha.3.");
                    return CommandOutcome.From(ExitCodes.InvalidArguments, new { success = false, exitCode = ExitCodes.InvalidArguments, error = "Invalid id@version." });
                }
                var id = spec[..at];
                var version = spec[(at + 1)..];
                engine.Updates.Skip(id, version);
                human.WriteLine($"Skipped {id} {version}. It will not be offered as an update again until it is un-skipped.");
                return CommandOutcome.From(ExitCodes.Success, new { success = true, exitCode = ExitCodes.Success, id, version, skipped = true });
            }
            case "backup":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                try
                {
                    var backup = engine.Installer.CreateBackupNow(game!);
                    var intact = engine.Installer.Backups.VerifyBackup(backup, out var backupErrors);
                    human.WriteLine($"Backup created: {backup.BackupId} ({backup.Files.Count} file(s), integrity {(intact ? "verified" : "FAILED")})");
                    foreach (var e in backupErrors) human.WriteLine("  error: " + e);
                    var code = intact ? ExitCodes.Success : ExitCodes.GeneralError;
                    return CommandOutcome.From(code, new { success = intact, exitCode = code, backup, integrityOk = intact, errors = backupErrors });
                }
                catch (Exception ex)
                {
                    human.WriteLine("Backup failed: " + ex.Message);
                    return CommandOutcome.From(ExitCodes.GeneralError, new { success = false, exitCode = ExitCodes.GeneralError, error = ex.Message });
                }
            }
            case "recover":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var recovery = engine.Installer.RecoverInterrupted(game!);
                human.WriteLine(recovery.Message);
                foreach (var e in recovery.Errors) human.WriteLine("  error: " + e);
                var code = recovery.Success ? ExitCodes.Success : ExitCodes.RestoreFailed;
                return CommandOutcome.From(code, new { success = recovery.Success, exitCode = code, result = recovery });
            }
            case "uninstall":
            case "restore":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var manifest = engine.CurrentManifest(game);
                var isBackupRestore = command == "restore" && !string.IsNullOrWhiteSpace(options.BackupId);
                if (manifest is null && !isBackupRestore)
                {
                    human.WriteLine("Integration is not installed.");
                    return CommandOutcome.From(ExitCodes.NotInstalled, new { success = false, exitCode = ExitCodes.NotInstalled, message = "Not installed." });
                }
                CleanupResult result;
                if (isBackupRestore)
                {
                    result = await engine.Installer.RestoreBackupAsync(game!, options.BackupId!, ct).ConfigureAwait(false);
                }
                else
                {
                    result = await engine.Installer.UninstallAsync(game!, progress: null, ct).ConfigureAwait(false);
                }
                human.WriteLine(result.Message);
                foreach (var s in result.SkippedFiles) human.WriteLine("  kept: " + s);
                foreach (var e in result.Errors) human.WriteLine("  error: " + e);
                var code = result.Success ? ExitCodes.Success : (command == "restore" ? ExitCodes.RestoreFailed : ExitCodes.GeneralError);
                return CommandOutcome.From(code, new { success = result.Success, exitCode = code, result });
            }
            case "list-backups":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var backups = engine.Installer.Backups.ListBackups(game!.InstallKey);
                if (backups.Count == 0) human.WriteLine("No backups found.");
                foreach (var b in backups)
                {
                    human.WriteLine($"{b.BackupId} | {b.CreatedUtc:yyyy-MM-dd HH:mm:ss} | {b.Reason} | {b.Files.Count} file(s) | {b.MachineName} / {b.GpuName}");
                }
                return CommandOutcome.From(ExitCodes.Success, new { success = true, exitCode = ExitCodes.Success, backups });
            }
            case "import-weights":
            {
                var artifact = engine.Components.GetUserArtifact("mochi-model-weights");
                var folder = options.ImportWeights!;
                var files = new List<object>();
                var ok = artifact is not null && Directory.Exists(folder);
                if (artifact is not null && Directory.Exists(folder))
                {
                    foreach (var f in artifact.Files)
                    {
                        var name = Path.GetFileName(f.Destination);
                        var candidate = Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault();
                        var valid = false;
                        string status;
                        if (candidate is null) status = "missing";
                        else
                        {
                            var hash = Core.Security.Hashing.Sha256Hex(candidate);
                            var size = new FileInfo(candidate).Length;
                            valid = string.Equals(hash, f.Sha256, StringComparison.OrdinalIgnoreCase) && size == f.SizeBytes;
                            status = valid ? "verified" : "sha256/size mismatch";
                        }
                        ok &= valid;
                        files.Add(new { name, status, expectedSha256 = f.Sha256, expectedSize = f.SizeBytes });
                        human.WriteLine($"  {name}: {status}");
                    }
                }
                else
                {
                    human.WriteLine("Weights folder not found: " + folder);
                }
                var code = ok ? ExitCodes.Success : ExitCodes.ComponentError;
                return CommandOutcome.From(code, new { success = ok, exitCode = code, folder, files });
            }
            case "import-archive":
            {
                var file = options.ImportArchive!;
                if (!File.Exists(file))
                {
                    human.WriteLine("Archive not found: " + file);
                    return CommandOutcome.From(ExitCodes.ComponentError, new { success = false, exitCode = ExitCodes.ComponentError, error = "Archive not found." });
                }
                var name = Path.GetFileName(file);
                var component = engine.Components.Components.FirstOrDefault(c => string.Equals(c.ArchiveName, name, StringComparison.OrdinalIgnoreCase));
                if (component is null)
                {
                    human.WriteLine($"No component in the manifest uses archive '{name}'.");
                    return CommandOutcome.From(ExitCodes.ComponentError, new { success = false, exitCode = ExitCodes.ComponentError, error = "Unknown archive name." });
                }
                try
                {
                    var verified = engine.Store.ImportLocalArchive(component, file);
                    human.WriteLine($"Imported and verified {component.Id} {component.Version}: {verified.ArchivePath}");
                    return CommandOutcome.From(ExitCodes.Success, new { success = true, exitCode = ExitCodes.Success, component = component.Id, path = verified.ArchivePath });
                }
                catch (ComponentException ex)
                {
                    human.WriteLine("Import failed: " + ex.Message);
                    return CommandOutcome.From(ExitCodes.ComponentError, new { success = false, exitCode = ExitCodes.ComponentError, error = ex.Message });
                }
            }
            case "launch":
            {
                if (!TryGetGame(engine, options, out var game, out _))
                {
                    human.WriteLine("Game installation not found.");
                    return CommandOutcome.From(ExitCodes.GameNotFound, new { success = false, exitCode = ExitCodes.GameNotFound });
                }
                var message = engine.LaunchGame(game!);
                human.WriteLine(message);
                return CommandOutcome.From(ExitCodes.Success, new { success = true, exitCode = ExitCodes.Success, message });
            }
            default:
                stderr.WriteLine("error: unknown command " + command);
                return CommandOutcome.From(ExitCodes.InvalidArguments, new { success = false, exitCode = ExitCodes.InvalidArguments, error = "Unknown command." });
        }
    }

    private static (Dictionary<string, string>? Values, string? Error) ParseSetValues(List<string> items)
    {
        if (items.Count == 0)
        {
            return (null, null);
        }
        var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var item in items)
        {
            var idx = item.IndexOf('=');
            if (idx <= 0 || idx == item.Length - 1)
            {
                return (null, $"Invalid --set value '{item}'. Use key=value.");
            }
            dict[item[..idx].Trim()] = item[(idx + 1)..].Trim();
        }
        return (dict, null);
    }
}
