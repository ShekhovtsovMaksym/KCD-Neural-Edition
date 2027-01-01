using System.Diagnostics;
using System.Text.Json;
using KcdNeuralEdition.Core.Detection;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;
using Microsoft.Win32;

namespace KcdNeuralEdition.Infrastructure.Game;

public sealed record RejectedCandidate
{
    public required string Path { get; init; }
    public required string Reason { get; init; }
    public string Source { get; init; } = string.Empty;
}

public sealed class GameDetectionResult
{
    public List<GameInstallation> Installations { get; init; } = [];
    public List<RejectedCandidate> Rejected { get; init; } = [];
    public List<string> SourcesChecked { get; init; } = [];
    public GameInstallation? Best => Installations.OrderByDescending(g => g.Status).ThenByDescending(g => g.Platform == DetectionPlatform.Steam).FirstOrDefault();
}

/// <summary>Discovers locally installed Kingdom Come: Deliverance (first game) through Steam, GOG, Epic, conventional paths and manual selection.</summary>
public sealed class GameDetector
{
    private readonly List<string> _excludedRoots;
    private readonly Func<string, bool> _directoryExists;
    private readonly Func<string, bool> _fileExists;

    public GameDetector(IEnumerable<string>? excludedRoots = null, Func<string, bool>? directoryExists = null, Func<string, bool>? fileExists = null)
    {
        _excludedRoots = (excludedRoots ?? []).Where(p => !string.IsNullOrWhiteSpace(p)).Select(p => Path.GetFullPath(p).TrimEnd('\\', '/')).ToList();
        _directoryExists = directoryExists ?? Directory.Exists;
        _fileExists = fileExists ?? File.Exists;
    }

    private static readonly string[] ExcludedSegments =
    [
        "AMD-Reference", "NVIDIA-Reference", "KCD-Neural-Edition", "backup", "backups", "staging", "fixtures", "unpacked",
    ];

    /// <summary>Reference copies, backups, staging areas, test fixtures and unpacked distributions are never treated as
    /// the user's local game installation, even when they have a complete folder structure.</summary>
    public bool IsExcludedPath(string path)
    {
        string full;
        try
        {
            full = Path.GetFullPath(path);
        }
        catch
        {
            return true;
        }
        var withSep = full.TrimEnd('\\', '/') + Path.DirectorySeparatorChar;
        foreach (var segment in full.Split(['\\', '/'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (ExcludedSegments.Any(e => string.Equals(segment, e, StringComparison.OrdinalIgnoreCase)) ||
                segment.StartsWith("backup-", StringComparison.OrdinalIgnoreCase) ||
                segment.EndsWith("-backup", StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        foreach (var ex in _excludedRoots)
        {
            var exWithSep = ex + Path.DirectorySeparatorChar;
            if (withSep.StartsWith(exWithSep, StringComparison.OrdinalIgnoreCase) || string.Equals(full.TrimEnd('\\', '/'), ex, StringComparison.OrdinalIgnoreCase))
            {
                return true;
            }
        }
        return false;
    }

    public GameDetectionResult DetectAll()
    {
        var result = new GameDetectionResult();
        var candidates = new List<(string Path, DetectionPlatform Platform, string? BuildId, long? SizeOnDisk, string Source)>();

        CollectSteam(candidates, result.SourcesChecked);
        CollectGog(candidates, result.SourcesChecked);
        CollectEpic(candidates, result.SourcesChecked);
        CollectConventional(candidates, result.SourcesChecked);

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in candidates)
        {
            string full;
            try { full = Path.GetFullPath(c.Path); } catch { continue; }
            if (!seen.Add(full))
            {
                continue;
            }
            if (IsExcludedPath(full))
            {
                result.Rejected.Add(new RejectedCandidate { Path = full, Reason = "Excluded reference/test directory (never treated as a local game installation).", Source = c.Source });
                continue;
            }
            var install = TryValidate(full, c.Platform, c.Source, c.BuildId, c.SizeOnDisk, out var reason);
            if (install is null)
            {
                result.Rejected.Add(new RejectedCandidate { Path = full, Reason = reason, Source = c.Source });
            }
            else if (install.IsSecondGame)
            {
                result.Rejected.Add(new RejectedCandidate { Path = full, Reason = "This is Kingdom Come: Deliverance II, not the first game.", Source = c.Source });
            }
            else
            {
                result.Installations.Add(install);
            }
        }
        return result;
    }

    // ---------------- Steam ----------------

    public static string? GetSteamInstallPath()
    {
        // Test / portable seam: an explicit Steam root (e.g. an isolated fixture library) takes precedence.
        var overrideRoot = Environment.GetEnvironmentVariable("KCDNE_STEAM_ROOT");
        if (!string.IsNullOrWhiteSpace(overrideRoot) && Directory.Exists(overrideRoot))
        {
            return Path.GetFullPath(overrideRoot);
        }
        try
        {
            using var hkcu = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            var p = hkcu?.GetValue("SteamPath") as string;
            if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
            {
                return Path.GetFullPath(p.Replace('/', '\\'));
            }
        }
        catch { }
        try
        {
            using var hklm = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\Valve\Steam");
            var p = hklm?.GetValue("InstallPath") as string;
            if (!string.IsNullOrWhiteSpace(p) && Directory.Exists(p))
            {
                return Path.GetFullPath(p.Replace('/', '\\'));
            }
        }
        catch { }
        var fallback = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "Steam");
        return Directory.Exists(fallback) ? fallback : null;
    }

    public static IReadOnlyList<string> ParseSteamLibraryFolders(string vdfText, string steamRoot)
    {
        var libraries = new List<string>();
        var tree = VdfParser.Parse(vdfText);
        var folders = VdfParser.GetObject(tree, "libraryfolders");
        if (folders is null)
        {
            return libraries;
        }
        foreach (var kv in folders)
        {
            if (kv.Value is Dictionary<string, object> entry)
            {
                var path = VdfParser.GetString(entry, "path");
                if (!string.IsNullOrWhiteSpace(path))
                {
                    libraries.Add(path.NormalizeLibraryPath());
                }
            }
            else if (kv.Value is string direct && Path.IsPathFullyQualified(direct))
            {
                libraries.Add(direct.NormalizeLibraryPath());
            }
        }
        if (!libraries.Any(l => string.Equals(Path.GetFullPath(l).TrimEnd('\\'), Path.GetFullPath(steamRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)))
        {
            libraries.Insert(0, steamRoot);
        }
        return libraries;
    }

    public static string? ParseSteamManifestInstallDir(string acfText)
    {
        var tree = VdfParser.Parse(acfText);
        if (VdfParser.GetObject(tree, "AppState") is { } app)
        {
            return VdfParser.GetString(app, "installdir");
        }
        return null;
    }

    public static string? ParseSteamManifestBuildId(string acfText)
    {
        var tree = VdfParser.Parse(acfText);
        if (VdfParser.GetObject(tree, "AppState") is { } app)
        {
            return VdfParser.GetString(app, "buildid");
        }
        return null;
    }

    public static string? ParseSteamManifestSize(string acfText)
    {
        var tree = VdfParser.Parse(acfText);
        if (VdfParser.GetObject(tree, "AppState") is { } app)
        {
            return VdfParser.GetString(app, "SizeOnDisk");
        }
        return null;
    }

    private void CollectSteam(List<(string, DetectionPlatform, string?, long?, string)> candidates, List<string> sources)
    {
        var steamRoot = GetSteamInstallPath();
        if (steamRoot is null)
        {
            sources.Add("Steam: not installed");
            return;
        }
        sources.Add($"Steam: {steamRoot}");
        var vdf = Path.Combine(steamRoot, "steamapps", "libraryfolders.vdf");
        var libraries = new List<string> { steamRoot };
        var vdfText = _fileExists(vdf) ? TryReadTextShared(vdf) : null;
        if (vdfText is not null)
        {
            try
            {
                libraries = ParseSteamLibraryFolders(vdfText, steamRoot).ToList();
            }
            catch
            {
                // keep default root only
            }
        }
        foreach (var lib in libraries)
        {
            var steamApps = Path.Combine(lib, "steamapps");
            string? installDir = null;
            string? buildId = null;
            long? size = null;
            var manifest = Path.Combine(steamApps, $"appmanifest_{KnownGameBuilds.SteamAppId}.acf");
            if (_fileExists(manifest))
            {
                try
                {
                    var text = TryReadTextShared(manifest);
                    if (text is not null)
                    {
                        installDir = ParseSteamManifestInstallDir(text);
                        buildId = ParseSteamManifestBuildId(text);
                        if (long.TryParse(ParseSteamManifestSize(text), out var s)) size = s;
                    }
                }
                catch
                {
                    // fall through to conventional folder name
                }
            }
            installDir ??= "KingdomComeDeliverance";
            candidates.Add((Path.Combine(steamApps, "common", installDir), DetectionPlatform.Steam, buildId, size, $"Steam library {lib}"));
        }
    }

    // ---------------- GOG ----------------

    private void CollectGog(List<(string, DetectionPlatform, string?, long?, string)> candidates, List<string> sources)
    {
        var found = false;
        try
        {
            using var gog = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\WOW6432Node\GOG.com\Games");
            if (gog is not null)
            {
                foreach (var name in gog.GetSubKeyNames())
                {
                    using var game = gog.OpenSubKey(name);
                    var gameName = game?.GetValue("gameName") as string ?? string.Empty;
                    var path = game?.GetValue("path") as string;
                    if (!string.IsNullOrWhiteSpace(path) && gameName.Contains("Kingdom Come", StringComparison.OrdinalIgnoreCase))
                    {
                        candidates.Add((path!, DetectionPlatform.Gog, null, null, "GOG registry"));
                        found = true;
                    }
                }
            }
        }
        catch { }
        var pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
        foreach (var p in new[]
                 {
                     Path.Combine(pf86, "GOG.com", "Kingdom Come Deliverance"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "GOG Games", "Kingdom Come Deliverance"),
                     Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86), "GOG Games", "Kingdom Come Deliverance"),
                 })
        {
            if (_directoryExists(p))
            {
                candidates.Add((p, DetectionPlatform.Gog, null, null, "GOG default folder"));
                found = true;
            }
        }
        sources.Add(found ? "GOG: candidate(s) found" : "GOG: no candidates");
    }

    // ---------------- Epic ----------------

    private void CollectEpic(List<(string, DetectionPlatform, string?, long?, string)> candidates, List<string> sources)
    {
        var manifestsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), "Epic", "EpicGamesLauncher", "Data", "Manifests");
        var found = false;
        if (_directoryExists(manifestsDir))
        {
            foreach (var file in Directory.EnumerateFiles(manifestsDir, "*.item"))
            {
                try
                {
                    var manifestText = TryReadTextShared(file);
                    if (manifestText is null)
                    {
                        continue;
                    }
                    using var doc = JsonDocument.Parse(manifestText);
                    var root = doc.RootElement;
                    var display = root.TryGetProperty("DisplayName", out var d) ? d.GetString() ?? string.Empty : string.Empty;
                    var location = root.TryGetProperty("InstallLocation", out var l) ? l.GetString() : null;
                    if (!string.IsNullOrWhiteSpace(location) && display.Contains("Kingdom Come", StringComparison.OrdinalIgnoreCase))
                    {
                        candidates.Add((location!, DetectionPlatform.Epic, null, null, "Epic manifest"));
                        found = true;
                    }
                }
                catch
                {
                    // ignore malformed manifest
                }
            }
        }
        sources.Add(found ? "Epic: candidate(s) found" : "Epic: no candidates");
    }

    // ---------------- Conventional ----------------

    private void CollectConventional(List<(string, DetectionPlatform, string?, long?, string)> candidates, List<string> sources)
    {
        sources.Add("Conventional locations: checked");
        try
        {
            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady)
                {
                    continue;
                }
                var root = drive.RootDirectory.FullName;
                foreach (var rel in new[]
                         {
                             Path.Combine("SteamLibrary", "steamapps", "common", "KingdomComeDeliverance"),
                             Path.Combine("Steam", "steamapps", "common", "KingdomComeDeliverance"),
                             Path.Combine("Games", "Kingdom Come Deliverance"),
                             Path.Combine("GOG Games", "Kingdom Come Deliverance"),
                         })
                {
                    candidates.Add((Path.Combine(root, rel), DetectionPlatform.Custom, null, null, "Conventional location"));
                }
            }
        }
        catch
        {
            // ignore drive enumeration failures
        }
    }

    // ---------------- Validation ----------------

    public GameInstallation? ResolveManualPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return null;
        }
        var p = path.Trim().Trim('"');
        if (File.Exists(p))
        {
            p = Path.GetDirectoryName(Path.GetFullPath(p)) ?? p;
        }
        if (!Directory.Exists(p))
        {
            return null;
        }
        p = Path.GetFullPath(p).TrimEnd('\\', '/');
        var leaf = Path.GetFileName(p);
        string root;
        if (leaf.Equals("Win64", StringComparison.OrdinalIgnoreCase) || leaf.Equals("Win64MasterMasterEpicPGO", StringComparison.OrdinalIgnoreCase))
        {
            root = Directory.GetParent(Directory.GetParent(p)?.FullName ?? p)?.FullName ?? p;
        }
        else if (leaf.Equals("Bin", StringComparison.OrdinalIgnoreCase))
        {
            root = Directory.GetParent(p)?.FullName ?? p;
        }
        else
        {
            root = p;
        }
        if (!_fileExists(Path.Combine(root, "Bin", "Win64", "KingdomCome.exe")) &&
            !_fileExists(Path.Combine(root, "Bin", "Win64MasterMasterEpicPGO", "KingdomCome.exe")))
        {
            // Maybe the user picked a folder that contains the game as a direct child.
            var child = Path.Combine(root, "KingdomComeDeliverance");
            if (_fileExists(Path.Combine(child, "Bin", "Win64", "KingdomCome.exe")))
            {
                root = child;
            }
        }
        return TryValidate(root, DetectionPlatform.Custom, "Manual selection", null, null, out _);
    }

    public GameInstallation? TryValidate(string root, DetectionPlatform platform, string source, string? buildId, long? sizeOnDisk, out string reason)
    {
        reason = string.Empty;
        var bin = Path.Combine(root, "Bin", "Win64");
        var exe = Path.Combine(bin, "KingdomCome.exe");
        if (!_fileExists(exe))
        {
            bin = Path.Combine(root, "Bin", "Win64MasterMasterEpicPGO");
            exe = Path.Combine(bin, "KingdomCome.exe");
        }
        if (!_fileExists(exe))
        {
            reason = "KingdomCome.exe not found in Bin\\Win64 or Bin\\Win64MasterMasterEpicPGO.";
            return null;
        }
        var whGame = Path.Combine(bin, "WHGame.dll");
        if (!_fileExists(whGame))
        {
            reason = "WHGame.dll is missing next to KingdomCome.exe (incomplete installation).";
            return null;
        }
        var hasGameData = _directoryExists(Path.Combine(root, "Data")) && (_directoryExists(Path.Combine(root, "Engine")) || _directoryExists(Path.Combine(root, "Localization")) || _directoryExists(Path.Combine(root, "Data")));
        var isSecond = Path.GetFileName(root).Contains("KingdomComeDeliverance2", StringComparison.OrdinalIgnoreCase) ||
                       root.Contains("Kingdom Come Deliverance II", StringComparison.OrdinalIgnoreCase);
        if (!hasGameData)
        {
            reason = "Folder structure is incomplete (Data/Engine folders are missing): this looks like a transferred Bin\\Win64 or a partial copy, not a full local game installation.";
            return null;
        }

        string? exeVersion = null;
        string? productName = null;
        try
        {
            var vi = FileVersionInfo.GetVersionInfo(exe);
            exeVersion = $"{vi.FileVersion}";
            productName = vi.ProductName;
        }
        catch { }
        if (!isSecond && productName is not null &&
            (productName.Contains("Deliverance II", StringComparison.OrdinalIgnoreCase) || productName.Contains("Deliverance 2", StringComparison.OrdinalIgnoreCase)))
        {
            isSecond = true;
        }

        string? version = null;
        var status = CompatibilityStatus.Unknown;
        var statusReason = "Game build could not be matched to a verified KCDDLSS target.";

        // A running game or a busy storage/antivirus filter can make the binaries temporarily unreadable: retry briefly.
        string? coreHash = null;
        string? exeHash = null;
        for (var attempt = 0; attempt < 4; attempt++)
        {
            coreHash = SafeHash(whGame);
            exeHash = SafeHash(exe);
            if (coreHash is not null && exeHash is not null)
            {
                break;
            }
            if (coreHash is not null && KnownGameBuilds.KnownCoreLibrarySha256.ContainsKey(coreHash))
            {
                break;
            }
            if (exeHash is not null && KnownGameBuilds.KnownExecutableSha256.ContainsKey(exeHash))
            {
                break;
            }
            Thread.Sleep(180 * (attempt + 1));
        }
        var coreKnown = coreHash is not null && KnownGameBuilds.KnownCoreLibrarySha256.TryGetValue(coreHash, out var coreLabel);
        var exeKnown = exeHash is not null && KnownGameBuilds.KnownExecutableSha256.ContainsKey(exeHash);

        if (buildId is not null && KnownGameBuilds.SteamBuildIds.TryGetValue(buildId, out var fromManifest))
        {
            version = fromManifest;
        }
        else if (coreKnown || exeKnown)
        {
            version = "1.9.8";
        }
        else if (exeVersion is not null)
        {
            version = exeVersion;
        }

        if (isSecond)
        {
            status = CompatibilityStatus.Unsupported;
            statusReason = "Kingdom Come: Deliverance II is not supported. Only the first game is targeted.";
        }
        else if (version == "1.9.8" && platform == DetectionPlatform.Steam)
        {
            status = CompatibilityStatus.Supported;
            statusReason = "Steam build 1.9.8 (buildid 22623230) — KCDDLSS 2.0.5 target, verified by SHA-256 and hardware tests.";
        }
        else if (version == "1.9.8" && platform != DetectionPlatform.Steam)
        {
            status = CompatibilityStatus.Experimental;
            statusReason = $"{platform} build 1.9.8 — KCDDLSS upstream treats GOG/Epic as experimental.";
        }
        else if (version == "1.9.8")
        {
            status = CompatibilityStatus.Experimental;
            statusReason = "Build 1.9.8 binaries match, but the platform could not be confirmed from Steam metadata.";
        }
        else
        {
            status = CompatibilityStatus.Unknown;
            statusReason = $"Unrecognised game build (file version {exeVersion ?? "unknown"}). KCDDLSS 2.0.5 targets Steam 1.9.8; install is blocked to avoid damage.";
        }

        return new GameInstallation
        {
            RootPath = Path.GetFullPath(root),
            BinDirectory = bin,
            ExecutablePath = exe,
            CoreLibraryPath = whGame,
            Platform = platform,
            GameVersion = version ?? "Unknown",
            BuildId = buildId,
            ExecutableFileVersion = exeVersion,
            Status = status,
            StatusReason = statusReason,
            DetectionSource = source,
            SizeOnDiskBytes = sizeOnDisk,
            IsCompleteStructure = hasGameData,
            IsSecondGame = isSecond,
        };
    }

    private static readonly Dictionary<string, (long Length, DateTime Write, string Hash)> HashCache = new(StringComparer.OrdinalIgnoreCase);

    public static string? SafeHash(string path)
    {
        for (var attempt = 0; attempt < 4; attempt++)
        {
            try
            {
                var info = new FileInfo(path);
                lock (HashCache)
                {
                    if (HashCache.TryGetValue(path, out var cached) && cached.Length == info.Length && cached.Write == info.LastWriteTimeUtc)
                    {
                        return cached.Hash;
                    }
                }
                var hash = Hashing.Sha256Hex(path);
                lock (HashCache)
                {
                    HashCache[path] = (info.Length, info.LastWriteTimeUtc, hash);
                }
                return hash;
            }
            catch
            {
                Thread.Sleep(120 * (attempt + 1));
            }
        }
        return null;
    }

    /// <summary>Reads a Steam/Epic metadata file with shared access and retries (Steam updates manifests while it runs).</summary>
    public static string? TryReadTextShared(string path)
    {
        for (var attempt = 0; attempt < 5; attempt++)
        {
            try
            {
                using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var reader = new StreamReader(fs);
                return reader.ReadToEnd();
            }
            catch (FileNotFoundException)
            {
                return null;
            }
            catch (DirectoryNotFoundException)
            {
                return null;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(120 * (attempt + 1));
            }
        }
        return null;
    }
}
