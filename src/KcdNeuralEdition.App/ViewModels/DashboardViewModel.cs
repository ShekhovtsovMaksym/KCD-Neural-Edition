using System.IO;
using System.Windows;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Infrastructure.Components;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class DashboardViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private GameInstallation? _game;
    private HardwareSnapshot? _hardware;
    private ProfileDefinition? _recommended;
    private InstallManifest? _manifest;
    private KcdNeuralEdition.Diagnostics.RunAnalysis? _run;
    private CancellationTokenSource? _cts;

    public string GameValue { get; private set; } = "-";
    public string GamePathValue { get; private set; } = "-";
    public string GameVersionValue { get; private set; } = "-";
    public string PlatformValue { get; private set; } = "-";
    public string GpuValue { get; private set; } = "-";
    public string VramValue { get; private set; } = "-";
    public string DriverValue { get; private set; } = "-";
    public string DisplayValue { get; private set; } = "-";
    public string InstallStateValue { get; private set; } = "-";
    public string ActiveProfileValue { get; private set; } = "-";
    public string TechnologiesValue { get; private set; } = "-";
    public string BackupValue { get; private set; } = "-";
    public string DependenciesValue { get; private set; } = "-";
    public string RecommendedValue { get; private set; } = "-";
    public string HardwareSourceValue { get; private set; } = "-";
    public bool HasGame { get; private set; }
    public bool HasRecommended { get; private set; }

    private bool _isBusy;
    public bool IsBusy { get => _isBusy; private set { if (SetProperty(ref _isBusy, value)) { RaisePropertyChanged(nameof(CanQuickInstall)); RaisePropertyChanged(nameof(IsIdle)); } } }
    public bool IsIdle => !IsBusy;
    public bool CanQuickInstall => !IsBusy && HasGame && HasRecommended && _game?.Status != CompatibilityStatus.Unsupported;

    private double _progressValue;
    public double ProgressValue { get => _progressValue; private set => SetProperty(ref _progressValue, value); }
    private string _progressText = "";
    public string ProgressText { get => _progressText; private set => SetProperty(ref _progressText, value); }

    public RelayCommand RefreshCommand { get; }
    public AsyncRelayCommand QuickInstallCommand { get; }
    public RelayCommand CustomInstallCommand { get; }
    public RelayCommand LaunchCommand { get; }
    public RelayCommand ManageCommand { get; }
    public AsyncRelayCommand RepairCommand { get; }
    public AsyncRelayCommand UninstallCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand ChangeGameCommand { get; }

    public DashboardViewModel(MainViewModel main)
    {
        _main = main;
        RefreshCommand = new RelayCommand(() => _ = ActivateAsync());
        QuickInstallCommand = new AsyncRelayCommand(QuickInstallAsync, () => CanQuickInstall);
        CustomInstallCommand = new RelayCommand(() => _main.Navigate("install"));
        LaunchCommand = new RelayCommand(Launch, () => HasGame);
        ManageCommand = new RelayCommand(() => _main.Navigate("profiles"));
        RepairCommand = new AsyncRelayCommand(RepairAsync, () => !IsBusy && HasGame && _manifest is not null);
        UninstallCommand = new AsyncRelayCommand(UninstallAsync, () => !IsBusy && HasGame && _manifest is not null);
        CancelCommand = new RelayCommand(() => _cts?.Cancel());
        ChangeGameCommand = new RelayCommand(() => _main.Navigate("settings"));
    }

    public async Task ActivateAsync()
    {
        await RefreshAsync();
    }

    private string? _recoveryNotice;
    private bool _recoveryPending;

    public async Task RefreshAsync()
    {
        try
        {
            await Task.Run(() =>
            {
                _hardware = _main.Engine.DetectHardware();
                var detection = _main.Engine.DetectGame();
                _game = detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported)
                        ?? detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental)
                        ?? detection.Installations.FirstOrDefault();
                // Recovery mode: roll back an interrupted transaction before showing the current state.
                _recoveryPending = false;
                _recoveryNotice = null;
                if (_game is not null && _main.Engine.Installer.HasPendingJournal(_game.InstallKey))
                {
                    var recovery = _main.Engine.Installer.RecoverInterrupted(_game);
                    _recoveryNotice = recovery.Message;
                    _recoveryPending = !recovery.Success;
                }
                _recommended = _main.Engine.RecommendedProfile(_hardware.SelectedGpu, _hardware.PrimaryDisplay);
                _manifest = _game is not null ? _main.Engine.CurrentManifest(_game) : null;
                _run = null;
                if (_game is not null && _manifest is not null)
                {
                    var active = _main.Engine.Profiles.Find(_manifest.ActiveProfileKey);
                    _run = _main.Engine.Installer.AnalyzeLogs(_game, active);
                }
            });
            if (_recoveryNotice is not null)
            {
                _main.SetStatus(_recoveryNotice);
            }
        }
        catch (Exception ex)
        {
            _main.Engine.Logger.Error("ui.dashboard", ex.Message);
        }
        RefreshLocalized();
    }

    public void RefreshLocalized()
    {
        var loc = _main.Loc;
        HasGame = _game is not null;
        HasRecommended = _recommended is not null;
        GameValue = _game is null ? loc["dashboard.notDetected"] : $"{Core.AppInfo.GameTitle} ({loc[UiFormat.StatusKey(_game.Status)]})";
        GamePathValue = _game?.RootPath ?? "-";
        GameVersionValue = _game is null ? "-" : $"{_game.GameVersion}{(string.IsNullOrEmpty(_game.BuildId) ? "" : " (build " + _game.BuildId + ")")}";
        PlatformValue = _game?.Platform.ToString() ?? "-";

        var gpu = _hardware?.SelectedGpu;
        GpuValue = gpu?.Name ?? loc["common.unknown"];
        VramValue = gpu is null ? "-" : $"{gpu.DedicatedVideoMemoryMb:0} MB";
        DriverValue = gpu is null ? "-" : $"{gpu.DriverVersionFriendly ?? gpu.DriverVersion ?? "-"} ({gpu.DriverVersion ?? "n/a"})";
        var d = _hardware?.PrimaryDisplay;
        DisplayValue = d is null ? "-" : $"{d.Width}x{d.Height} @ {d.RefreshRate} Hz";
        HardwareSourceValue = _hardware is null ? "-" : _hardware.DetectionSource;

        var profile = _manifest is not null ? _main.Engine.Profiles.Find(_manifest.ActiveProfileKey) : null;
        if (_manifest is null)
        {
            InstallStateValue = _recoveryPending ? "Recovery required: " + (_recoveryNotice ?? "") : loc["dashboard.notInstalled"];
            ActiveProfileValue = "-";
            BackupValue = loc["dashboard.backupMissing"];
            DependenciesValue = "-";
        }
        else
        {
            InstallStateValue = (_run is { State: RunState.RuntimeVerified } ? loc["dashboard.installedVerified"] : loc["dashboard.installed"]) + $" [{_manifest.Backend}]";
            ActiveProfileValue = profile is null ? _manifest.ActiveProfileKey : $"{profile.Code} — {profile.Name}";
            BackupValue = string.IsNullOrEmpty(_manifest.BackupId) ? loc["dashboard.backupMissing"] : _manifest.BackupId!;
            var resolution = _main.Engine.ResolveComponents(profile ?? new ProfileDefinition { Key = "", Name = "", Description = "", Backend = _manifest.Backend });
            var missing = resolution.Required
                .Where(c => c.AcquisitionMethod == AcquisitionMethod.OfficialDownload)
                .Where(c => !c.RequiredFiles.All(r => _game is not null && File.Exists(Path.Combine(_game.BinDirectory, r.Replace('/', '\\')))))
                .Select(c => c.Id).ToList();
            DependenciesValue = missing.Count == 0 ? loc["dashboard.depsOk"] : loc["dashboard.depsMissing"] + " (" + string.Join(", ", missing) + ")";
        }

        RecommendedValue = _recommended is null
            ? "-"
            : _recommended.Name + (_recommended.IsRecommended ? $" — {loc["profiles.recommended"]}" : "") + " · " + UiFormat.ResolutionLine(d, _recommended);
        var caps = HardwareSupport.Analyze(gpu);
        var tech = new List<string>();
        if (caps.DlssSuperResolution) tech.Add("NVIDIA DLSS Super Resolution");
        if (caps.Dlaa) tech.Add("DLAA");
        if (caps.TransformerModel) tech.Add("Transformer / CNN presets");
        if (caps.AmdNrCandidate) tech.Add("AMDNR + FSR 4");
        if (caps.NvidiaNeuralRendering) tech.Add("DLSS 5 NR (experimental)");
        tech.Add(loc["app.frameGenerationOff"]);
        if (gpu is not null && !caps.NvidiaNeuralRendering) tech.Add("NVIDIA DLSS 5 NR: " + loc["status.unsupported"]);
        TechnologiesValue = string.Join(" · ", tech);

        foreach (var name in new[] { nameof(GameValue), nameof(GamePathValue), nameof(GameVersionValue), nameof(PlatformValue), nameof(GpuValue), nameof(VramValue), nameof(DriverValue), nameof(DisplayValue), nameof(InstallStateValue), nameof(ActiveProfileValue), nameof(TechnologiesValue), nameof(BackupValue), nameof(DependenciesValue), nameof(RecommendedValue), nameof(HardwareSourceValue), nameof(HasGame), nameof(HasRecommended), nameof(CanQuickInstall), nameof(IsIdle) })
        {
            RaisePropertyChanged(name);
        }
        QuickInstallCommand.RaiseCanExecuteChanged();
        RepairCommand.RaiseCanExecuteChanged();
        UninstallCommand.RaiseCanExecuteChanged();
        LaunchCommand.RaiseCanExecuteChanged();
        Application.Current?.Dispatcher.BeginInvoke(() =>
        {
            System.Windows.Input.CommandManager.InvalidateRequerySuggested();
        });
    }

    private InstallOptions BuildOptions(ProfileDefinition profile, bool adopt, string? weightsDirectory = null)
    {
        var hardware = _hardware ?? _main.Engine.DetectHardware();
        return new InstallOptions
        {
            GameRoot = _game!.RootPath,
            ProfileKey = profile.Key,
            Backend = profile.Backend,
            AdoptExisting = adopt,
            HardwareOverride = hardware,
            DownloadsDirectory = _main.Engine.Settings.Current.DownloadsDirectory,
            Offline = _main.Engine.IsOfflineMode,
            UserWeightsDirectory = weightsDirectory,
        };
    }

    public void CancelActive() => _cts?.Cancel();

    private async Task<InstallResult> RunInstallAsync(ProfileDefinition profile, bool adopt, string? weightsDirectory = null)
    {
        IsBusy = true;
        RaisePropertyChanged(nameof(CanQuickInstall));
        _cts = new CancellationTokenSource();
        ProgressValue = 0;
        ProgressText = _main.Loc["wizard.install.body"];
        _main.SetStatus(_main.Loc["statusbar.busy"]);
        var progress = new Progress<ProgressReport>(p =>
        {
            if (p.Percent is >= 0) ProgressValue = Math.Clamp(p.Percent ?? 0, 0, 100);
            ProgressText = p.Message;
        });
        try
        {
            // Run the blocking parts (archive extraction, hashing, file copies) off the UI thread so progress and
            // cancellation stay responsive.
            var options = BuildOptions(profile, adopt, weightsDirectory);
            return await Task.Run(() => _main.Engine.Installer.InstallAsync(options, progress, _cts.Token));
        }
        finally
        {
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
            _main.SetStatus(_main.Loc["statusbar.ready"]);
        }
    }

    private async Task QuickInstallAsync()
    {
        if (_game is null || _recommended is null)
        {
            return;
        }
        var loc = _main.Loc;
        var profile = _recommended;
        string? weightsDirectory = null;

        // Preflight: never let the user discover a missing licensed model only at the last installation step.
        if (profile.RequiresNeuralModel)
        {
            var check = await Task.Run(() => _main.Engine.CheckWeightsInGame(_game, profile));
            if (!check.Valid)
            {
                var choice = DialogService.Choose(
                    loc["neural.preflight.title"],
                    string.Format(loc["neural.preflight.body"], profile.Name),
                    ("NeuralChoiceFsrOnly", loc["neural.preflight.fsrOnly"], false),
                    ("NeuralChoiceImport", loc["neural.preflight.import"], true),
                    ("NeuralChoiceCancel", loc["neural.preflight.cancel"], false));
                if (choice == "NeuralChoiceFsrOnly")
                {
                    var fsrOnly = _main.Engine.Profiles.Find(ProfileKeys.AmdFsrOnly);
                    if (fsrOnly is null)
                    {
                        return;
                    }
                    profile = fsrOnly;
                }
                else if (choice == "NeuralChoiceImport")
                {
                    var dialog = new OpenFolderDialog { Title = loc["neural.preflight.importTitle"] };
                    if (dialog.ShowDialog() != true)
                    {
                        return;
                    }
                    weightsDirectory = dialog.FolderName;
                    var folderCheck = await Task.Run(() => _main.Engine.CheckWeightsFolder(weightsDirectory));
                    if (!folderCheck.Valid)
                    {
                        MessageBox.Show(string.Format(loc["neural.preflight.importFailed"], UiFormat.FormatWeightsProblems(loc, folderCheck)), AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
                else
                {
                    return;
                }
            }
        }

        var confirm = DialogService.Choose(
            loc["dashboard.confirmInstallTitle"],
            string.Format(loc["dashboard.confirmQuickInstall"], profile.Name, _game.RootPath),
            ("ConfirmInstallYes", loc["wizard.step.install"], true),
            ("ConfirmInstallNo", loc["common.cancel"], false));
        if (confirm != "ConfirmInstallYes")
        {
            return;
        }

        var result = await RunInstallAsync(profile, adopt: false, weightsDirectory);
        if (!result.Success && result.ExitCode == ExitCodes.Conflict && result.Plan?.RequiresAdoption == true)
        {
            var adopt = DialogService.Choose(
                loc["dialog.conflict"],
                result.Message + "\n\n" + loc["dashboard.adoptPrompt"],
                ("AdoptExistingYes", loc["common.yes"], true),
                ("AdoptExistingNo", loc["common.no"], false));
            if (adopt == "AdoptExistingYes")
            {
                result = await RunInstallAsync(profile, adopt: true, weightsDirectory);
            }
        }
        await RefreshAsync();
        if (result.Success)
        {
            MessageBox.Show(loc["wizard.finish.success"] + "\n\n" + loc["wizard.finish.runtimeHint"], AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        else if (!result.Cancelled)
        {
            MessageBox.Show(result.Message, AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void Launch()
    {
        if (_game is null)
        {
            MessageBox.Show(_main.Loc["dialog.noGame"], Core.AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        try
        {
            var msg = _main.Engine.LaunchGame(_game);
            _main.SetStatus(msg);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, _main.Loc["dialog.error"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private async Task RepairAsync()
    {
        if (_game is null || _manifest is null) return;
        IsBusy = true;
        try
        {
            var result = await Task.Run(() => _main.Engine.Installer.RepairAsync(_game));
            await RefreshAsync();
            MessageBox.Show(result.Message, AppInfo.ProductName, MessageBoxButton.OK, result.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private async Task UninstallAsync()
    {
        if (_game is null || _manifest is null) return;
        var confirm = DialogService.Choose(
            _main.Loc["dialog.uninstallConfirmTitle"],
            _main.Loc["backup.confirmUninstall"],
            ("ConfirmUninstallYes", _main.Loc["backup.restoreOriginal"], true),
            ("ConfirmUninstallNo", _main.Loc["common.cancel"], false));
        if (confirm != "ConfirmUninstallYes")
        {
            return;
        }
        IsBusy = true;
        try
        {
            var result = await Task.Run(() => _main.Engine.Installer.UninstallAsync(_game));
            await RefreshAsync();
            MessageBox.Show(result.Message, AppInfo.ProductName, MessageBoxButton.OK, result.Success ? MessageBoxImage.Information : MessageBoxImage.Warning);
        }
        finally
        {
            IsBusy = false;
        }
    }
}
