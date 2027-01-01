using System.Collections.ObjectModel;
using System.Windows;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class BackupRow
{
    public required BackupManifest Manifest { get; init; }
    public string BackupId => Manifest.BackupId;
    public string Created => Manifest.CreatedUtc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss");
    public string Reason { get; init; } = "";
    public string Files => Manifest.Files.Count.ToString();
    public string MachineGpu => $"{Manifest.MachineName} / {Manifest.GpuName}";
}

public sealed class BackupViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private GameInstallation? _game;
    private InstallManifest? _install;

    public ObservableCollection<BackupRow> Backups { get; } = [];
    private BackupRow? _selected;
    public BackupRow? SelectedBackup { get => _selected; set { if (SetProperty(ref _selected, value)) { RaisePropertyChanged(nameof(CanRestore)); } } }
    private string _message = "";
    public string Message { get => _message; set => SetProperty(ref _message, value); }
    private bool _isBusy;
    public bool IsBusy { get => _isBusy; set { if (SetProperty(ref _isBusy, value)) RaiseCommands(); } }
    public bool HasInstallation => _install is not null;
    public bool NoInstallation => _install is null;
    public bool HasBackups => Backups.Count > 0;
    public bool NoBackups => Backups.Count == 0;
    public bool CanRestore => !IsBusy && SelectedBackup is not null && _game is not null;
    public string InstallationLine => _install is null ? _main.Loc["dashboard.notInstalled"] : $"{_install.Backend} · {_install.ActiveProfileKey} · {_main.Loc["backup.col.id"]}: {_install.BackupId ?? "-"}";
    public string Subtitle => _main.Loc["backup.subtitle"];

    public AsyncRelayCommand CreateBackupCommand { get; }
    public AsyncRelayCommand RestoreBackupCommand { get; }
    public AsyncRelayCommand UninstallCommand { get; }
    public AsyncRelayCommand RepairCommand { get; }
    public RelayCommand RefreshCommand { get; }

    public BackupViewModel(MainViewModel main)
    {
        _main = main;
        CreateBackupCommand = new AsyncRelayCommand(CreateBackupAsync, () => !IsBusy && _game is not null);
        RestoreBackupCommand = new AsyncRelayCommand(RestoreBackupAsync, () => CanRestore);
        UninstallCommand = new AsyncRelayCommand(UninstallAsync, () => !IsBusy && _game is not null && _install is not null);
        RepairCommand = new AsyncRelayCommand(RepairAsync, () => !IsBusy && _game is not null && _install is not null);
        RefreshCommand = new RelayCommand(() => _ = ActivateAsync());
    }

    public async Task ActivateAsync()
    {
        await Task.Run(() =>
        {
            _game = _main.Engine.FindInstalledGame();
            _install = _game is not null ? _main.Engine.CurrentManifest(_game) : null;
        });
        RefreshLocalized();
    }

    public void RefreshLocalized()
    {
        Backups.Clear();
        if (_game is not null)
        {
            foreach (var b in _main.Engine.Installer.Backups.ListBackups(_game.InstallKey))
            {
                Backups.Add(new BackupRow { Manifest = b, Reason = LocalizeReason(b.Reason) });
            }
        }
        SelectedBackup = Backups.FirstOrDefault();
        foreach (var n in new[] { nameof(HasInstallation), nameof(NoInstallation), nameof(HasBackups), nameof(NoBackups), nameof(CanRestore), nameof(InstallationLine), nameof(Subtitle) })
        {
            RaisePropertyChanged(n);
        }
        RaiseCommands();
    }

    private void RaiseCommands()
    {
        CreateBackupCommand.RaiseCanExecuteChanged();
        RestoreBackupCommand.RaiseCanExecuteChanged();
        UninstallCommand.RaiseCanExecuteChanged();
        RepairCommand.RaiseCanExecuteChanged();
        RaisePropertyChanged(nameof(HasInstallation));
        RaisePropertyChanged(nameof(NoInstallation));
        RaisePropertyChanged(nameof(CanRestore));
    }

    private async Task RunBusy(Func<Task<string>> action)
    {
        IsBusy = true;
        try
        {
            Message = await Task.Run(action);
        }
        catch (Exception ex)
        {
            Message = _main.Loc["dialog.error"] + ": " + ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
        await ActivateAsync();
        MessageBox.Show(Message, Core.AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
    }

    private async Task CreateBackupAsync()
    {
        if (_game is null) return;
        await RunBusy(async () =>
        {
            var backup = await Task.Run(() => _main.Engine.Installer.CreateBackupNow(_game));
            return _main.Loc["backup.done"] + $" {backup.BackupId} ({backup.Files.Count} files)";
        });
    }

    private string LocalizeReason(string reason)
    {
        var key = "backup.reason." + reason;
        var text = _main.Loc[key];
        return string.Equals(text, key, StringComparison.Ordinal) ? reason : text;
    }

    private async Task RestoreBackupAsync()
    {
        if (_game is null || SelectedBackup is null) return;
        var confirm = DialogService.Choose(
            _main.Loc["dialog.restoreConfirmTitle"],
            _main.Loc["backup.confirmRestore"] + "\n\n" + SelectedBackup.BackupId,
            ("ConfirmRestoreYes", _main.Loc["backup.restore"], true),
            ("ConfirmRestoreNo", _main.Loc["common.cancel"], false));
        if (confirm != "ConfirmRestoreYes")
        {
            return;
        }
        var id = SelectedBackup.BackupId;
        await RunBusy(async () =>
        {
            var result = await _main.Engine.Installer.RestoreBackupAsync(_game, id);
            return result.Message + (result.Errors.Count > 0 ? "\n" + string.Join("\n", result.Errors) : "");
        });
    }

    private async Task UninstallAsync()
    {
        if (_game is null) return;
        var confirm = DialogService.Choose(
            _main.Loc["dialog.uninstallConfirmTitle"],
            _main.Loc["backup.confirmUninstall"],
            ("ConfirmUninstallYes", _main.Loc["backup.restoreOriginal"], true),
            ("ConfirmUninstallNo", _main.Loc["common.cancel"], false));
        if (confirm != "ConfirmUninstallYes")
        {
            return;
        }
        await RunBusy(async () =>
        {
            var result = await _main.Engine.Installer.UninstallAsync(_game);
            return result.Message + (result.SkippedFiles.Count > 0 ? "\n" + string.Join("\n", result.SkippedFiles) : "") + (result.Errors.Count > 0 ? "\n" + string.Join("\n", result.Errors) : "");
        });
    }

    private async Task RepairAsync()
    {
        if (_game is null) return;
        await RunBusy(async () =>
        {
            var result = await _main.Engine.Installer.RepairAsync(_game);
            return result.Message + (result.Errors.Count > 0 ? "\n" + string.Join("\n", result.Errors) : "");
        });
    }
}
