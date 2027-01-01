using System.Diagnostics;
using System.Security.AccessControl;
using System.Security.Principal;

namespace KcdNeuralEdition.Infrastructure.Install;

public sealed class GameProcessGuard
{
    public const string ProcessName = "KingdomCome";

    /// <summary>Test hook: when set, the process check result is forced.</summary>
    public static bool? SimulateRunning { get; set; }

    public bool IsGameRunning()
    {
        if (SimulateRunning.HasValue)
        {
            return SimulateRunning.Value;
        }
        try
        {
            return Process.GetProcessesByName(ProcessName).Any(p =>
            {
                try { return !p.HasExited; } catch { return false; }
            });
        }
        catch
        {
            return false;
        }
    }

    public static bool CanWriteToDirectory(string directory, out string error)
    {
        error = string.Empty;
        try
        {
            Directory.CreateDirectory(directory);
            var probe = Path.Combine(directory, $".kcdne-write-test-{Guid.NewGuid():N}.tmp");
            File.WriteAllText(probe, "probe");
            File.Delete(probe);
            return true;
        }
        catch (UnauthorizedAccessException)
        {
            error = $"Write access denied for '{directory}'. No administrator rights are requested; fix folder permissions or choose another game location.";
            return false;
        }
        catch (Exception ex)
        {
            error = $"Cannot write to '{directory}': {ex.Message}";
            return false;
        }
    }

    public static long GetAvailableFreeSpace(string path)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(path));
            return string.IsNullOrEmpty(root) ? 0 : new DriveInfo(root).AvailableFreeSpace;
        }
        catch
        {
            return 0;
        }
    }

    public static bool IsRunningAsAdministrator()
    {
        try
        {
            using var identity = WindowsIdentity.GetCurrent();
            return new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
        }
        catch
        {
            return false;
        }
    }
}
