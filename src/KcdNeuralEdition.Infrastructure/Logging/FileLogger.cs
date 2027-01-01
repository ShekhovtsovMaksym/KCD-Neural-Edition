using System.Text;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Infrastructure.Logging;

public interface IAppLogger
{
    void Log(InstallerLogLevel level, string category, string message);
    void Debug(string category, string message);
    void Info(string category, string message);
    void Warn(string category, string message);
    void Error(string category, string message);
    event Action<string>? LineWritten;
    string? LogFilePath { get; }
}

public sealed class FileLogger : IAppLogger
{
    private readonly object _gate = new();
    private readonly string _path;
    private bool _detailed;

    public string? LogFilePath => _path;
    public event Action<string>? LineWritten;

    public FileLogger(string path, bool detailed = true, bool echoToConsole = false)
    {
        _path = path;
        _detailed = detailed;
        EchoToConsole = echoToConsole;
        var dir = Path.GetDirectoryName(path);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
    }

    public bool EchoToConsole { get; set; }
    public TextWriter? ConsoleWriter { get; set; }

    public void SetDetailed(bool detailed) => _detailed = detailed;

    public void Log(InstallerLogLevel level, string category, string message)
    {
        if (level == InstallerLogLevel.Debug && !_detailed)
        {
            return;
        }
        var line = $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff} [{level.ToString().ToUpperInvariant()}] [{category}] {message}";
        lock (_gate)
        {
            try
            {
                File.AppendAllText(_path, line + Environment.NewLine, new UTF8Encoding(false));
            }
            catch
            {
                // Logging must never crash the application.
            }
        }
        LineWritten?.Invoke(line);
        if (EchoToConsole)
        {
            (ConsoleWriter ?? Console.Error).WriteLine(line);
        }
    }

    public void Debug(string category, string message) => Log(InstallerLogLevel.Debug, category, message);
    public void Info(string category, string message) => Log(InstallerLogLevel.Info, category, message);
    public void Warn(string category, string message) => Log(InstallerLogLevel.Warning, category, message);
    public void Error(string category, string message) => Log(InstallerLogLevel.Error, category, message);
}
