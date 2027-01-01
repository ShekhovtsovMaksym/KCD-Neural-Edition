using System.Windows;
using System.Windows.Threading;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.App.ViewModels;
using KcdNeuralEdition.Infrastructure.Hosting;

namespace KcdNeuralEdition.App;

public partial class App : Application
{
    public static KcdNeuralEngine Engine { get; private set; } = null!;
    public static LocalizationProxy Loc { get; private set; } = null!;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        try
        {
            DispatcherUnhandledException += OnDispatcherUnhandledException;
            Engine = KcdNeuralEngine.Create();
            Loc = new LocalizationProxy(Engine.Localization);
            var mainVm = new MainViewModel(Engine, Loc);
            // Internal UI automation hooks used to capture documentation screenshots (no effect on normal use).
            var cliArgs = Environment.GetCommandLineArgs();
            for (var i = 0; i < cliArgs.Length; i++)
            {
                if (string.Equals(cliArgs[i], "--ui-lang", StringComparison.OrdinalIgnoreCase) && i + 1 < cliArgs.Length)
                {
                    Loc.SetCulture(cliArgs[i + 1]);
                }
            }
            var window = new MainWindow { DataContext = mainVm };
            MainWindow = window;
            window.Show();
            _ = mainVm.InitializeAsync();
            for (var i = 0; i < cliArgs.Length; i++)
            {
                if (string.Equals(cliArgs[i], "--ui-page", StringComparison.OrdinalIgnoreCase) && i + 1 < cliArgs.Length)
                {
                    var page = cliArgs[i + 1];
                    Dispatcher.BeginInvoke(async () =>
                    {
                        await Task.Delay(700);
                        mainVm.Navigate(page);
                    }, System.Windows.Threading.DispatcherPriority.Background);
                }
            }
        }
        catch (Exception ex)
        {
            try
            {
                var crashFile = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "kcdne-startup-crash.txt");
                System.IO.File.AppendAllText(crashFile, DateTime.Now + " OnStartup: " + ex + Environment.NewLine);
            }
            catch { }
            MessageBox.Show(ex.ToString(), "KCD Neural Edition startup error", MessageBoxButton.OK, MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private static void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        try
        {
            Engine?.Logger.Error("ui", "Unhandled UI exception: " + e.Exception);
        }
        catch { }
        MessageBox.Show(e.Exception.Message, "KCD Neural Edition", MessageBoxButton.OK, MessageBoxImage.Error);
        e.Handled = true;
    }
}
