using System.Collections.ObjectModel;
using System.IO;
using System.Windows;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Components;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class ComponentRow
{
    public string Id { get; init; } = "";
    public string Name { get; init; } = "";
    public string Author { get; init; } = "";
    public string InstalledVersion { get; init; } = "-";
    public string RecommendedVersion { get; init; } = "";
    public string Source { get; init; } = "";
    public string License { get; init; } = "";
    public string Integrity { get; init; } = "";
    public string Size { get; init; } = "";
    public string Status { get; init; } = "";
}

public sealed class ComponentsViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private GameInstallation? _game;
    private InstallManifest? _manifest;
    private HashSet<string> _cachedIds = new(StringComparer.OrdinalIgnoreCase);
    public ObservableCollection<ComponentRow> Components { get; } = [];
    private string _message = "";
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    public string OfflineHint => _main.Loc["components.offlineHint"];

    public AsyncRelayCommand ImportArchiveCommand { get; }
    public AsyncRelayCommand ImportWeightsCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public ComponentsViewModel(MainViewModel main)
    {
        _main = main;
        RefreshCommand = new RelayCommand(() => _ = ActivateAsync());
        ImportArchiveCommand = new AsyncRelayCommand(ImportArchiveAsync);
        ImportWeightsCommand = new AsyncRelayCommand(ImportWeightsAsync);
    }

    public async Task ActivateAsync()
    {
        await Task.Run(() =>
        {
            _game = _main.Engine.FindInstalledGame();
            _manifest = _game is not null ? _main.Engine.CurrentManifest(_game) : null;
            var downloads = _main.Engine.Settings.Current.DownloadsDirectory;
            var cached = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var c in _main.Engine.Components.Components)
            {
                if (c.AcquisitionMethod != AcquisitionMethod.OfficialDownload)
                {
                    continue;
                }
                try
                {
                    if (_main.Engine.Store.FindVerifiedArchive(c, downloads) is not null)
                    {
                        cached.Add(c.Id);
                    }
                }
                catch
                {
                    // A malformed cache entry is simply reported as "not downloaded".
                }
            }
            _cachedIds = cached;
        });
        RefreshLocalized();
    }

    public void RefreshLocalized()
    {
        Components.Clear();
        var loc = _main.Loc;
        var game = _game;
        var manifest = _manifest;
        foreach (var c in _main.Engine.Components.Components)
        {
            var installedRecord = manifest?.Components.FirstOrDefault(x => x.Id == c.Id);
            var installedVersion = installedRecord?.Version ?? "-";
            var integrity = loc["components.integrityMissing"];
            var status = c.AcquisitionMethod.ToString();
            if (installedRecord is not null && game is not null)
            {
                var missing = c.RequiredFiles.Where(r => !File.Exists(Path.Combine(game.BinDirectory, r.Replace('/', '\\')))).ToList();
                if (missing.Count > 0)
                {
                    integrity = loc["components.integrityMissing"];
                    status = loc["components.status.missingFiles"];
                }
                else
                {
                    integrity = loc["components.integrityOk"];
                    status = loc[UiFormat.VerificationKey(c.VerificationStatus)];
                }
            }
            else if (c.AcquisitionMethod == AcquisitionMethod.OfficialDownload)
            {
                status = _cachedIds.Contains(c.Id) ? loc["components.status.cached"] : loc["components.status.notDownloaded"];
            }
            Components.Add(new ComponentRow
            {
                Id = c.Id,
                Name = c.Name,
                Author = c.Author,
                InstalledVersion = installedVersion,
                RecommendedVersion = c.Version,
                Source = c.ProjectUrl,
                License = c.License,
                Integrity = integrity,
                Size = c.SizeBytes > 0 ? UiFormat.FormatBytes(c.SizeBytes) : "-",
                Status = status,
            });
        }
        RaisePropertyChanged(nameof(OfflineHint));
    }

    private async Task ImportArchiveAsync()
    {
        var dialog = new OpenFileDialog
        {
            Title = _main.Loc["components.importLocal"],
            Filter = "Component archives (*.7z;*.zip)|*.7z;*.zip|All files (*.*)|*.*",
            CheckFileExists = true,
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }
        var loc = _main.Loc;
        var message = await Task.Run(() =>
        {
            var name = Path.GetFileName(dialog.FileName);
            var component = _main.Engine.Components.Components.FirstOrDefault(c => string.Equals(c.ArchiveName, name, StringComparison.OrdinalIgnoreCase));
            if (component is null)
            {
                return string.Format(loc["components.importFailed"], string.Format(loc["components.unknownArchive"], name));
            }
            try
            {
                _main.Engine.Store.ImportLocalArchive(component, dialog.FileName);
                return string.Format(loc["components.imported"], component.Id);
            }
            catch (ComponentException ex)
            {
                return string.Format(loc["components.importFailed"], ex.Message);
            }
        });
        Message = message;
        await ActivateAsync();
    }

    private async Task ImportWeightsAsync()
    {
        var dialog = new OpenFolderDialog { Title = _main.Loc["components.importLocal"] };
        if (dialog.ShowDialog() != true)
        {
            return;
        }
        var loc = _main.Loc;
        var message = await Task.Run(() =>
        {
            var check = _main.Engine.CheckWeightsFolder(dialog.FolderName);
            return check.Valid
                ? string.Format(loc["components.imported"], "mochi-model-weights") + " — " + dialog.FolderName
                : string.Format(loc["components.importFailed"], UiFormat.FormatWeightsProblems(loc, check));
        });
        Message = message;
        await ActivateAsync();
    }
}
