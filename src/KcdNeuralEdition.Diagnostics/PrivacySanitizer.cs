using System.IO.Compression;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KcdNeuralEdition.Core.Json;

namespace KcdNeuralEdition.Diagnostics;

public sealed record SanitizationContext
{
    public string? GameRoot { get; init; }
    public string? UserProfilePath { get; init; }
    public string? ComputerName { get; init; }
    public string? UserName { get; init; }
    public string? AppDataPath { get; init; }
    public IReadOnlyList<string> ExtraPaths { get; init; } = [];
}

/// <summary>Removes personal data from diagnostic material before it can be exported. Nothing is ever uploaded automatically.</summary>
public static class PrivacySanitizer
{
    private static readonly Regex UsersPathRegex = new(@"(?i)([A-Za-z]:\\Users\\)([^\\\s""']+)", RegexOptions.Compiled);
    // Same pattern for JSON-escaped paths where every separator is doubled (C:\Users\<USER>).
    private static readonly Regex UsersJsonPathRegex = new(@"(?i)([A-Za-z]:\\\\Users\\\\)([^\\\s""']+)", RegexOptions.Compiled);
    private static readonly Regex UncPathRegex = new(@"(?i)\\\\([^\\\s""']+)\\([A-Za-z]\$|Users)", RegexOptions.Compiled);
    private static readonly Regex SecretRegex = new(@"(?i)\b(api[_-]?key|token|secret|password|authorization|bearer)\b(\s*[:=]\s*|\s+)([^\s""',;]{4,})", RegexOptions.Compiled);
    private static readonly Regex EmailRegex = new(@"\b[A-Za-z0-9._%+-]+@[A-Za-z0-9.-]+\.[A-Za-z]{2,}\b", RegexOptions.Compiled);
    private static readonly Regex IpRegex = new(@"\b(?:\d{1,3}\.){3}\d{1,3}\b", RegexOptions.Compiled);
    private static readonly Regex MachineLineRegex = new(@"env: machine ""[^""]*"" ""[^""]*""", RegexOptions.Compiled);

    public static string Sanitize(string text, SanitizationContext ctx)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }
        var s = text;

        foreach (var extra in ctx.ExtraPaths.Where(p => !string.IsNullOrWhiteSpace(p)).OrderByDescending(p => p.Length))
        {
            s = ReplacePath(s, extra, "<PATH>");
        }
        if (!string.IsNullOrWhiteSpace(ctx.GameRoot))
        {
            s = ReplacePath(s, ctx.GameRoot, "<GAME_ROOT>");
        }
        if (!string.IsNullOrWhiteSpace(ctx.UserProfilePath))
        {
            s = ReplacePath(s, ctx.UserProfilePath, "<USER_PROFILE>");
        }
        if (!string.IsNullOrWhiteSpace(ctx.AppDataPath))
        {
            s = ReplacePath(s, ctx.AppDataPath, "<APPDATA>");
        }

        // Host name before user name: host names often contain the user name (e.g. PC-ALICE), and must become <HOST>.
        if (!string.IsNullOrWhiteSpace(ctx.ComputerName) && ctx.ComputerName.Length >= 3)
        {
            s = Regex.Replace(s, Regex.Escape(ctx.ComputerName), "<HOST>", RegexOptions.IgnoreCase);
        }
        s = UsersPathRegex.Replace(s, m => m.Groups[1].Value + "<USER>");
        s = UsersJsonPathRegex.Replace(s, m => m.Groups[1].Value + "<USER>");
        if (!string.IsNullOrWhiteSpace(ctx.UserName) && ctx.UserName.Length >= 3)
        {
            s = Regex.Replace(s, Regex.Escape(ctx.UserName), "<USER>", RegexOptions.IgnoreCase);
        }
        s = MachineLineRegex.Replace(s, "env: machine \"<HOST>\" \"<MODEL>\"");
        s = UncPathRegex.Replace(s, @"\\<HOST>\$1");
        s = SecretRegex.Replace(s, m => $"{m.Groups[1].Value}{m.Groups[2].Value}<REDACTED>");
        s = EmailRegex.Replace(s, "<EMAIL>");
        s = IpRegex.Replace(s, "<IP>");
        return s;
    }

    private static string ReplacePath(string text, string path, string placeholder)
    {
        var normalized = path.TrimEnd('\\', '/');
        if (normalized.Length == 0)
        {
            return text;
        }
        var full = Path.GetFullPath(path).TrimEnd('\\', '/');
        var variants = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            normalized,
            normalized.Replace('\\', '/'),
            normalized.Replace("\\", "\\\\"), // JSON-escaped backslashes
            normalized.Replace('\\', '/').Replace("/", "\\/"), // JSON-escaped forward slashes
            full,
            full.Replace("\\", "\\\\"),
        };
        foreach (var v in variants)
        {
            text = Regex.Replace(text, Regex.Escape(v), placeholder, RegexOptions.IgnoreCase);
        }
        return text;
    }
}

public sealed record DiagnosticArchiveInput
{
    public required string OutputZipPath { get; init; }
    public required string SummaryJson { get; init; }
    public required SanitizationContext Sanitization { get; init; }
    public IReadOnlyDictionary<string, string?> TextFiles { get; init; } = new Dictionary<string, string?>();
    public IReadOnlyDictionary<string, byte[]> BinaryFiles { get; init; } = new Dictionary<string, byte[]>();
}

/// <summary>Builds a privacy-filtered diagnostic ZIP using a strict whitelist. Never includes binaries, weights, saves or tokens.</summary>
public static class DiagnosticArchiveBuilder
{
    public static string Build(DiagnosticArchiveInput input)
    {
        var dir = Path.GetDirectoryName(input.OutputZipPath);
        if (!string.IsNullOrEmpty(dir))
        {
            Directory.CreateDirectory(dir);
        }
        if (File.Exists(input.OutputZipPath))
        {
            File.Delete(input.OutputZipPath);
        }

        using var fs = new FileStream(input.OutputZipPath, FileMode.CreateNew, FileAccess.Write, FileShare.None);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, entryNameEncoding: Encoding.UTF8);

        WriteText(zip, "summary.json", PrivacySanitizer.Sanitize(input.SummaryJson, input.Sanitization));
        foreach (var kv in input.TextFiles)
        {
            if (string.IsNullOrEmpty(kv.Value))
            {
                continue;
            }
            var entryName = SanitizeEntryName(kv.Key);
            if (entryName is null)
            {
                continue;
            }
            WriteText(zip, entryName, PrivacySanitizer.Sanitize(kv.Value, input.Sanitization));
        }
        foreach (var kv in input.BinaryFiles)
        {
            var entryName = SanitizeEntryName(kv.Key);
            if (entryName is null || !IsAllowedBinary(entryName))
            {
                continue;
            }
            var entry = zip.CreateEntry(entryName, CompressionLevel.Optimal);
            using var es = entry.Open();
            es.Write(kv.Value);
        }
        return input.OutputZipPath;
    }

    private static void WriteText(ZipArchive zip, string name, string content)
    {
        var entry = zip.CreateEntry(name, CompressionLevel.Optimal);
        using var writer = new StreamWriter(entry.Open(), new UTF8Encoding(false));
        writer.Write(content);
    }

    private static string? SanitizeEntryName(string name)
    {
        var n = name.Replace('\\', '/').TrimStart('/');
        if (n.Length == 0 || n.Contains("..", StringComparison.Ordinal))
        {
            return null;
        }
        return n;
    }

    private static bool IsAllowedBinary(string entryName)
        => entryName.StartsWith("images/", StringComparison.OrdinalIgnoreCase) &&
           (entryName.EndsWith(".png", StringComparison.OrdinalIgnoreCase) || entryName.EndsWith(".txt", StringComparison.OrdinalIgnoreCase));

    public static string SerializeSummary(object summary) => JsonSerializer.Serialize(summary, JsonUtil.Options);
}
