using System.Text;

namespace KcdNeuralEdition.Infrastructure.Diagnostics;

/// <summary>Reads game and mod log files without locking them (safe while the game is running).</summary>
public static class GameLogCollector
{
    public static readonly string[] KcddlssLogNames = ["KCDDLSS.log", "KCDDLSS.prev.log", "KCDDLSS.ini", "kcd_launcher.log"];

    public static readonly string[] AmdnrLogNames = ["OptiScaler.log", "OptiScaler.previous.KingdomCome.log", "amd_bridge.log", "lmxxf_backend.log", "dlssnr_mochi010.log", "amdnr_crash.log", "OptiScaler.ini"];

    public static string? ReadShared(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }
        try
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var reader = new StreamReader(fs, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
            return reader.ReadToEnd();
        }
        catch
        {
            return null;
        }
    }

    public static string ReadTail(string path, int maxLines)
    {
        var text = ReadShared(path);
        if (string.IsNullOrEmpty(text))
        {
            return string.Empty;
        }
        var lines = text.Replace("\r\n", "\n").Split('\n');
        if (lines.Length <= maxLines)
        {
            return text;
        }
        return string.Join(Environment.NewLine, lines[^maxLines..]);
    }

    public static Dictionary<string, string?> ReadAmdnrLogs(string binDirectory)
    {
        var dir = Path.Combine(binDirectory, "AMDNR");
        var result = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var name in AmdnrLogNames)
        {
            result[name] = ReadShared(Path.Combine(dir, name));
        }
        return result;
    }

    public static string? ReadKcddlssLog(string binDirectory) => ReadShared(Path.Combine(binDirectory, "KCDDLSS.log"));

    /// <summary>Last write time (UTC) of a log file, or null when it does not exist / is inaccessible.
    /// Used to distinguish a fresh run log from a stale log written before the current installation.</summary>
    public static DateTimeOffset? GetLastWriteTimeUtc(string path)
    {
        try
        {
            if (!File.Exists(path))
            {
                return null;
            }
            return new DateTimeOffset(File.GetLastWriteTimeUtc(path), TimeSpan.Zero);
        }
        catch
        {
            return null;
        }
    }

    public static IReadOnlyList<string> ListPresentLogs(string binDirectory)
    {
        var present = new List<string>();
        foreach (var n in KcddlssLogNames.Where(n => n.EndsWith(".log", StringComparison.OrdinalIgnoreCase)))
        {
            if (File.Exists(Path.Combine(binDirectory, n))) present.Add(n);
        }
        var amd = Path.Combine(binDirectory, "AMDNR");
        foreach (var n in AmdnrLogNames.Where(n => n.EndsWith(".log", StringComparison.OrdinalIgnoreCase)))
        {
            if (File.Exists(Path.Combine(amd, n))) present.Add("AMDNR/" + n);
        }
        return present;
    }
}
