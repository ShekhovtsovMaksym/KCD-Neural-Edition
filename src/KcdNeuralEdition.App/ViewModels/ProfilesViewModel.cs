using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class ProfileRow : ObservableObject
{
    public required ProfileDefinition Profile { get; init; }
    public required CompatibilityStatus Compatibility { get; init; }
    public required string Reason { get; init; }
    public bool IsActive { get; init; }
    public bool IsRecommended { get; init; }
    public string CompatibilityKey => UiFormat.StatusKey(Compatibility);
    public string Title => $"{Profile.Code} — {Profile.Name}";
    public string Subtitle => $"{Profile.Upscaler} · {Profile.NeuralRendering}";
    public string Badges { get; init; } = "";
    public string CompatibilityText { get; init; } = "";
    public string RenderLine { get; init; } = "";
    public override string ToString() => Title;
}

public sealed class ProfilesViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private HardwareSnapshot? _hardware;
    private GameInstallation? _game;
    private InstallManifest? _manifest;

    public ObservableCollection<ProfileRow> Profiles { get; } = [];

    private ProfileRow? _selected;
    public ProfileRow? SelectedProfile
    {
        get => _selected;
        set { if (SetProperty(ref _selected, value)) RaiseDetails(); }
    }

    private string _applyMessage = "";
    public string ApplyMessage { get => _applyMessage; set => SetProperty(ref _applyMessage, value); }
    private bool _isBusy;
    public bool IsBusy { get => _isBusy; set { if (SetProperty(ref _isBusy, value)) RaisePropertyChanged(nameof(CanApply)); } }
    public bool CanApply => !IsBusy && SelectedProfile is not null && SelectedProfile.Compatibility != CompatibilityStatus.Unsupported && _game is not null;

    public string DetailTitle => SelectedProfile?.Title ?? "";
    public string DetailDescription => SelectedProfile?.Profile.Description ?? "";
    public string DetailCompatibility => SelectedProfile is null ? "" : $"{_main.Loc[UiFormat.StatusKey(SelectedProfile.Compatibility)]} — {SelectedProfile.Reason}";
    public string DetailResolution
    {
        get
        {
            if (SelectedProfile is null) return "";
            var p = SelectedProfile.Profile;
            var loc = _main.Loc;
            var d = _hardware?.PrimaryDisplay;
            var lines = new List<string>
            {
                $"{loc["profiles.outputResolution"]}: {(d is null ? "-" : $"{d.Width}x{d.Height}")}",
                $"{loc["profiles.renderResolution"]}: {UiFormat.ResolutionLine(d, p)}",
                $"{loc["profiles.upscaler"]}: {p.Upscaler}",
                $"{loc["profiles.neuralRendering"]}: {p.NeuralRendering}",
                $"{loc["profiles.frameGeneration"]}: {loc["profiles.frameGenerationOff"]}",
            };
            if (p.Backend == GraphicsBackend.Nvidia)
            {
                lines.Add($"{loc["profiles.neuralResolution"]}: {loc["common.notAvailable"]}");
                lines.Add($"{loc["profiles.actualNetwork"]}: {loc["common.notAvailable"]}");
                lines.Add($"{loc["profiles.neuralRuntime"]}: {loc["common.notAvailable"]}");
            }
            else if (p.RequiresNeuralModel)
            {
                lines.Add($"{loc["profiles.neuralResolution"]}: {loc["profiles.nrConfigNote"]}");
                lines.Add($"{loc["profiles.actualNetwork"]}: {loc["profiles.nrNetworkNote"]}");
                lines.Add($"{loc["profiles.neuralRuntime"]}: {loc["profiles.nrRuntimeNote"]}");
            }
            return string.Join("\n", lines);
        }
    }
    public string DetailMeta
    {
        get
        {
            if (SelectedProfile is null) return "";
            var p = SelectedProfile.Profile;
            var loc = _main.Loc;
            return $"{loc["profiles.quality"]}: {p.RelativeQuality}/100\n{loc["profiles.load"]}: {p.RelativeLoad}/9\n{loc["profiles.restart"]}: {(p.RequiresRestart ? loc["common.yes"] : loc["common.no"])}\n{loc["profiles.verification"]}: {loc[UiFormat.VerificationKey(p.Verification)]}";
        }
    }
    public string DetailComponents
    {
        get
        {
            if (SelectedProfile is null) return "";
            var res = _main.Engine.ResolveComponents(SelectedProfile.Profile, _hardware?.SelectedGpu);
            return string.Join("\n", res.Required.Select(c => $"• {c.Name} {c.Version} ({c.AcquisitionMethod})"));
        }
    }
    public string DetailLimitations => SelectedProfile is null ? "" : string.Join("\n", SelectedProfile.Profile.KnownLimitations.Select(l => "• " + l));
    public string DetailChanges
    {
        get
        {
            if (SelectedProfile is null || !SelectedProfile.Profile.IsCustom)
            {
                return "";
            }
            var loc = _main.Loc;
            var user = _main.Engine.UserProfiles.LoadAll().FirstOrDefault(u => string.Equals(u.Key, SelectedProfile.Profile.Key, StringComparison.OrdinalIgnoreCase));
            if (user is null)
            {
                return "";
            }
            var changes = _main.Engine.UserProfiles.PreviewChanges(user);
            return loc["profiles.changes"] + "\n" + (changes.Count == 0 ? loc["profiles.changesNone"] : string.Join("\n", changes.Select(c => "• " + c)));
        }
    }
    public bool IsCustomSelected => SelectedProfile?.Profile.IsCustom == true;

    public AsyncRelayCommand ApplyCommand { get; }
    public RelayCommand RefreshCommand { get; }
    public RelayCommand SaveCustomCommand { get; }
    public AsyncRelayCommand DuplicateCommand { get; }
    public AsyncRelayCommand RenameCommand { get; }
    public AsyncRelayCommand DeleteCommand { get; }
    public AsyncRelayCommand ResetCommand { get; }
    public RelayCommand ExportCommand { get; }
    public AsyncRelayCommand ImportCommand { get; }

    public ProfilesViewModel(MainViewModel main)
    {
        _main = main;
        ApplyCommand = new AsyncRelayCommand(ApplyAsync, () => CanApply);
        RefreshCommand = new RelayCommand(() => _ = ActivateAsync());
        SaveCustomCommand = new RelayCommand(() => _ = SaveCustomAsync(), () => SelectedProfile is not null && !SelectedProfile.Profile.IsCustom && !IsBusy);
        DuplicateCommand = new AsyncRelayCommand(DuplicateAsync, () => SelectedProfile is not null && !IsBusy);
        RenameCommand = new AsyncRelayCommand(RenameAsync, () => IsCustomSelected && !IsBusy);
        DeleteCommand = new AsyncRelayCommand(DeleteAsync, () => IsCustomSelected && !IsBusy);
        ResetCommand = new AsyncRelayCommand(ResetAsync, () => IsCustomSelected && !IsBusy);
        ExportCommand = new RelayCommand(Export, () => IsCustomSelected && !IsBusy);
        ImportCommand = new AsyncRelayCommand(ImportAsync, () => !IsBusy);
    }

    public async Task ActivateAsync()
    {
        await Task.Run(() =>
        {
            _hardware = _main.Engine.DetectHardware();
            var detection = _main.Engine.DetectGame();
            _game = detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported) ?? detection.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental);
            _manifest = _game is not null ? _main.Engine.CurrentManifest(_game) : null;
        });
        RefreshLocalized();
        ApplyMessage = _savedMessage ?? "";
        _savedMessage = null;
    }

    public void RefreshLocalized()
    {
        var previousKey = SelectedProfile?.Profile.Key;
        if (_selectKeyAfterRefresh is not null)
        {
            previousKey = _selectKeyAfterRefresh;
            _selectKeyAfterRefresh = null;
        }
        Profiles.Clear();
        var display = _hardware?.PrimaryDisplay;
        var recommended = _main.Engine.RecommendedProfile(_hardware?.SelectedGpu, display);
        var list = _main.Engine.Profiles.Profiles.Where(p => p.Backend == ProfileRecommender.BackendFor(_hardware?.SelectedGpu)).ToList();
        var loc = _main.Loc;
        foreach (var p in list)
        {
            var compat = HardwareSupport.CheckProfileCompatibility(_hardware?.SelectedGpu, p, out var reason);
            var isActive = _manifest?.ActiveProfileKey == p.Key;
            var isRecommended = recommended?.Key == p.Key;
            var badges = new List<string>();
            if (isActive) badges.Add("● " + loc["profiles.badgeActive"]);
            if (isRecommended) badges.Add("★ " + loc["profiles.badgeRecommended"]);
            badges.Add(loc[UiFormat.VerificationKey(p.Verification)]);
            Profiles.Add(new ProfileRow
            {
                Profile = p,
                Compatibility = compat,
                Reason = reason,
                IsActive = isActive,
                IsRecommended = isRecommended,
                Badges = string.Join("  ·  ", badges),
                CompatibilityText = loc[UiFormat.StatusKey(compat)],
                RenderLine = UiFormat.ResolutionLine(display, p),
            });
        }
        SelectedProfile = Profiles.FirstOrDefault(r => r.Profile.Key == previousKey)
                          ?? Profiles.FirstOrDefault(r => r.IsActive)
                          ?? Profiles.FirstOrDefault(r => r.IsRecommended)
                          ?? Profiles.FirstOrDefault();
        RaiseDetails();
    }

    private void RaiseDetails()
    {
        foreach (var n in new[] { nameof(DetailTitle), nameof(DetailDescription), nameof(DetailCompatibility), nameof(DetailResolution), nameof(DetailMeta), nameof(DetailComponents), nameof(DetailLimitations), nameof(DetailChanges), nameof(IsCustomSelected), nameof(CanApply) })
        {
            RaisePropertyChanged(n);
        }
        RaiseCommands();
    }

    private string? _selectKeyAfterRefresh;
    private string? _savedMessage;

    private void RaiseCommands()
    {
        ApplyCommand.RaiseCanExecuteChanged();
        SaveCustomCommand.RaiseCanExecuteChanged();
        DuplicateCommand.RaiseCanExecuteChanged();
        RenameCommand.RaiseCanExecuteChanged();
        DeleteCommand.RaiseCanExecuteChanged();
        ResetCommand.RaiseCanExecuteChanged();
        ExportCommand.RaiseCanExecuteChanged();
        ImportCommand.RaiseCanExecuteChanged();
    }

    private async Task ReloadProfilesAsync(string? selectKey, string? message)
    {
        _main.Engine.ReloadProfiles();
        _selectKeyAfterRefresh = selectKey;
        _savedMessage = message;
        await ActivateAsync();
    }

    private static string NewProfileDescription(MainViewModel main, ProfileDefinition baseProfile)
        => string.Format(main.Loc["profiles.customDesc"], baseProfile.Code, baseProfile.Name);

    private async Task SaveCustomAsync()
    {
        if (SelectedProfile is null) return;
        var baseProfile = SelectedProfile.Profile;
        if (baseProfile.IsCustom) return;
        var name = DialogService.Prompt(_main.Loc["profiles.promptSaveTitle"], _main.Loc["profiles.promptName"], baseProfile.Name + " custom", _main.Loc["common.ok"], _main.Loc["common.cancel"]);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            var created = _main.Engine.UserProfiles.CreateFromBase(baseProfile.Key, name, NewProfileDescription(_main, baseProfile));
            await ReloadProfilesAsync(created.Key, string.Empty);
        }
        catch (InvalidOperationException ex)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private async Task DuplicateAsync()
    {
        if (SelectedProfile is null) return;
        var source = SelectedProfile.Profile;
        var name = DialogService.Prompt(_main.Loc["profiles.duplicate"], _main.Loc["profiles.promptDuplicate"], source.Name + " copy", _main.Loc["common.ok"], _main.Loc["common.cancel"]);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            UserProfileDefinition created;
            if (source.IsCustom)
            {
                created = _main.Engine.UserProfiles.Duplicate(source.Key, name);
            }
            else
            {
                var embeddedBase = _main.Engine.Profiles.Find(source.Key) ?? source;
                created = _main.Engine.UserProfiles.CreateFromBase(embeddedBase.Key, name, NewProfileDescription(_main, embeddedBase));
            }
            await ReloadProfilesAsync(created.Key, string.Empty);
        }
        catch (InvalidOperationException ex)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private async Task RenameAsync()
    {
        if (SelectedProfile is null || !SelectedProfile.Profile.IsCustom) return;
        var key = SelectedProfile.Profile.Key;
        var name = DialogService.Prompt(_main.Loc["profiles.rename"], _main.Loc["profiles.promptName"], SelectedProfile.Profile.Name, _main.Loc["common.ok"], _main.Loc["common.cancel"]);
        if (string.IsNullOrWhiteSpace(name)) return;
        try
        {
            _main.Engine.UserProfiles.Rename(key, name);
            await ReloadProfilesAsync(key, string.Empty);
        }
        catch (InvalidOperationException ex)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private async Task DeleteAsync()
    {
        if (SelectedProfile is null || !SelectedProfile.Profile.IsCustom) return;
        var profile = SelectedProfile.Profile;
        var confirm = DialogService.Choose(
            _main.Loc["profiles.confirmDeleteTitle"],
            string.Format(_main.Loc["profiles.confirmDelete"], profile.Name),
            ("ConfirmProfileDeleteYes", _main.Loc["profiles.delete"], false),
            ("ConfirmProfileDeleteNo", _main.Loc["common.cancel"], true));
        if (confirm != "ConfirmProfileDeleteYes") return;
        try
        {
            _main.Engine.UserProfiles.Delete(profile.Key);
            await ReloadProfilesAsync(null, string.Empty);
        }
        catch (InvalidOperationException ex)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private async Task ResetAsync()
    {
        if (SelectedProfile is null || !SelectedProfile.Profile.IsCustom) return;
        var profile = SelectedProfile.Profile;
        var confirm = DialogService.Choose(
            _main.Loc["profiles.reset"],
            string.Format(_main.Loc["profiles.confirmReset"], profile.Name),
            ("ConfirmProfileResetYes", _main.Loc["profiles.reset"], false),
            ("ConfirmProfileResetNo", _main.Loc["common.cancel"], true));
        if (confirm != "ConfirmProfileResetYes") return;
        try
        {
            _main.Engine.UserProfiles.Reset(profile.Key);
            await ReloadProfilesAsync(profile.Key, string.Empty);
        }
        catch (InvalidOperationException ex)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private void Export()
    {
        if (SelectedProfile is null || !SelectedProfile.Profile.IsCustom) return;
        var dialog = new SaveFileDialog
        {
            Title = _main.Loc["profiles.export"],
            Filter = "JSON profile (*.json)|*.json",
            FileName = SelectedProfile.Profile.Key + ".json",
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            File.WriteAllText(dialog.FileName, _main.Engine.UserProfiles.Export(SelectedProfile.Profile.Key));
            ApplyMessage = string.Format(_main.Loc["profiles.exported"], dialog.FileName);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.applyFailed"], ex.Message);
        }
    }

    private async Task ImportAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = _main.Loc["profiles.import"],
            Filter = "JSON profile (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var json = File.ReadAllText(dialog.FileName);
            var imported = _main.Engine.UserProfiles.Import(json);
            await ReloadProfilesAsync(imported.Key, string.Format(_main.Loc["profiles.imported"], imported.Name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException)
        {
            ApplyMessage = string.Format(_main.Loc["profiles.importFailed"], ex.Message);
        }
    }

    private async Task ApplyAsync()
    {
        if (SelectedProfile is null || _game is null || _hardware is null)
        {
            return;
        }
        var loc = _main.Loc;
        var profile = SelectedProfile.Profile;
        string? weightsDirectory = null;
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
                    if (fsrOnly is null) return;
                    profile = fsrOnly;
                }
                else if (choice == "NeuralChoiceImport")
                {
                    var dialog = new OpenFolderDialog { Title = loc["neural.preflight.importTitle"] };
                    if (dialog.ShowDialog() != true) return;
                    weightsDirectory = dialog.FolderName;
                    var folderCheck = await Task.Run(() => _main.Engine.CheckWeightsFolder(weightsDirectory));
                    if (!folderCheck.Valid)
                    {
                        MessageBox.Show(string.Format(loc["neural.preflight.importFailed"], UiFormat.FormatWeightsProblems(loc, folderCheck)), Core.AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                        return;
                    }
                }
                else
                {
                    return;
                }
            }
        }
        IsBusy = true;
        ApplyMessage = loc["statusbar.busy"];
        var options = new InstallOptions
        {
            GameRoot = _game.RootPath,
            ProfileKey = profile.Key,
            Backend = profile.Backend,
            AdoptExisting = true,
            HardwareOverride = _hardware,
            DownloadsDirectory = _main.Engine.Settings.Current.DownloadsDirectory,
            Offline = _main.Engine.IsOfflineMode,
            UserWeightsDirectory = weightsDirectory,
        };
        InstallResult result;
        try
        {
            result = await Task.Run(() => _main.Engine.Installer.InstallAsync(options));
        }
        finally
        {
            IsBusy = false;
        }
        _savedMessage = result.Success
            ? string.Format(loc["profiles.applySuccess"], profile.Name)
            : string.Format(loc["profiles.applyFailed"], result.Message);
        await ActivateAsync();
    }
}
