using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Updates;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class LanguageChoice
{
    public required string Code { get; init; }
    public required string DisplayName { get; init; }
    public override string ToString() => DisplayName;
}

public sealed class GpuChoice
{
    public required GpuInfo Gpu { get; init; }
    public string Display => $"{Gpu.Name} — {Gpu.DedicatedVideoMemoryMb:0} MB, PCI 0x{Gpu.VendorId:x4}:0x{Gpu.DeviceId:x4}{(Gpu.IsSoftware ? " (software)" : Gpu.IsIntegrated ? " (integrated)" : "")}";
    public override string ToString() => Display;
}

public sealed class UpdateRow
{
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
    public string SkipToken { get; init; } = "";
}

public sealed class SettingsViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private bool _loading;

    public ObservableCollection<LanguageChoice> Languages { get; } =
    [
        new() { Code = "en", DisplayName = "English" },
        new() { Code = "ru", DisplayName = "Русский" },
        new() { Code = "fr", DisplayName = "Français" },
    ];
    public ObservableCollection<GpuChoice> GpuChoices { get; } = [];
    public ObservableCollection<UpdateRow> UpdateItems { get; } = [];

    private LanguageChoice? _selectedLanguage;
    public LanguageChoice? SelectedLanguage
    {
        get => _selectedLanguage;
        set
        {
            if (SetProperty(ref _selectedLanguage, value) && value is not null && !_loading)
            {
                _main.Loc.SetCulture(value.Code);
                _main.Engine.Settings.Update(s => s.Language = value.Code);
            }
        }
    }

    private string _gamePath = "";
    public string GamePath { get => _gamePath; set => SetProperty(ref _gamePath, value); }

    private GpuChoice? _selectedGpu;
    public GpuChoice? SelectedGpu
    {
        get => _selectedGpu;
        set
        {
            if (SetProperty(ref _selectedGpu, value) && value is not null && !_loading)
            {
                var luid = value.Gpu.AdapterLuid.ToString();
                _main.Engine.Settings.Update(s => s.SelectedAdapterLuid = luid);
            }
        }
    }

    private string _downloadsDirectory = "";
    public string DownloadsDirectory { get => _downloadsDirectory; set => SetProperty(ref _downloadsDirectory, value); }

    private bool _keepLogs;
    public bool KeepLogs { get => _keepLogs; set => SetProperty(ref _keepLogs, value); }

    private bool _advancedMode;
    public bool AdvancedMode { get => _advancedMode; set => SetProperty(ref _advancedMode, value); }

    private bool _offlineMode;
    public bool OfflineMode { get => _offlineMode; set => SetProperty(ref _offlineMode, value); }

    private string _updateFeed = "";
    public string UpdateFeed { get => _updateFeed; set => SetProperty(ref _updateFeed, value); }

    private string _updateStatus = "";
    public string UpdateStatus { get => _updateStatus; set => SetProperty(ref _updateStatus, value); }

    private string _message = "";
    public string Message { get => _message; set => SetProperty(ref _message, value); }

    public string DataDirectory => _main.Engine.Paths.DataRoot;
    public string VersionLine => $"{AppInfo.ProductName} {AppInfo.Version}";
    public string Subtitle => _main.Loc["settings.subtitle"];
    public string GameHint => _main.Loc["settings.gameHint"];
    public string GpuHint => _main.Loc["settings.gpuHint"];
    public string CacheHint => _main.Loc["settings.cacheHint"];
    public string AdvancedHint => _main.Loc["settings.advancedHint"];
    public string UpdateFeedHint => _main.Loc["settings.updateFeedHint"];

    public RelayCommand BrowseGameCommand { get; }
    public AsyncRelayCommand DetectGameCommand { get; }
    public AsyncRelayCommand ClearCacheCommand { get; }
    public RelayCommand BrowseDownloadsCommand { get; }
    public RelayCommand SaveCommand { get; }
    public AsyncRelayCommand CheckUpdatesCommand { get; }
    public RelayCommand SkipUpdateCommand { get; }

    public SettingsViewModel(MainViewModel main)
    {
        _main = main;
        BrowseGameCommand = new RelayCommand(BrowseGame);
        DetectGameCommand = new AsyncRelayCommand(DetectGameAsync);
        ClearCacheCommand = new AsyncRelayCommand(ClearCacheAsync);
        BrowseDownloadsCommand = new RelayCommand(BrowseDownloads);
        SaveCommand = new RelayCommand(Save);
        CheckUpdatesCommand = new AsyncRelayCommand(CheckUpdatesAsync);
        SkipUpdateCommand = new RelayCommand(p => SkipUpdate(p?.ToString()));
    }

    public async Task ActivateAsync()
    {
        LoadFromSettings();
        await Task.CompletedTask;
    }

    private void LoadFromSettings()
    {
        _loading = true;
        var s = _main.Engine.Settings.Current;
        SelectedLanguage = Languages.FirstOrDefault(l => l.Code == _main.Loc.Culture) ?? Languages[0];
        GamePath = s.GamePath ?? "";
        DownloadsDirectory = string.IsNullOrWhiteSpace(s.DownloadsDirectory) ? _main.Engine.Paths.DownloadsDirectory : s.DownloadsDirectory!;
        KeepLogs = s.KeepDetailedLogs;
        AdvancedMode = s.AdvancedMode;
        OfflineMode = s.OfflineMode;
        UpdateFeed = s.UpdateFeed ?? "";
        GpuChoices.Clear();
        var hw = _main.Engine.DetectHardware();
        foreach (var g in hw.Gpus)
        {
            GpuChoices.Add(new GpuChoice { Gpu = g });
        }
        SelectedGpu = GpuChoices.FirstOrDefault(c => hw.SelectedGpu is not null && c.Gpu.AdapterLuid == hw.SelectedGpu.AdapterLuid);
        _loading = false;
    }

    public void RefreshLocalized()
    {
        foreach (var n in new[] { nameof(Subtitle), nameof(GameHint), nameof(GpuHint), nameof(CacheHint), nameof(AdvancedHint), nameof(UpdateFeedHint), nameof(Message) })
        {
            RaisePropertyChanged(n);
        }
    }

    private void BrowseGame()
    {
        var dialog = new OpenFolderDialog { Title = _main.Loc["settings.game"] };
        if (dialog.ShowDialog() == true)
        {
            var resolved = _main.Engine.Detector.ResolveManualPath(dialog.FolderName);
            if (resolved is null)
            {
                MessageBox.Show(_main.Loc["wizard.game.notFound"], AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Warning);
                return;
            }
            GamePath = resolved.RootPath;
            _main.Engine.Settings.Update(s => s.GamePath = resolved.RootPath);
            Message = _main.Loc["settings.saved"];
        }
    }

    private async Task DetectGameAsync()
    {
        var detection = await Task.Run(() => _main.Engine.DetectGame());
        var best = detection.Installations.FirstOrDefault();
        if (best is null)
        {
            GamePath = "";
            Message = _main.Loc["wizard.game.notFound"];
            return;
        }
        GamePath = best.RootPath;
        _main.Engine.Settings.Update(s => s.GamePath = null);
        Message = _main.Loc["settings.saved"];
    }

    private async Task ClearCacheAsync()
    {
        await Task.Run(() => _main.Engine.Store.ClearCache());
        Message = _main.Loc["settings.cacheCleared"];
    }

    private void BrowseDownloads()
    {
        var dialog = new OpenFolderDialog { Title = _main.Loc["settings.downloads"] };
        if (dialog.ShowDialog() == true)
        {
            DownloadsDirectory = dialog.FolderName;
        }
    }

    private void Save()
    {
        _main.Engine.Settings.Update(s =>
        {
            s.Language = SelectedLanguage?.Code ?? "en";
            s.SelectedAdapterLuid = SelectedGpu?.Gpu.AdapterLuid.ToString();
            s.DownloadsDirectory = string.IsNullOrWhiteSpace(DownloadsDirectory) ? null : DownloadsDirectory;
            s.KeepDetailedLogs = KeepLogs;
            s.AdvancedMode = AdvancedMode;
            s.OfflineMode = OfflineMode;
            s.UpdateFeed = string.IsNullOrWhiteSpace(UpdateFeed) ? null : UpdateFeed.Trim();
            if (!string.IsNullOrWhiteSpace(GamePath) && Directory.Exists(GamePath))
            {
                s.GamePath = GamePath;
            }
        });
        _main.Engine.Logger.SetDetailed(KeepLogs);
        Message = _main.Loc["settings.saved"];
    }

    private async Task CheckUpdatesAsync()
    {
        var loc = _main.Loc;
        UpdateItems.Clear();
        var feed = string.IsNullOrWhiteSpace(UpdateFeed) ? _main.Engine.Settings.Current.UpdateFeed : UpdateFeed.Trim();
        if (string.IsNullOrWhiteSpace(feed))
        {
            UpdateStatus = loc["settings.updateNoFeed"];
            return;
        }
        UpdateStatus = loc["statusbar.busy"];
        try
        {
            var hardware = await Task.Run(() => _main.Engine.DetectHardware());
            var game = await Task.Run(() => _main.Engine.FindInstalledGame());
            var manifest = game is not null ? _main.Engine.CurrentManifest(game) : null;
            var result = await _main.Engine.Updates.CheckAsync(game, manifest, hardware, feed);
            if (!result.Success)
            {
                UpdateStatus = string.Format(loc["settings.updateFailed"], result.Message);
                return;
            }
            var available = result.Available;
            if (available.Count == 0)
            {
                UpdateStatus = loc["settings.updateNone"];
                return;
            }
            foreach (var item in available)
            {
                UpdateItems.Add(new UpdateRow
                {
                    Title = $"{item.Name}: {item.CurrentVersion} -> {item.AvailableVersion} ({item.Channel})",
                    Detail = string.Join(" · ", new[] { item.ReleaseDate is null ? null : item.ReleaseDate.Value.UtcDateTime.ToString("yyyy-MM-dd"), item.Source, item.Changelog, item.Compatibility }.Where(s => !string.IsNullOrWhiteSpace(s))),
                    SkipToken = $"{item.Id}@{item.AvailableVersion}",
                });
            }
            UpdateStatus = string.Format(loc["settings.updateAvailable"], string.Join(", ", available.Select(a => a.Id)));
        }
        catch (Exception ex)
        {
            UpdateStatus = string.Format(loc["settings.updateFailed"], ex.Message);
        }
    }

    private void SkipUpdate(string? token)
    {
        if (string.IsNullOrWhiteSpace(token)) return;
        var at = token.LastIndexOf('@');
        if (at <= 0) return;
        _main.Engine.Updates.Skip(token[..at], token[(at + 1)..]);
        var row = UpdateItems.FirstOrDefault(r => r.SkipToken == token);
        if (row is not null) UpdateItems.Remove(row);
        UpdateStatus = _main.Loc["settings.updateNone"];
    }
}
