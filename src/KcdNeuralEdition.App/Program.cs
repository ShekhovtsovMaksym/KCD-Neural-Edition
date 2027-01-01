using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using KcdNeuralEdition.Cli;

namespace KcdNeuralEdition.App;

/// <summary>
/// Single entry point. With command-line arguments the executable behaves as the CLI (same engine as the GUI);
/// without arguments it starts the WPF application.
/// </summary>
public static class Program
{
    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool AttachConsole(int dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr GetConsoleWindow();

    [DllImport("user32.dll")]
    private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool FreeConsole();

    private const int AttachParentProcess = -1;

    [STAThread]
    public static int Main(string[] args)
    {
        var isUiAssist = args.Any(a => a.StartsWith("--ui-", StringComparison.OrdinalIgnoreCase));
        if (args.Length > 0 && !isUiAssist)
        {
            return RunCli(args);
        }
        // GUI mode: hide the console window that Windows created for this console-subsystem executable.
        try
        {
            var console = GetConsoleWindow();
            if (console != IntPtr.Zero)
            {
                ShowWindow(console, 0);
                FreeConsole();
            }
        }
        catch { }
        try
        {
            var app = new App();
            app.InitializeComponent();
            return app.Run();
        }
        catch (Exception ex)
        {
            try
            {
                var crashFile = Path.Combine(Path.GetTempPath(), "kcdne-startup-crash.txt");
                File.WriteAllText(crashFile, DateTime.Now + Environment.NewLine + ex);
            }
            catch { }
            return 1;
        }
    }

    private static int RunCli(string[] args)
    {
        StreamWriter? stdout = null;
        StreamWriter? stderr = null;
        try
        {
            stdout = new StreamWriter(Console.OpenStandardOutput(), new UTF8Encoding(false)) { AutoFlush = true };
            stderr = new StreamWriter(Console.OpenStandardError(), new UTF8Encoding(false)) { AutoFlush = true };
            bool hasConsole;
            try
            {
                hasConsole = GetConsoleWindow() != IntPtr.Zero || Console.IsOutputRedirected || Console.IsErrorRedirected;
            }
            catch
            {
                hasConsole = true;
            }
            if (!hasConsole)
            {
                // Launched without any console and without redirection: keep stdout working and mirror it to a temp file.
                // No console available (e.g. launched from Explorer): still write the result to a log file next to the app data.
                var fallback = Path.Combine(Path.GetTempPath(), "kcdne-cli-last.txt");
                using var tee = new TeeWriter(stdout, new StreamWriter(fallback, false, new UTF8Encoding(false)) { AutoFlush = true });
                using var teeErr = new TeeWriter(stderr, new StreamWriter(fallback + ".err", false, new UTF8Encoding(false)) { AutoFlush = true });
                return CliRunner.RunAsync(args, tee, teeErr).GetAwaiter().GetResult();
            }
            return CliRunner.RunAsync(args, stdout, stderr).GetAwaiter().GetResult();
        }
        catch (Exception ex)
        {
            try { (stderr ?? Console.Error).WriteLine("fatal: " + ex.Message); } catch { }
            return 1;
        }
        finally
        {
            try { stdout?.Flush(); } catch { }
            try { stderr?.Flush(); } catch { }
        }
    }

    private sealed class TeeWriter(TextWriter first, TextWriter second) : TextWriter
    {
        public override Encoding Encoding => first.Encoding;
        public override void Write(char value) { first.Write(value); second.Write(value); }
        public override void Write(string? value) { first.Write(value); second.Write(value); }
        public override void WriteLine(string? value) { first.WriteLine(value); second.WriteLine(value); }
        public override void Flush() { first.Flush(); second.Flush(); }
    }
}
