using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Windows;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Diagnostics;
using KcdNeuralEdition.Infrastructure.Game;
using Microsoft.Win32;

namespace KcdNeuralEdition.App.ViewModels;

public sealed class CheckRow
{
    public string Marker { get; init; } = "";
    public string Title { get; init; } = "";
    public string Detail { get; init; } = "";
}

public sealed class DiagnosticsViewModel : ObservableObject, IActivatable
{
    private readonly MainViewModel _main;
    private GameInstallation? _game;
    private DiagnosticReport? _report;

    public ObservableCollection<CheckRow> Checks { get; } = [];
    public ObservableCollection<KeyValuePair<string, string>> RunDetails { get; } = [];
    public ObservableCollection<string> Conflicts { get; } = [];

    private bool _hasReport;
    public bool HasReport { get => _hasReport; set { if (SetProperty(ref _hasReport, value)) { RaisePropertyChanged(nameof(NoReport)); } } }
    public bool NoReport => !HasReport;
    private bool _isBusy;
    public bool IsBusy { get => _isBusy; set { if (SetProperty(ref _isBusy, value)) { RaisePropertyChanged(nameof(CanRun)); } } }
    public bool CanRun => !IsBusy;

    private string _summary = "";
    public string Summary { get => _summary; set => SetProperty(ref _summary, value); }
    private string _activeBackend = "-";
    public string ActiveBackend { get => _activeBackend; set => SetProperty(ref _activeBackend, value); }
    private string _fallbackText = "";
    public string FallbackText { get => _fallbackText; set => SetProperty(ref _fallbackText, value); }
    public string Subtitle => _main.Loc["diagnostics.subtitle"];

    public AsyncRelayCommand RunChecksCommand { get; }
    public AsyncRelayCommand ExportCommand { get; }
    public RelayCommand OpenLogsCommand { get; }
    public RelayCommand RefreshLocalizedCommand { get; }

    public DiagnosticsViewModel(MainViewModel main)
    {
        _main = main;
        RunChecksCommand = new AsyncRelayCommand(RunChecksAsync, () => CanRun);
        ExportCommand = new AsyncRelayCommand(ExportAsync, () => !IsBusy && _report is not null && _game is not null);
        OpenLogsCommand = new RelayCommand(OpenLogs, () => _game is not null);
        RefreshLocalizedCommand = new RelayCommand(() => _ = ActivateAsync());
    }

    public async Task ActivateAsync()
    {
        // Opening the Diagnostics page immediately runs the checks (installation, dependencies, configuration, last run).
        await RunChecksAsync();
    }

    public void RefreshLocalized()
    {
        RaisePropertyChanged(nameof(Subtitle));
        if (_report is not null) Populate(_report);
    }

    private async Task RunChecksAsync()
    {
        await Task.Run(() => { _game = _main.Engine.FindInstalledGame(); });
        if (_game is null)
        {
            Summary = _main.Loc["dialog.noGame"];
            return;
        }
        IsBusy = true;
        Summary = _main.Loc["statusbar.busy"];
        try
        {
            var report = await _main.Engine.Installer.DiagnoseAsync(_game);
            _report = report;
            Populate(report);
        }
        catch (Exception ex)
        {
            Summary = _main.Loc["dialog.error"] + ": " + ex.Message;
        }
        finally
        {
            IsBusy = false;
            ExportCommand.RaiseCanExecuteChanged();
        }
    }

    private void Populate(DiagnosticReport report)
    {
        var loc = _main.Loc;
        Checks.Clear();
        RunDetails.Clear();
        Conflicts.Clear();
        HasReport = true;
        foreach (var c in report.Checks)
        {
            Checks.Add(new CheckRow { Marker = c.Passed ? "✓" : c.IsWarning ? "!" : "✗", Title = c.Title, Detail = c.Detail });
        }
        Summary = report.Checks.All(c => c.Passed || c.IsWarning) ? loc["diagnostics.clean"] : string.Format(loc["diagnostics.issues"], report.Checks.Count(c => !c.Passed && !c.IsWarning));
        ActiveBackend = report.Run.ActiveBackend ?? "-";
        FallbackText = report.Run.FallbackDetected ? loc["diagnostics.fallbackDetected"] + ": " + string.Join("; ", report.Run.FallbackReasons.Take(2)) : loc["diagnostics.fallbackNone"];
        var k = report.Run.Kcddlss;
        var a = report.Run.Amdnr;
        RunDetails.Add(new(loc["diagnostics.session"], $"{loc[UiFormat.RunStateKey(report.Run.State)]} — {report.Run.Summary}"));
        RunDetails.Add(new(loc["diagnostics.ngxDll"], k?.NgxProviderPath ?? "-"));
        RunDetails.Add(new(loc["diagnostics.mode"], k?.AppliedMode ?? k?.ConfiguredMode ?? "-"));
        RunDetails.Add(new(loc["diagnostics.render"], k is { RenderWidth: not null, OutputWidth: not null } ? $"{k.RenderWidth}x{k.RenderHeight} -> {k.OutputWidth}x{k.OutputHeight}" : "-"));
        RunDetails.Add(new(loc["diagnostics.preset"], k?.RenderPresetKind is null ? "-" : $"{k.RenderPresetKind} -> {k.RenderPresetLetter}"));
        RunDetails.Add(new(loc["diagnostics.frames"], k?.FramesUpscaled is null ? "-" : $"{k.FramesUpscaled} / {k.Errors ?? 0}"));
        if (a is { AnyLogPresent: true })
        {
            RunDetails.Add(new(loc["diagnostics.nrStatus"], a.MochiGpuMsAvg is null ? (a.PipelineRuntime ?? "off") : $"{a.PipelineRuntime} {a.PipelinePlacement} · {a.MochiModel} {a.MochiNetworkSize} · foveated={(a.PipelineFoveated ? "on" : "off")} · fg={a.PipelineFg}"));
            RunDetails.Add(new(loc["diagnostics.mochiTime"], a.MochiGpuMsAvg is null ? "-" : $"{a.MochiGpuMsAvg:0.00} ms (frames {a.MochiTimingFirstFrame}-{a.MochiTimingLastFrame})"));
        }
        foreach (var c in report.Run.CriteriaMet) RunDetails.Add(new("✓", c));
        foreach (var c in report.Run.CriteriaFailed) RunDetails.Add(new("✗", c));
        RunDetails.Add(new(loc["diagnostics.logs"], report.LogFilesPresent.Count == 0 ? "-" : string.Join(", ", report.LogFilesPresent)));
    }

    private async Task ExportAsync()
    {
        if (_game is null || _report is null) return;
        var dialog = new SaveFileDialog
        {
            Title = _main.Loc["diagnostics.export"],
            Filter = "ZIP archive (*.zip)|*.zip",
            FileName = $"kcdne-diagnostics-{DateTime.Now:yyyyMMdd-HHmmss}.zip",
        };
        if (dialog.ShowDialog() != true) return;
        IsBusy = true;
        try
        {
            var path = await Task.Run(() => _main.Engine.Installer.ExportDiagnostics(_game, _report, dialog.FileName));
            MessageBox.Show(string.Format(_main.Loc["diagnostics.exported"], path), Core.AppInfo.ProductName, MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(ex.Message, _main.Loc["dialog.error"], MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void OpenLogs()
    {
        if (_game is null) return;
        try
        {
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{_game.BinDirectory}\"") { UseShellExecute = true });
        }
        catch { }
    }
}
