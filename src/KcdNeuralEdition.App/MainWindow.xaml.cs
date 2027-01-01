using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using KcdNeuralEdition.App.Services;
using KcdNeuralEdition.App.ViewModels;

namespace KcdNeuralEdition.App;

public partial class MainWindow : Window
{
    [DllImport("dwmapi.dll", PreserveSig = true)]
    private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

    private bool _closeRequested;

    public MainWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            // Use the dark Windows title bar where supported (Windows 10 2004+ / Windows 11).
            try
            {
                var handle = new WindowInteropHelper(this).Handle;
                var enabled = 1;
                _ = DwmSetWindowAttribute(handle, 20, ref enabled, sizeof(int));
            }
            catch { }
        };
        Loaded += (_, _) =>
        {
            // Fit small displays (1366x768) and high DPI scaling: never open taller/wider than the work area.
            var area = SystemParameters.WorkArea;
            if (area.Width > 0 && Width > area.Width)
            {
                Width = Math.Max(MinWidth, area.Width - 16);
                Left = area.Left + 8;
            }
            if (area.Height > 0 && Height > area.Height)
            {
                Height = Math.Max(MinHeight, area.Height - 16);
                Top = area.Top + 8;
            }
        };
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        var vm = DataContext as MainViewModel;
        if (vm is null || !vm.IsBusy)
        {
            base.OnClosing(e);
            return;
        }
        if (!_closeRequested)
        {
            var loc = App.Loc;
            var choice = DialogService.Choose(
                loc["dialog.confirm"],
                loc["dialog.closeWhileBusy"],
                ("CloseAnywayButton", loc["dialog.closeAnyway"], false),
                ("StayOpenButton", loc["dialog.stayOpen"], true));
            if (choice != "CloseAnywayButton")
            {
                e.Cancel = true;
                return;
            }
            // Cancel the operation and keep the window alive until the transaction has rolled back, then close.
            _closeRequested = true;
            e.Cancel = true;
            vm.Idle += OnBecameIdle;
            vm.CancelActiveOperation();
            return;
        }
        e.Cancel = true;
    }

    private void OnBecameIdle()
    {
        Dispatcher.BeginInvoke(new Action(() =>
        {
            if (DataContext is MainViewModel vm)
            {
                vm.Idle -= OnBecameIdle;
            }
            Close();
        }));
    }
}
