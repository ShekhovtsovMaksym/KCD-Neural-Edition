namespace KcdNeuralEdition.Core.Models;

/// <summary>Maturity channel of an offered update. Only informational: nothing is installed automatically.</summary>
public enum UpdateChannel
{
    Stable = 0,
    Preview = 1,
    Experimental = 2,
    Unverified = 3,
}

/// <summary>Local or remote update feed. No live URL is shipped with the application; the user configures a feed
/// (settings.updateFeed) or passes a local file. Every entry is shown to the user before anything is installed.</summary>
public sealed record UpdateFeedFile
{
    public int Schema { get; init; } = 1;
    public string Project { get; init; } = string.Empty;
    public DateTimeOffset? GeneratedUtc { get; init; }
    public List<UpdateEntry> Entries { get; init; } = [];
}

public sealed record UpdateEntry
{
    public required string Id { get; init; }
    /// <summary><c>app</c> or <c>component</c>.</summary>
    public required string Kind { get; init; }
    public string Name { get; init; } = string.Empty;
    public required string AvailableVersion { get; init; }
    public DateTimeOffset? ReleaseDate { get; init; }
    public string Changelog { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public UpdateChannel Channel { get; init; } = UpdateChannel.Unverified;
    /// <summary>Comma-separated hardware tags (<c>all</c>, <c>nvidia-rtx20plus</c>, <c>amd-rdna2plus</c>, ...) or <c>all</c>.</summary>
    public string Compatibility { get; init; } = "all";
    public string? DownloadUrl { get; init; }
    public string? Sha256 { get; init; }
    public long SizeBytes { get; init; }
    public string? Notes { get; init; }
}

public sealed record UpdateCheckItem
{
    public required string Id { get; init; }
    public required string Kind { get; init; }
    public string Name { get; init; } = string.Empty;
    public string CurrentVersion { get; init; } = string.Empty;
    public string AvailableVersion { get; init; } = string.Empty;
    public DateTimeOffset? ReleaseDate { get; init; }
    public string Changelog { get; init; } = string.Empty;
    public string Source { get; init; } = string.Empty;
    public UpdateChannel Channel { get; init; }
    public string Compatibility { get; init; } = "all";
    public bool Compatible { get; init; }
    /// <summary>UpToDate, UpdateAvailable, Incompatible, Skipped, NotInstalled.</summary>
    public string Status { get; init; } = string.Empty;
}

public sealed record UpdateCheckResult
{
    public bool Success { get; init; }
    public bool FeedConfigured { get; init; }
    public string? FeedSource { get; init; }
    public DateTimeOffset CheckedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string Message { get; init; } = string.Empty;
    public List<UpdateCheckItem> Items { get; init; } = [];
    public IReadOnlyList<UpdateCheckItem> Available => Items.Where(i => i.Status == "UpdateAvailable").ToList();
}

public static class AppVersionComparer
{
    /// <summary>Compares dotted versions with optional SemVer pre-release suffix (e.g. 0.1.0-alpha.2 &lt; 0.1.0).
    /// Returns a positive number when <paramref name="left"/> is newer than <paramref name="right"/>.</summary>
    public static int Compare(string? left, string? right)
    {
        var (lv, lp) = Split(left);
        var (rv, rp) = Split(right);
        var len = Math.Max(lv.Length, rv.Length);
        for (var i = 0; i < len; i++)
        {
            var a = i < lv.Length ? lv[i] : 0;
            var b = i < rv.Length ? rv[i] : 0;
            if (a != b)
            {
                return a.CompareTo(b);
            }
        }
        if (lp is null && rp is null) return 0;
        if (lp is null) return 1;     // release > pre-release
        if (rp is null) return -1;
        return string.Compare(lp, rp, StringComparison.OrdinalIgnoreCase);
    }

    public static bool IsNewer(string? available, string? current) => Compare(available, current) > 0;

    private static (int[] Numbers, string? PreRelease) Split(string? version)
    {
        var text = (version ?? string.Empty).Trim().TrimStart('v', 'V');
        var dash = text.IndexOf('-');
        var numeric = dash >= 0 ? text[..dash] : text;
        var pre = dash >= 0 ? text[(dash + 1)..] : null;
        var parts = numeric.Split('.', StringSplitOptions.RemoveEmptyEntries);
        var numbers = new int[parts.Length];
        for (var i = 0; i < parts.Length; i++)
        {
            var digits = new string(parts[i].TakeWhile(char.IsDigit).ToArray());
            numbers[i] = int.TryParse(digits, out var n) ? n : 0;
        }
        return (numbers, string.IsNullOrWhiteSpace(pre) ? null : pre);
    }
}
