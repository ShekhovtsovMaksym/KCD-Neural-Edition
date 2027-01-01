using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Windows;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Infrastructure.Hosting;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    public event Action? Idle;
    public bool IsBusy => Dashboard.IsBusy || Wizard.IsBusy || Profiles.IsBusy || Backup.IsBusy || Diagnostics.IsBusy;

    public void CancelActiveOperation()
    {
        Dashboard.CancelActive();
        Wizard.CancelActive();
    }

    public KcdNeuralEngine Engine { get; }
    public LocalizationProxy Loc { get; }

    public DashboardViewModel Dashboard { get; }
    public WizardViewModel Wizard { get; }
    public ProfilesViewModel Profiles { get; }
    public ComponentsViewModel Components { get; }
    public DiagnosticsViewModel Diagnostics { get; }
    public BackupViewModel Backup { get; }
    public SettingsViewModel Settings { get; }

    private object _currentViewModel;
    public object CurrentViewModel { get => _currentViewModel; private set => SetProperty(ref _currentViewModel, value); }

    private string _activeNav = "dashboard";
    public string ActiveNav { get => _activeNav; set { if (SetProperty(ref _activeNav, value)) RaisePropertyChanged(nameof(IsDashboard)); } }
    public bool IsDashboard => ActiveNav == "dashboard";

    private string _statusMessage = "";
    public string StatusMessage { get => _statusMessage; set => SetProperty(ref _statusMessage, value); }

    private bool _showLog = true;
    public bool ShowLog { get => _showLog; set => SetProperty(ref _showLog, value); }

    public ObservableCollection<string> LogLines { get; } = [];
    public string VersionText => string.Format(Loc["app.versionLabel"], AppInfo.Version);

    public RelayCommand NavigateCommand { get; }
    public RelayCommand ToggleLogCommand { get; }
    public RelayCommand ClearLogCommand { get; }

    public MainViewModel(KcdNeuralEngine engine, LocalizationProxy loc)
    {
        Engine = engine;
        Loc = loc;
        StatusMessage = loc["statusbar.ready"];
        Dashboard = new DashboardViewModel(this);
        Wizard = new WizardViewModel(this);
        Profiles = new ProfilesViewModel(this);
        Components = new ComponentsViewModel(this);
        Diagnostics = new DiagnosticsViewModel(this);
        Backup = new BackupViewModel(this);
        Settings = new SettingsViewModel(this);
        _currentViewModel = Dashboard;

        NavigateCommand = new RelayCommand(p => Navigate(p?.ToString() ?? "dashboard"));
        ToggleLogCommand = new RelayCommand(() => ShowLog = !ShowLog);
        ClearLogCommand = new RelayCommand(() => LogLines.Clear());

        engine.Logger.LineWritten += line =>
        {
            var dispatcher = Application.Current?.Dispatcher;
            if (dispatcher is null) return;
            dispatcher.BeginInvoke(() =>
            {
                LogLines.Add(line);
                while (LogLines.Count > 400) LogLines.RemoveAt(0);
            });
        };
        loc.Service.CultureChanged += (_, _) =>
        {
            RaisePropertyChanged(nameof(VersionText));
            StatusMessage = loc["statusbar.ready"];
            Dashboard.RefreshLocalized();
            Profiles.RefreshLocalized();
            Diagnostics.RefreshLocalized();
            Wizard.RefreshLocalized();
            Components.RefreshLocalized();
            Backup.RefreshLocalized();
            Settings.RefreshLocalized();
        };
        foreach (var child in new ObservableObject[] { Dashboard, Wizard, Profiles, Backup, Diagnostics })
        {
            child.PropertyChanged += OnChildPropertyChanged;
        }
    }

    private void OnChildPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(DashboardViewModel.IsBusy))
        {
            return;
        }
        RaisePropertyChanged(nameof(IsBusy));
        if (!IsBusy)
        {
            Idle?.Invoke();
        }
    }

    public async Task InitializeAsync()
    {
        SetStatus(Loc["statusbar.busy"]);
        await Dashboard.ActivateAsync();
        SetStatus(Loc["statusbar.ready"]);
    }

    public void Navigate(string key)
    {
        ActiveNav = key;
        CurrentViewModel = key switch
        {
            "install" => Wizard,
            "profiles" => Profiles,
            "components" => Components,
            "diagnostics" => Diagnostics,
            "backup" => Backup,
            "settings" => Settings,
            _ => Dashboard,
        };
        RaisePropertyChanged(nameof(IsDashboard));
        if (CurrentViewModel is IActivatable activatable)
        {
            _ = activatable.ActivateAsync();
        }
    }

    public void SetStatus(string message) => StatusMessage = message;

    public void DashboardRefreshRequested() => _ = Dashboard.RefreshAsync();

    public void RefreshLocalized()
    {
        RaisePropertyChanged(nameof(VersionText));
        Dashboard.RefreshLocalized();
    }
}
