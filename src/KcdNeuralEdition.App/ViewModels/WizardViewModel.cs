using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Configuration;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Infrastructure.Components;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class WizardStepItem : ObservableObject
{
    public required string Key { get; init; }
    public required string Title { get; init; }
    private bool _isCurrent;
    public bool IsCurrent { get => _isCurrent; set { if (SetProperty(ref _isCurrent, value)) RaisePropertyChanged(nameof(Marker)); } }
    private bool _isDone;
    public bool IsDone { get => _isDone; set { if (SetProperty(ref _isDone, value)) { RaisePropertyChanged(nameof(Marker)); RaisePropertyChanged(nameof(IsNotDone)); } } }
    public bool IsNotDone => !IsDone;
    public string Marker => IsDone ? "✓" : IsCurrent ? "●" : "○";
}

public sealed class ComponentLine
{
    public string Name { get; init; } = "";
    public string Version { get; init; } = "";
    public string Source { get; init; } = "";
    public string Size { get; init; } = "";
    public string Status { get; init; } = "";
}

public sealed class ProfileChoice
{
    public required ProfileDefinition Profile { get; init; }
    public required CompatibilityStatus Compatibility { get; init; }
    public required string Reason { get; init; }
    public required string VerificationText { get; init; }
    public string Display => $"{Profile.Code} — {Profile.Name}  [{VerificationText}]";
    public override string ToString() => Display;
}

public sealed class ChoiceOption
{
    public string Key { get; init; } = "";
    public string Label { get; init; } = "";
    public override string ToString() => Label;
}

public sealed class WizardViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private GameInstallation? _game;
    private HardwareSnapshot? _hardware;
    private CancellationTokenSource? _cts;

    public ObservableCollection<WizardStepItem> Steps { get; } = [];
    public ObservableCollection<ProfileChoice> ProfileChoices { get; } = [];
    public ObservableCollection<ComponentLine> ComponentLines { get; } = [];
    public ObservableCollection<string> VerificationLines { get; } = [];

    private string _currentKey = "welcome";
    public string CurrentKey => _currentKey;
    public bool IsFirstStep => Steps.Count > 0 && Steps[0].Key == _currentKey;
    private bool _isBusy;
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                RaisePropertyChanged(nameof(CanGoNext));
                RaisePropertyChanged(nameof(CanStartInstall));
                NextCommand?.RaiseCanExecuteChanged();
            }
        }
    }

    // Step visibility
    public bool IsWelcome => _currentKey == "welcome";
    public bool IsGame => _currentKey == "game";
    public bool IsHardware => _currentKey == "hardware";
    public bool IsRecommended => _currentKey == "recommended";
    public bool IsComponents => _currentKey == "components";
    public bool IsNeural => _currentKey == "neural";
    public bool IsLicense => _currentKey == "license";
    public bool IsSummary => _currentKey == "summary";
    public bool IsInstall => _currentKey == "install";
    public bool IsFinish => _currentKey == "finish";
    public bool ShowNavButtons => !IsInstall && !IsFinish;
    public bool ShowInstallButton => IsSummary;
    public bool ShowNextButton => ShowNavButtons && !IsSummary;

    // Data properties
    public string GameHeadline => _game is null ? "" : _main.Loc["wizard.game.found"];
    public string GameLine => _game is null ? _main.Loc["wizard.game.notFound"] : $"{_game.RootPath}\n{_game.GameVersion} · {_game.Platform} · {_main.Loc[UiFormat.StatusKey(_game.Status)]} — {_game.StatusReason}";
    public string HardwareLine
    {
        get
        {
            var g = _hardware?.SelectedGpu;
            var d = _hardware?.PrimaryDisplay;
            if (g is null) return _main.Loc["common.unknown"];
            var caps = HardwareSupport.Analyze(g);
            return $"{g.Name}\nPCI 0x{g.VendorId:x4}:0x{g.DeviceId:x4} · {g.DedicatedVideoMemoryMb:0} MB dedicated VRAM · driver {g.DriverVersionFriendly ?? g.DriverVersion ?? "n/a"} ({g.DriverVersion ?? "n/a"})\nDirectX feature levels: {string.Join(", ", g.FeatureLevels)}\nDisplay: {(d is null ? "-" : $"{d.Width}x{d.Height} @ {d.RefreshRate} Hz")}\nGeneration: {caps.GpuGeneration}\n{caps.Summary}";
        }
    }
    public string RecommendedLine
    {
        get
        {
            var p = SelectedProfile?.Profile;
            if (p is null) return "-";
            var loc = _main.Loc;
            var lines = new List<string>
            {
                $"{p.Code} — {p.Name}",
                p.Description,
                $"{loc["profiles.quality"]}: {p.RelativeQuality}/100 · {loc["profiles.load"]}: {p.RelativeLoad}/9 · {loc["profiles.verification"]}: {loc[UiFormat.VerificationKey(p.Verification)]}",
                $"{loc["profiles.resolution"]}: {UiFormat.ResolutionLine(_hardware?.PrimaryDisplay, p)}",
                $"{loc["profiles.upscaler"]}: {p.Upscaler}",
                $"{loc["profiles.frameGeneration"]}: {loc["profiles.frameGenerationOff"]}",
            };
            if (p.KnownLimitations.Count > 0)
            {
                lines.Add(loc["profiles.limitations"] + ":");
                lines.AddRange(p.KnownLimitations.Select(l => "• " + l));
            }
            return string.Join("\n", lines);
        }
    }

    private ProfileChoice? _selectedProfile;
    public ProfileChoice? SelectedProfile
    {
        get => _selectedProfile;
        set
        {
            if (SetProperty(ref _selectedProfile, value))
            {
                RebuildCandidateData(keepCurrentKey: true);
            }
        }
    }

    private bool _licenseAccepted;
    public bool LicenseAccepted { get => _licenseAccepted; set { if (SetProperty(ref _licenseAccepted, value)) { RaisePropertyChanged(nameof(CanGoNext)); NextCommand?.RaiseCanExecuteChanged(); } } }

    private string _weightsFolder = "";
    public string WeightsFolder { get => _weightsFolder; set => SetProperty(ref _weightsFolder, value); }
    private string _weightsStatus = "";
    public string WeightsStatus { get => _weightsStatus; set => SetProperty(ref _weightsStatus, value); }
    private bool _weightsVerified;
    public bool WeightsVerified
    {
        get => _weightsVerified;
        set
        {
            if (SetProperty(ref _weightsVerified, value))
            {
                RaisePropertyChanged(nameof(CanGoNext));
                RaisePropertyChanged(nameof(WeightsReady));
                NextCommand?.RaiseCanExecuteChanged();
            }
        }
    }
    private bool _existingWeightsVerified;
    public bool WeightsReady => WeightsVerified || _existingWeightsVerified;

    // Advanced (custom profile) options
    public IReadOnlyList<string> ModeOptions { get; } = ConfigGenerator.AllowedValues["Mode"];
    public IReadOnlyList<string> PresetOptions { get; } = ConfigGenerator.AllowedValues["Preset"];
    public ObservableCollection<ChoiceOption> PlacementOptions { get; } = [];
    private string _selectedMode = "Quality";
    public string SelectedMode { get => _selectedMode; set => SetProperty(ref _selectedMode, value); }
    private string _selectedPreset = "Transformer";
    public string SelectedPreset { get => _selectedPreset; set => SetProperty(ref _selectedPreset, value); }
    private string _customSharpness = "0";
    public string CustomSharpness { get => _customSharpness; set => SetProperty(ref _customSharpness, value); }
    private ChoiceOption? _selectedPlacement;
    public ChoiceOption? SelectedPlacement { get => _selectedPlacement; set => SetProperty(ref _selectedPlacement, value); }
    private bool _customFoveated;
    public bool CustomFoveated { get => _customFoveated; set => SetProperty(ref _customFoveated, value); }
    public bool IsCustomProfile => SelectedProfile?.Profile.IsCustom == true;
    public bool IsNvidiaCustom => IsCustomProfile && SelectedProfile!.Profile.Backend == GraphicsBackend.Nvidia;
    public bool IsAmdCustom => IsCustomProfile && SelectedProfile!.Profile.Backend == GraphicsBackend.Amd;
    public string CustomTitle => _main.Loc["wizard.custom.title"];
    public string CustomHint => _main.Loc["wizard.custom.hint"];
    public string CustomModeLabel => _main.Loc["wizard.custom.mode"];
    public string CustomPresetLabel => _main.Loc["wizard.custom.preset"];
    public string CustomSharpnessLabel => _main.Loc["wizard.custom.sharpness"];
    public string CustomPlacementLabel => _main.Loc["wizard.custom.placement"];
    public string CustomFoveatedLabel => _main.Loc["wizard.custom.foveated"];
    public string CustomNetworkNote => _main.Loc["wizard.custom.networkNote"];

    private double _progressValue;
    public double ProgressValue { get => _progressValue; set => SetProperty(ref _progressValue, value); }
    private string _progressText = "";
    public string ProgressText { get => _progressText; set => SetProperty(ref _progressText, value); }
    private string _installMessage = "";
    public string InstallMessage { get => _installMessage; set => SetProperty(ref _installMessage, value); }
    private bool _installFailed;
    public bool InstallFailed { get => _installFailed; set { if (SetProperty(ref _installFailed, value)) { RaisePropertyChanged(nameof(InstallSucceeded)); } } }
    public bool InstallSucceeded => !InstallFailed && IsFinish && !string.IsNullOrEmpty(InstallMessage);
    public bool CurrentProfileNeedsWeights => SelectedProfile?.Profile.RequiresNeuralModel == true;
    public bool CanGoNext => IsLicense ? LicenseAccepted : IsNeural ? WeightsReady : true;
    public bool CanStartInstall => !IsBusy && _game is not null && SelectedProfile is not null;

    public AsyncRelayCommand NextCommand { get; }
    public RelayCommand BackCommand { get; }
    public AsyncRelayCommand StartInstallCommand { get; }
    public RelayCommand CancelCommand { get; }
    public RelayCommand FinishCommand { get; }
    public AsyncRelayCommand ImportWeightsCommand { get; }
    public RelayCommand SkipNeuralCommand { get; }
    public RelayCommand BrowseGameCommand { get; }

    public WizardViewModel(MainViewModel main)
    {
        _main = main;
        NextCommand = new AsyncRelayCommand(NextAsync, () => CanGoNext && !IsBusy);
        BackCommand = new RelayCommand(Back, () => !IsFirstStep && !IsBusy && !IsInstall && !IsFinish);
        StartInstallCommand = new AsyncRelayCommand(StartInstallAsync, () => CanStartInstall);
        CancelCommand = new RelayCommand(() => _cts?.Cancel());
        FinishCommand = new RelayCommand(Finish);
        ImportWeightsCommand = new AsyncRelayCommand(ImportWeightsAsync, () => !IsBusy);
        SkipNeuralCommand = new RelayCommand(SkipNeural);
        BrowseGameCommand = new RelayCommand(BrowseGame);
    }

    public async Task ActivateAsync()
    {
        await LoadAsync();
    }

    private async Task LoadAsync()
    {
        await Task.Run(() =>
        {
            _hardware = _main.Engine.DetectHardware();
            var detection = _main.Engine.DetectGame();
            _game = detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported)
                    ?? detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental);
        });
        var compatible = _main.Engine.Profiles.Profiles
            .Where(p => p.IsInstallableProfile && p.Backend == ProfileRecommender.BackendFor(_hardware?.SelectedGpu))
            .Select(p =>
            {
                var status = HardwareSupport.CheckProfileCompatibility(_hardware?.SelectedGpu, p, out var reason);
                return new ProfileChoice { Profile = p, Compatibility = status, Reason = reason, VerificationText = _main.Loc[UiFormat.VerificationKey(p.Verification)] };
            })
            .Where(c => c.Compatibility != CompatibilityStatus.Unsupported)
            .ToList();
        ProfileChoices.Clear();
        foreach (var c in compatible) ProfileChoices.Add(c);
        var recommended = _main.Engine.RecommendedProfile(_hardware?.SelectedGpu, _hardware?.PrimaryDisplay);
        var manifest = _game is not null ? _main.Engine.CurrentManifest(_game) : null;
        var existing = manifest is not null ? compatible.FirstOrDefault(c => c.Profile.Key == manifest.ActiveProfileKey) : null;
        _selectedProfile = existing ?? compatible.FirstOrDefault(c => c.Profile.Key == recommended?.Key) ?? compatible.FirstOrDefault();
        RaisePropertyChanged(nameof(SelectedProfile));
        InstallMessage = "";
        InstallFailed = false;
        VerificationLines.Clear();
        _currentKey = "welcome";
        RebuildCandidateData(keepCurrentKey: false);
    }

    private void RebuildCandidateData(bool keepCurrentKey)
    {
        var loc = _main.Loc;
        var p = SelectedProfile?.Profile;
        InitializeCustomOptions(p);
        ComponentLines.Clear();
        if (p is not null)
        {
            var resolution = _main.Engine.ResolveComponents(p, _hardware?.SelectedGpu);
            foreach (var c in resolution.Required)
            {
                ComponentLines.Add(new ComponentLine
                {
                    Name = c.Name,
                    Version = c.Version,
                    Source = string.IsNullOrEmpty(c.DownloadUrl) ? c.ProjectUrl : c.DownloadUrl!,
                    Size = c.SizeBytes > 0 ? UiFormat.FormatBytes(c.SizeBytes) : "-",
                    Status = c.AcquisitionMethod == AcquisitionMethod.UserProvidedFile ? loc["wizard.step.neural"] : loc[UiFormat.VerificationKey(c.VerificationStatus)],
                });
            }
        }
        BuildSteps();
        if (!keepCurrentKey)
        {
            _currentKey = "welcome";
        }
        else if (!Steps.Any(s => s.Key == _currentKey))
        {
            _currentKey = "recommended";
        }
        RaiseStepProperties();
    }

    private void BuildSteps()
    {
        var loc = _main.Loc;
        var keys = new List<string> { "welcome", "game", "hardware", "recommended", "components" };
        if (CurrentProfileNeedsWeights) keys.Add("neural");
        keys.AddRange(["license", "summary", "install", "finish"]);
        Steps.Clear();
        var idx = 0;
        foreach (var key in keys)
        {
            Steps.Add(new WizardStepItem { Key = key, Title = loc[$"wizard.step.{key}"], IsCurrent = key == _currentKey });
            idx++;
        }
        UpdateStepMarkers();
    }

    private void UpdateStepMarkers()
    {
        var currentIndex = Steps.ToList().FindIndex(s => s.Key == _currentKey);
        for (var i = 0; i < Steps.Count; i++)
        {
            Steps[i].IsCurrent = Steps[i].Key == _currentKey;
            Steps[i].IsDone = i < currentIndex || IsFinish && i < Steps.Count - 1;
        }
    }

    private void GoTo(string key)
    {
        _currentKey = key;
        UpdateStepMarkers();
        RaiseStepProperties();
        if (key == "install" || key == "finish")
        {
        }
    }

    private void InitializeCustomOptions(ProfileDefinition? p)
    {
        PlacementOptions.Clear();
        PlacementOptions.Add(new ChoiceOption { Key = "pre", Label = _main.Loc["wizard.custom.placementBefore"] });
        PlacementOptions.Add(new ChoiceOption { Key = "post", Label = _main.Loc["wizard.custom.placementAfter"] });
        if (p is not null)
        {
            SelectedMode = p.Kcddlss.TryGetValue("Mode", out var m) ? m : "Quality";
            SelectedPreset = p.Kcddlss.TryGetValue("Preset", out var pr) ? pr : "Transformer";
            CustomSharpness = p.Kcddlss.TryGetValue("Sharpness", out var sh) ? sh : "0";
            var placement = p.Amdnr.TryGetValue("DlssNr.AmdPlacement", out var pl) ? pl : "pre";
            SelectedPlacement = PlacementOptions.FirstOrDefault(o => o.Key == placement) ?? PlacementOptions[0];
            CustomFoveated = p.Amdnr.TryGetValue("DlssNr.AmdFoveatedNr", out var fv) && string.Equals(fv, "true", StringComparison.OrdinalIgnoreCase);
        }
        foreach (var n in new[] { nameof(IsCustomProfile), nameof(IsNvidiaCustom), nameof(IsAmdCustom), nameof(SelectedMode), nameof(SelectedPreset), nameof(CustomSharpness), nameof(SelectedPlacement), nameof(CustomFoveated) })
        {
            RaisePropertyChanged(n);
        }
    }

    private async Task NextAsync()
    {
        var index = Steps.ToList().FindIndex(s => s.Key == _currentKey);
        if (index < 0 || index >= Steps.Count - 1)
        {
            return;
        }
        var nextKey = Steps[index + 1].Key;
        if (nextKey == "neural" && !WeightsVerified)
        {
            var profile = SelectedProfile?.Profile;
            if (_game is not null && profile is not null)
            {
                var check = await Task.Run(() => _main.Engine.CheckWeightsInGame(_game, profile));
                _existingWeightsVerified = check.Valid;
                WeightsStatus = check.Valid ? _main.Loc["wizard.neural.alreadyPresent"] : _main.Loc["wizard.neural.missing"];
                RaisePropertyChanged(nameof(WeightsReady));
                RaisePropertyChanged(nameof(CanGoNext));
            }
        }
        GoTo(nextKey);
    }

    private void Back()
    {
        var index = Steps.ToList().FindIndex(s => s.Key == _currentKey);
        if (index > 0)
        {
            GoTo(Steps[index - 1].Key);
        }
    }

    private void Finish()
    {
        _main.Navigate("dashboard");
    }

    public void RefreshLocalized()
    {
        InitializeCustomOptions(SelectedProfile?.Profile);
        BuildSteps();
        RaiseStepProperties();
        RaisePropertyChanged(nameof(GameLine));
        RaisePropertyChanged(nameof(GameHeadline));
        RaisePropertyChanged(nameof(HardwareLine));
        RaisePropertyChanged(nameof(RecommendedLine));
        foreach (var n in new[] { nameof(CustomTitle), nameof(CustomHint), nameof(CustomModeLabel), nameof(CustomPresetLabel), nameof(CustomSharpnessLabel), nameof(CustomPlacementLabel), nameof(CustomFoveatedLabel), nameof(CustomNetworkNote) })
        {
            RaisePropertyChanged(n);
        }
    }

    private void RaiseStepProperties()
    {
        NextCommand?.RaiseCanExecuteChanged();
        StartInstallCommand?.RaiseCanExecuteChanged();
        foreach (var name in new[]
                 {
                     nameof(CurrentKey), nameof(IsWelcome), nameof(IsGame), nameof(IsHardware), nameof(IsRecommended), nameof(IsComponents),
                     nameof(IsNeural), nameof(IsLicense), nameof(IsSummary), nameof(IsInstall), nameof(IsFinish), nameof(IsFirstStep),
                     nameof(ShowNavButtons), nameof(ShowInstallButton), nameof(ShowNextButton), nameof(CanGoNext), nameof(CanStartInstall), nameof(IsBusy), nameof(GameLine),
                     nameof(GameHeadline), nameof(HardwareLine), nameof(RecommendedLine), nameof(CurrentProfileNeedsWeights), nameof(InstallSucceeded),
                     nameof(IsCustomProfile), nameof(IsNvidiaCustom), nameof(IsAmdCustom), nameof(WeightsReady), nameof(WeightsStatus),
                 })
        {
            RaisePropertyChanged(name);
        }
    }

    private async Task ImportWeightsAsync()
    {
        var dialog = new OpenFolderDialog { Title = _main.Loc["wizard.neural.import"] };
        if (dialog.ShowDialog() != true)
        {
            return;
        }
        WeightsFolder = dialog.FolderName;
        await Task.Run(() => ValidateWeightsFolder(WeightsFolder));
    }

    public bool ValidateWeightsFolder(string folder)
    {
        var artifact = _main.Engine.Components.GetUserArtifact("mochi-model-weights");
        if (artifact is null || !Directory.Exists(folder))
        {
            WeightsStatus = _main.Loc["wizard.neural.folderNotFound"];
            WeightsVerified = false;
            return false;
        }
        var check = _main.Engine.CheckWeightsFolder(folder);
        var lines = new List<string>();
        foreach (var f in artifact.Files)
        {
            var name = Path.GetFileName(f.Destination);
            if (check.MissingFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                lines.Add($"✗ {name}: {_main.Loc["wizard.neural.missingShort"]}");
            }
            else if (check.MismatchedFiles.Contains(name, StringComparer.OrdinalIgnoreCase))
            {
                lines.Add($"✗ {name}: {_main.Loc["wizard.neural.mismatch"]}");
            }
            else
            {
                lines.Add($"✓ {name}: {_main.Loc["wizard.neural.verified"]}");
            }
        }
        WeightsVerified = check.Valid;
        WeightsStatus = string.Join("\n", lines);
        return check.Valid;
    }

    private void SkipNeural()
    {
        var fsrOnly = ProfileChoices.FirstOrDefault(c => c.Profile.Key == ProfileKeys.AmdFsrOnly);
        if (fsrOnly is not null)
        {
            SelectedProfile = fsrOnly;
            GoTo("license");
        }
    }

    private void BrowseGame()
    {
        var dialog = new OpenFolderDialog { Title = _main.Loc["settings.game"] };
        if (dialog.ShowDialog() != true)
        {
            return;
        }
        var resolved = _main.Engine.Detector.ResolveManualPath(dialog.FolderName);
        if (resolved is null)
        {
            MessageBox.Show(_main.Loc["wizard.game.notFound"], AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        _game = resolved;
        _existingWeightsVerified = false;
        _main.Engine.Settings.Update(s => s.GamePath = resolved.RootPath);
        RaisePropertyChanged(nameof(GameLine));
        RaisePropertyChanged(nameof(GameHeadline));
        RaisePropertyChanged(nameof(CanStartInstall));
    }

    public void CancelActive() => _cts?.Cancel();

    private Dictionary<string, string>? BuildCustomSettings(ProfileDefinition profile)
    {
        if (!profile.IsCustom)
        {
            return null;
        }
        var settings = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        if (profile.Backend == GraphicsBackend.Nvidia)
        {
            settings["Mode"] = SelectedMode;
            settings["Preset"] = SelectedPreset;
            settings["Sharpness"] = CustomSharpness;
            ConfigGenerator.EffectiveKcddlssSettings(profile, settings);
        }
        else if (profile.Backend == GraphicsBackend.Amd)
        {
            settings["Mode"] = SelectedMode;
            settings["DlssNr.AmdPlacement"] = SelectedPlacement?.Key ?? "pre";
            settings["DlssNr.AmdFoveatedNr"] = CustomFoveated ? "true" : "false";
            // Validate KCDDLSS keys and AMDNR keys exactly as the installer will.
            var kcd = settings.Where(kv => !kv.Key.Contains('.')).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
            var amd = settings.Where(kv => kv.Key.Contains('.')).ToDictionary(kv => kv.Key, kv => kv.Value, StringComparer.OrdinalIgnoreCase);
            ConfigGenerator.EffectiveKcddlssSettings(profile, kcd);
            ConfigGenerator.EffectiveAmdnrSettings(profile, amd);
        }
        return settings;
    }

    private async Task StartInstallAsync()
    {
        var choice = SelectedProfile;
        if (choice is null || _game is null)
        {
            return;
        }
        if (!IsSummary)
        {
            return;
        }
        Dictionary<string, string>? customSettings;
        try
        {
            customSettings = BuildCustomSettings(choice.Profile);
        }
        catch (InvalidOperationException ex)
        {
            MessageBox.Show(string.Format(_main.Loc["wizard.custom.invalid"], ex.Message), AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }
        var confirm = DialogService.Choose(
            _main.Loc["wizard.install.confirmTitle"],
            string.Format(_main.Loc["wizard.confirmInstall"], choice.Profile.Name, choice.Profile.Backend, _game.RootPath),
            ("ConfirmWizardInstallYes", _main.Loc["wizard.step.install"], true),
            ("ConfirmWizardInstallNo", _main.Loc["common.cancel"], false));
        if (confirm != "ConfirmWizardInstallYes")
        {
            return;
        }
        GoTo("install");
        IsBusy = true;
        _cts = new CancellationTokenSource();
        ProgressValue = 0;
        ProgressText = _main.Loc["wizard.install.body"];
        VerificationLines.Clear();
        _main.SetStatus(_main.Loc["statusbar.busy"]);
        var progress = new Progress<ProgressReport>(pr =>
        {
            if (pr.Percent is >= 0) ProgressValue = Math.Clamp(pr.Percent ?? 0, 0, 100);
            ProgressText = pr.Message;
        });
        var options = new InstallOptions
        {
            GameRoot = _game.RootPath,
            ProfileKey = choice.Profile.Key,
            Backend = choice.Profile.Backend,
            AdoptExisting = true,
            HardwareOverride = _hardware,
            DownloadsDirectory = _main.Engine.Settings.Current.DownloadsDirectory,
            Offline = _main.Engine.IsOfflineMode,
            UserWeightsDirectory = string.IsNullOrWhiteSpace(WeightsFolder) ? null : WeightsFolder,
            CustomSettings = customSettings,
        };
        InstallResult result;
        try
        {
            result = await Task.Run(() => _main.Engine.Installer.InstallAsync(options, progress, _cts.Token));
        }
        finally
        {
            IsBusy = false;
            _cts.Dispose();
            _cts = null;
            _main.SetStatus(_main.Loc["statusbar.ready"]);
        }
        InstallFailed = !result.Success;
        InstallMessage = result.Success ? _main.Loc["wizard.finish.success"] + " " + result.Message : result.Message;
        if (result.Success)
        {
            ProgressValue = 100;
            VerificationLines.Add($"✓ {result.Message}");
            if (_game is not null)
            {
                var gameForVerify = _game;
                var verify = await Task.Run(() => _main.Engine.Installer.VerifyAsync(gameForVerify));
                foreach (var passed in verify.Passed) VerificationLines.Add("✓ " + passed.Message);
                foreach (var issue in verify.Issues) VerificationLines.Add("✗ " + issue.Message);
            }
        }
        else
        {
            VerificationLines.Add("✗ " + result.Message);
            foreach (var err in result.Errors.Take(5)) VerificationLines.Add("  " + err);
            if (result.RolledBack) VerificationLines.Add("↩ " + _main.Loc["wizard.finish.rolledBack"]);
        }
        GoTo("finish");
        if (_main.Engine.CurrentManifest(_game) is not null || result.Success)
        {
            _main.DashboardRefreshRequested();
        }
    }
}
