namespace KcdNeuralEdition.Core.Models;

public sealed record GameInstallation
{
    public required string RootPath { get; init; }
    public required string BinDirectory { get; init; }
    public required string ExecutablePath { get; init; }
    public string? CoreLibraryPath { get; init; }
    public DetectionPlatform Platform { get; init; }
    public string GameVersion { get; init; } = "Unknown";
    public string? BuildId { get; init; }
    public string? ExecutableFileVersion { get; init; }
    public CompatibilityStatus Status { get; init; } = CompatibilityStatus.Unknown;
    public string StatusReason { get; init; } = string.Empty;
    public string DetectionSource { get; init; } = string.Empty;
    public long? SizeOnDiskBytes { get; init; }
    public bool IsCompleteStructure { get; init; }
    public bool IsSecondGame { get; init; }

    public string InstallKey => InstallKeyFor(RootPath);

    public static string InstallKeyFor(string rootPath)
    {
        var normalized = Path.GetFullPath(rootPath).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar).ToUpperInvariant();
        var bytes = System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(normalized));
        return Convert.ToHexString(bytes, 0, 8).ToLowerInvariant();
    }
}

/// <summary>Known game builds. KCDDLSS 2.0.5 supports Steam 1.9.8; GOG/Epic are experimental per upstream.</summary>
public static class KnownGameBuilds
{
    public const string SteamAppId = "379430";
    public const string SecondGameSteamAppId = "1771300";

    public static readonly IReadOnlyDictionary<string, string> SteamBuildIds = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["22623230"] = "1.9.8",
    };

    public static readonly IReadOnlyDictionary<string, string> KnownCoreLibrarySha256 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        // Steam 1.9.8 (buildid 22623230), verified on two independent machines.
        ["cf9f6dc384edcf35c20647a912745ddb8adb5ba65953e329c24e89dd9c4381aa"] = "1.9.8 Steam",
    };

    public static readonly IReadOnlyDictionary<string, string> KnownExecutableSha256 = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["cde5c7d03e76abef91b5dfbcd4e2ccf070ab4811a0fc652b429dacf5559bca73"] = "1.9.8 Steam",
    };
}
