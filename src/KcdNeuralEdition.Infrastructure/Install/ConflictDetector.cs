using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;

namespace KcdNeuralEdition.Infrastructure.Install;

/// <summary>Detects conflicting proxy DLLs, ASI plugins and graphics mods. Known file names are not enough: ownership is decided by SHA-256.</summary>
public sealed class ConflictDetector
{
    private readonly IReadOnlyDictionary<string, string> _knownHashes;

    public ConflictDetector(IReadOnlyDictionary<string, string>? knownHashes = null)
    {
        _knownHashes = knownHashes ?? KnownFileHashes;
    }

    public static readonly IReadOnlyDictionary<string, string> KnownFileHashes = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["KCDDLSS.asi"] = "a8cd4366bc0f455734b070191158624b04f75cfc5ca565eff75709fb4047477c",   // KCDDLSS 2.0.5
        ["version.dll"] = "57ec56390c92a18b82f58855e63c93985e254d1e29d5f75cbc28dc08f96c8a12",   // Ultimate ASI Loader 10.0.2 (KCDDLSS package)
        ["nvngx_dlss.dll"] = "3975567b8943c53acce397f2b72380092f84f162d00b0d2c7d08a1025c563983", // NVIDIA DLSS 310.9.1 (NVIDIA official release)
        [@"AMDNR\OptiScaler.dll"] = "09402ef79741bd456297233c56922ef893a1b9d19b7b4037bc1287930d057538", // AMDNR 0.3.5.8.32
        [@"AMDNR\MochizukiNrRuntime.dll"] = "73efacbf477dac801b74c984e0d19c73c2804216f6437733eb171a3cb978a18f", // Mochi 0.1.1
    };

    public static readonly string[] ProxyDllNames = ["version.dll", "dxgi.dll", "d3d11.dll", "d3d12.dll", "winmm.dll", "winhttp.dll", "dinput8.dll", "nvngx.dll", "OptiScaler.dll"];

    private static readonly string[] KnownFileNames = ["KCDDLSS.asi", "version.dll", "nvngx_dlss.dll"];

    public IReadOnlyList<ConflictInfo> Detect(GameInstallation game, GraphicsBackend targetBackend, InstallManifest? ownManifest)
    {
        var conflicts = new List<ConflictInfo>();
        if (!Directory.Exists(game.BinDirectory))
        {
            return conflicts;
        }
        var ownedPaths = new HashSet<string>(ownManifest?.Files.Select(f => f.RelativePath) ?? [], StringComparer.OrdinalIgnoreCase);

        // Proxy / loader DLLs
        foreach (var proxy in ProxyDllNames)
        {
            var path = Path.Combine(game.BinDirectory, proxy);
            if (!File.Exists(path))
            {
                continue;
            }
            var rel = proxy;
            if (ownedPaths.Contains(rel))
            {
                continue;
            }
            var hash = Hashing.Sha256Hex(path);
            if (_knownHashes.TryGetValue(rel, out var knownHash) && string.Equals(hash, knownHash, StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.KnownCompatibleComponent,
                    RelativePath = rel,
                    Description = $"Existing {proxy} is a known component (KCDDLSS / Ultimate ASI Loader 10.0.2). It can be adopted: a backup is created before management begins.",
                    DetectedComponent = "KCDDLSS 2.0.5 / Ultimate ASI Loader 10.0.2",
                    IsBlocking = false,
                    CanAdopt = true,
                    ResolutionOptions = ["adopt", "abort"],
                    CurrentSha256 = hash,
                });
            }
            else
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.UnknownProxyDll,
                    RelativePath = rel,
                    Description = $"Unknown {proxy} found (SHA-256 {hash[..12]}...). It may belong to ReShade, Special K, ENB, another ASI loader or a mod. KCD Neural Edition will not overwrite or delete it.",
                    IsBlocking = true,
                    CanAdopt = false,
                    ResolutionOptions = ["abort"],
                    CurrentSha256 = hash,
                });
            }
        }

        // KCDDLSS.asi with an unknown version
        var kcddlssPath = Path.Combine(game.BinDirectory, "KCDDLSS.asi");
        if (File.Exists(kcddlssPath) && !ownedPaths.Contains("KCDDLSS.asi"))
        {
            var hash = Hashing.Sha256Hex(kcddlssPath);
            if (!string.Equals(hash, _knownHashes["KCDDLSS.asi"], StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.UnknownKcddlssVersion,
                    RelativePath = "KCDDLSS.asi",
                    Description = $"An unknown KCDDLSS.asi version is already installed (SHA-256 {hash[..12]}...). Only KCDDLSS 2.0.5 is verified by this release.",
                    IsBlocking = true,
                    CanAdopt = false,
                    ResolutionOptions = ["abort"],
                    CurrentSha256 = hash,
                });
            }
        }
        if (File.Exists(kcddlssPath) && !ownedPaths.Contains("KCDDLSS.asi"))
        {
            var hash = Hashing.Sha256Hex(kcddlssPath);
            if (string.Equals(hash, _knownHashes["KCDDLSS.asi"], StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.KnownCompatibleComponent,
                    RelativePath = "KCDDLSS.asi",
                    Description = "KCDDLSS 2.0.5 is already present (for example from an earlier manual installation). It can be adopted with a backup.",
                    DetectedComponent = "KCDDLSS 2.0.5",
                    IsBlocking = false,
                    CanAdopt = true,
                    ResolutionOptions = ["adopt", "abort"],
                    CurrentSha256 = hash,
                });
            }
        }

        // nvngx_dlss.dll outside NVIDIA ownership: warn only when unknown
        var dlssPath = Path.Combine(game.BinDirectory, "nvngx_dlss.dll");
        if (File.Exists(dlssPath) && !ownedPaths.Contains("nvngx_dlss.dll"))
        {
            var hash = Hashing.Sha256Hex(dlssPath);
            if (!string.Equals(hash, _knownHashes["nvngx_dlss.dll"], StringComparison.OrdinalIgnoreCase))
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.UnknownProxyDll,
                    RelativePath = "nvngx_dlss.dll",
                    Description = $"A different nvngx_dlss.dll is already present (SHA-256 {hash[..12]}...). It will not be overwritten.",
                    IsBlocking = targetBackend == GraphicsBackend.Nvidia,
                    CanAdopt = false,
                    ResolutionOptions = ["abort"],
                    CurrentSha256 = hash,
                });
            }
        }

        // Other ASI plugins
        foreach (var asi in Directory.EnumerateFiles(game.BinDirectory, "*.asi"))
        {
            var name = Path.GetFileName(asi);
            if (string.Equals(name, "KCDDLSS.asi", StringComparison.OrdinalIgnoreCase) || ownedPaths.Contains(name))
            {
                continue;
            }
            conflicts.Add(new ConflictInfo
            {
                Kind = ConflictKind.UnknownAsiPlugin,
                RelativePath = name,
                Description = $"Another ASI plugin is present: {name}. It will not be modified. If it also hooks rendering it may conflict with KCDDLSS.",
                IsBlocking = false,
                CanAdopt = true,
                ResolutionOptions = ["continue"],
                CurrentSha256 = Hashing.Sha256Hex(asi),
            });
        }

        // Third-party graphics mods (informational / blocking only when they occupy a proxy name, already handled above)
        var modsDir = Path.Combine(game.RootPath, "Mods");
        if (Directory.Exists(modsDir))
        {
            var modNames = Directory.GetDirectories(modsDir).Select(Path.GetFileName).Where(n => !string.IsNullOrEmpty(n)).ToList();
            var suspicious = modNames.Where(n => n is not null && System.Text.RegularExpressions.Regex.IsMatch(n!, "clarity|reshade|enb|specialk", System.Text.RegularExpressions.RegexOptions.IgnoreCase)).ToList();
            if (suspicious.Count > 0)
            {
                conflicts.Add(new ConflictInfo
                {
                    Kind = ConflictKind.ThirdPartyGraphicsMod,
                    RelativePath = "Mods\\" + suspicious[0],
                    Description = $"Graphics mod folder(s) detected: {string.Join(", ", suspicious)}. They are left untouched; visual or capture conflicts are possible.",
                    IsBlocking = false,
                    CanAdopt = true,
                    ResolutionOptions = ["continue"],
                });
            }
        }
        if (Directory.Exists(Path.Combine(game.RootPath, "reshade-shaders")) || File.Exists(Path.Combine(game.RootPath, "ReShade.ini")))
        {
            conflicts.Add(new ConflictInfo
            {
                Kind = ConflictKind.ThirdPartyGraphicsMod,
                RelativePath = "ReShade",
                Description = "ReShade configuration detected. It is left untouched; a proxy DLL conflict would be reported separately.",
                IsBlocking = false,
                CanAdopt = true,
                ResolutionOptions = ["continue"],
            });
        }
        if (File.Exists(Path.Combine(game.BinDirectory, "enbseries.ini")) || Directory.Exists(Path.Combine(game.RootPath, "enbseries")))
        {
            conflicts.Add(new ConflictInfo
            {
                Kind = ConflictKind.ThirdPartyGraphicsMod,
                RelativePath = "ENB",
                Description = "ENB files detected. ENB is normally incompatible with loading an external DXGI/ASI pipeline; no ENB file is modified.",
                IsBlocking = false,
                CanAdopt = true,
                ResolutionOptions = ["continue"],
            });
        }

        return conflicts;
    }

    /// <summary>Quick check used by diagnostics: lists present proxy-like files and their ownership.</summary>
    public IReadOnlyList<ConflictInfo> Scan(GameInstallation game) => Detect(game, GraphicsBackend.None, null);
}
