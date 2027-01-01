using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using KcdNeuralEdition.Core.Configuration;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Core.Profiles;

/// <summary>Persistent definition of a user profile: a base built-in profile plus validated overrides of managed keys.</summary>
public sealed record UserProfileDefinition
{
    public int Schema { get; init; } = 1;
    public required string Key { get; init; }
    public required string Code { get; init; }
    public required string Name { get; init; }
    public required string BaseProfileKey { get; init; }
    public string Description { get; init; } = string.Empty;
    public Dictionary<string, string> Kcddlss { get; init; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, string> Amdnr { get; init; } = new(StringComparer.OrdinalIgnoreCase);
}

/// <summary>
/// CRUD/import/export for custom profiles. Imported profiles can contain only known managed keys with validated values
/// (no arbitrary commands, paths or file names). Files are stored under the application data folder.
/// </summary>
public sealed class UserProfileStore
{
    private const int MaxProfileJsonChars = 64 * 1024;
    private static readonly Regex KeyRegex = new(@"^user-[a-z0-9][a-z0-9\-]{0,48}$", RegexOptions.Compiled);
    private readonly string _directory;
    private readonly ProfileCatalog _baseCatalog;

    public string DirectoryPath => _directory;

    public UserProfileStore(string directory, ProfileCatalog baseCatalog)
    {
        _directory = directory;
        _baseCatalog = baseCatalog;
    }

    public IReadOnlyList<UserProfileDefinition> LoadAll()
    {
        var result = new List<UserProfileDefinition>();
        if (!Directory.Exists(_directory))
        {
            return result;
        }
        foreach (var file in Directory.EnumerateFiles(_directory, "user-*.json").OrderBy(f => f, StringComparer.OrdinalIgnoreCase))
        {
            try
            {
                var text = File.ReadAllText(file);
                var def = JsonUtil.Deserialize<UserProfileDefinition>(text);
                if (def is null || !IsValid(def, out _))
                {
                    continue;
                }
                result.Add(def);
            }
            catch
            {
                // A corrupt user profile file is ignored; it never breaks the built-in catalog.
            }
        }
        return result;
    }

    /// <summary>Builds the effective catalog = embedded profiles + valid user profiles.</summary>
    public ProfileCatalog BuildCatalog()
    {
        var defs = new List<ProfileDefinition>();
        foreach (var user in LoadAll())
        {
            var converted = ToEffectiveProfile(user, out _);
            if (converted is not null)
            {
                defs.Add(converted);
            }
        }
        return _baseCatalog.WithAdditional(defs);
    }

    public ProfileDefinition? ToEffectiveProfile(UserProfileDefinition user, out string? error)
    {
        error = null;
        var baseProfile = _baseCatalog.Find(user.BaseProfileKey);
        if (baseProfile is null)
        {
            error = $"Base profile '{user.BaseProfileKey}' does not exist.";
            return null;
        }
        try
        {
            Dictionary<string, string> kcd;
            if (baseProfile.Backend == GraphicsBackend.Nvidia || baseProfile.Backend == GraphicsBackend.Amd)
            {
                kcd = new Dictionary<string, string>(baseProfile.Kcddlss, StringComparer.OrdinalIgnoreCase);
                foreach (var kv in user.Kcddlss)
                {
                    if (!ConfigGenerator.ManagedKcddlssKeys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
                    {
                        throw new InvalidOperationException($"Key '{kv.Key}' is not a managed KCDDLSS setting.");
                    }
                    kcd[kv.Key] = kv.Value;
                }
                ConfigGenerator.ValidateKcddlssSettings(kcd, baseProfile.Backend);
            }
            else
            {
                throw new InvalidOperationException("Unsupported base backend.");
            }

            var amd = new Dictionary<string, string>(baseProfile.Amdnr, StringComparer.OrdinalIgnoreCase);
            foreach (var kv in user.Amdnr)
            {
                if (!baseProfile.Amdnr.ContainsKey(kv.Key))
                {
                    throw new InvalidOperationException($"Key '{kv.Key}' is not a managed AMDNR setting.");
                }
                amd[kv.Key] = kv.Value;
            }
            if (amd.Count > 0)
            {
                ConfigGenerator.ValidateAmdnrSettings(amd);
            }

            var requiresNr = baseProfile.Backend == GraphicsBackend.Amd
                             && amd.TryGetValue("DlssNr.Enabled", out var nrEnabled)
                             && string.Equals(nrEnabled, "true", StringComparison.OrdinalIgnoreCase);

            return new ProfileDefinition
            {
                Key = user.Key,
                Code = user.Code,
                Name = user.Name,
                Description = string.IsNullOrWhiteSpace(user.Description) ? $"Custom profile based on {baseProfile.Code} ({baseProfile.Name})." : user.Description,
                Backend = baseProfile.Backend,
                IsRecommended = false,
                IsExperimental = false,
                IsCustom = true,
                RequiresNeuralModel = requiresNr,
                RequiresRestart = baseProfile.RequiresRestart,
                FrameGeneration = false,
                RelativeQuality = baseProfile.RelativeQuality,
                RelativeLoad = baseProfile.RelativeLoad,
                Upscaler = baseProfile.Upscaler,
                NeuralRendering = requiresNr ? "Custom Neural Rendering setting" : baseProfile.NeuralRendering,
                KnownLimitations = baseProfile.KnownLimitations,
                Verification = VerificationStatus.NotTested,
                Kcddlss = kcd,
                Amdnr = amd,
                IsInstallableProfile = true,
            };
        }
        catch (InvalidOperationException ex)
        {
            error = ex.Message;
            return null;
        }
    }

    public UserProfileDefinition CreateFromBase(string baseProfileKey, string name, string? description = null)
    {
        var baseProfile = _baseCatalog.Find(baseProfileKey) ?? throw new InvalidOperationException($"Profile '{baseProfileKey}' was not found.");
        if (baseProfile.IsCustom)
        {
            throw new InvalidOperationException("Pick a built-in profile as the base for a new user profile.");
        }
        var cleanName = ValidateName(name);
        var def = new UserProfileDefinition
        {
            Key = NextKey(cleanName),
            Code = NextCode(),
            Name = cleanName,
            BaseProfileKey = baseProfile.Key,
            Description = description ?? $"Custom profile based on {baseProfile.Code} ({baseProfile.Name}).",
            Kcddlss = new Dictionary<string, string>(baseProfile.Kcddlss, StringComparer.OrdinalIgnoreCase),
            Amdnr = new Dictionary<string, string>(baseProfile.Amdnr, StringComparer.OrdinalIgnoreCase),
        };
        Save(def);
        return def;
    }

    public UserProfileDefinition Duplicate(string key, string newName)
    {
        var existing = Get(key);
        var cleanName = ValidateName(newName);
        var copy = existing with
        {
            Key = NextKey(cleanName),
            Code = NextCode(),
            Name = cleanName,
            Kcddlss = new Dictionary<string, string>(existing.Kcddlss, StringComparer.OrdinalIgnoreCase),
            Amdnr = new Dictionary<string, string>(existing.Amdnr, StringComparer.OrdinalIgnoreCase),
        };
        Save(copy);
        return copy;
    }

    public UserProfileDefinition Rename(string key, string newName)
    {
        var existing = Get(key);
        var updated = existing with { Name = ValidateName(newName) };
        Save(updated);
        return updated;
    }

    public void Delete(string key)
    {
        var existing = Get(key);
        var path = PathFor(existing.Key);
        if (File.Exists(path))
        {
            File.Delete(path);
        }
    }

    public UserProfileDefinition Reset(string key)
    {
        var existing = Get(key);
        var baseProfile = _baseCatalog.Find(existing.BaseProfileKey) ?? throw new InvalidOperationException($"Base profile '{existing.BaseProfileKey}' was not found.");
        var reset = existing with
        {
            Kcddlss = new Dictionary<string, string>(baseProfile.Kcddlss, StringComparer.OrdinalIgnoreCase),
            Amdnr = new Dictionary<string, string>(baseProfile.Amdnr, StringComparer.OrdinalIgnoreCase),
        };
        Save(reset);
        return reset;
    }

    public UserProfileDefinition UpdateOverrides(string key, IReadOnlyDictionary<string, string>? kcdOverrides, IReadOnlyDictionary<string, string>? amdOverrides)
    {
        var existing = Get(key);
        var kcd = new Dictionary<string, string>(existing.Kcddlss, StringComparer.OrdinalIgnoreCase);
        if (kcdOverrides is not null)
        {
            foreach (var kv in kcdOverrides)
            {
                if (!ConfigGenerator.ManagedKcddlssKeys.Contains(kv.Key, StringComparer.OrdinalIgnoreCase))
                {
                    throw new InvalidOperationException($"Key '{kv.Key}' is not a managed KCDDLSS setting.");
                }
                kcd[kv.Key] = kv.Value;
            }
        }
        var amd = new Dictionary<string, string>(existing.Amdnr, StringComparer.OrdinalIgnoreCase);
        if (amdOverrides is not null)
        {
            foreach (var kv in amdOverrides)
            {
                if (!_baseCatalog.Find(existing.BaseProfileKey)!.Amdnr.ContainsKey(kv.Key))
                {
                    throw new InvalidOperationException($"Key '{kv.Key}' is not a managed AMDNR setting.");
                }
                amd[kv.Key] = kv.Value;
            }
        }
        var updated = existing with { Kcddlss = kcd, Amdnr = amd };
        Save(updated);
        return updated;
    }

    public string Export(string key)
    {
        var existing = Get(key);
        // Export only overrides relative to the base profile so the file stays portable across base catalog updates.
        var baseProfile = _baseCatalog.Find(existing.BaseProfileKey) ?? throw new InvalidOperationException($"Base profile '{existing.BaseProfileKey}' was not found.");
        var kcd = existing.Kcddlss.Where(kv => !baseProfile.Kcddlss.TryGetValue(kv.Key, out var bv) || !string.Equals(bv, kv.Value, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        var amd = existing.Amdnr.Where(kv => !baseProfile.Amdnr.TryGetValue(kv.Key, out var bv) || !string.Equals(bv, kv.Value, StringComparison.OrdinalIgnoreCase))
            .ToDictionary(kv => kv.Key, kv => kv.Value);
        var export = existing with { Key = "user-export", Code = "USER", Kcddlss = kcd, Amdnr = amd };
        return JsonUtil.Serialize(export);
    }

    public UserProfileDefinition Import(string json)
    {
        if (string.IsNullOrWhiteSpace(json) || json.Length > MaxProfileJsonChars)
        {
            throw new InvalidOperationException("Profile JSON is empty or larger than 64 KB.");
        }
        UserProfileDefinition? incoming;
        try
        {
            incoming = JsonUtil.Deserialize<UserProfileDefinition>(json);
        }
        catch (JsonException ex)
        {
            throw new InvalidOperationException("Profile JSON is not valid: " + ex.Message);
        }
        if (incoming is null || incoming.Schema != 1)
        {
            throw new InvalidOperationException("Unsupported profile schema (expected schema 1).");
        }
        var baseProfile = _baseCatalog.Find(incoming.BaseProfileKey) ?? throw new InvalidOperationException($"Imported profile refers to unknown base profile '{incoming.BaseProfileKey}'.");
        if (baseProfile.IsCustom)
        {
            throw new InvalidOperationException("Imported profile must be based on a built-in profile.");
        }
        var name = ValidateName(string.IsNullOrWhiteSpace(incoming.Name) ? "Imported profile" : incoming.Name);
        var candidate = incoming with
        {
            Key = NextKey(name),
            Code = NextCode(),
            Name = name,
            Kcddlss = new Dictionary<string, string>(incoming.Kcddlss, StringComparer.OrdinalIgnoreCase),
            Amdnr = new Dictionary<string, string>(incoming.Amdnr, StringComparer.OrdinalIgnoreCase),
        };
        if (ToEffectiveProfile(candidate, out var error) is null)
        {
            throw new InvalidOperationException("Imported profile is invalid: " + error);
        }
        Save(candidate);
        return candidate;
    }

    public IReadOnlyList<string> PreviewChanges(UserProfileDefinition user)
    {
        var changes = new List<string>();
        var baseProfile = _baseCatalog.Find(user.BaseProfileKey);
        if (baseProfile is null)
        {
            return changes;
        }
        foreach (var kv in baseProfile.Kcddlss)
        {
            if (user.Kcddlss.TryGetValue(kv.Key, out var v) && !string.Equals(v, kv.Value, StringComparison.OrdinalIgnoreCase))
            {
                changes.Add($"{kv.Key}: {kv.Value} -> {v}");
            }
        }
        foreach (var kv in baseProfile.Amdnr)
        {
            if (user.Amdnr.TryGetValue(kv.Key, out var v) && !string.Equals(v, kv.Value, StringComparison.OrdinalIgnoreCase) && !ValuesEquivalent(v, kv.Value))
            {
                changes.Add($"{kv.Key}: {kv.Value} -> {v}");
            }
        }
        return changes;
    }

    public UserProfileDefinition Get(string key)
    {
        if (!KeyRegex.IsMatch(key ?? string.Empty))
        {
            throw new InvalidOperationException("Invalid user profile key.");
        }
        var path = PathFor(key!);
        if (!File.Exists(path))
        {
            throw new InvalidOperationException($"User profile '{key}' was not found.");
        }
        var def = JsonUtil.Deserialize<UserProfileDefinition>(File.ReadAllText(path)) ?? throw new InvalidOperationException("User profile file is invalid.");
        if (!IsValid(def, out var error))
        {
            throw new InvalidOperationException(error);
        }
        return def;
    }

    private bool IsValid(UserProfileDefinition def, out string? error)
    {
        error = null;
        if (def.Schema != 1 || !KeyRegex.IsMatch(def.Key ?? string.Empty) || string.IsNullOrWhiteSpace(def.Name) || string.IsNullOrWhiteSpace(def.BaseProfileKey))
        {
            error = "User profile has invalid schema, key or name.";
            return false;
        }
        if (!string.Equals(Path.GetFileName(PathFor(def.Key!)), def.Key + ".json", StringComparison.OrdinalIgnoreCase))
        {
            error = "Invalid profile key.";
            return false;
        }
        if (ToEffectiveProfile(def, out error) is null)
        {
            return false;
        }
        return true;
    }

    private void Save(UserProfileDefinition def)
    {
        if (!IsValid(def, out var error))
        {
            throw new InvalidOperationException(error ?? "Invalid user profile.");
        }
        Directory.CreateDirectory(_directory);
        JsonUtil.SaveFile(PathFor(def.Key), def);
    }

    private string PathFor(string key) => Path.Combine(_directory, key + ".json");

    private static string ValidateName(string? name)
    {
        var clean = (name ?? string.Empty).Trim();
        if (clean.Length < 1 || clean.Length > 60)
        {
            throw new InvalidOperationException("Profile name must contain 1 to 60 characters.");
        }
        if (clean.Any(char.IsControl))
        {
            throw new InvalidOperationException("Profile name contains control characters.");
        }
        return clean;
    }

    private string NextKey(string name)
    {
        var slug = Slug(name);
        var existing = new HashSet<string>(LoadAll().Select(u => u.Key), StringComparer.OrdinalIgnoreCase);
        var candidate = "user-" + slug;
        var i = 2;
        while (existing.Contains(candidate) || KeyRegex.IsMatch(candidate) == false)
        {
            candidate = "user-" + slug + "-" + i++;
        }
        return candidate;
    }

    private string NextCode()
    {
        var used = new HashSet<string>(_baseCatalog.Profiles.Select(p => p.Code), StringComparer.OrdinalIgnoreCase);
        used.UnionWith(LoadAll().Select(u => u.Code));
        for (var i = 1; i < 1000; i++)
        {
            var code = $"USER-{i:00}";
            if (!used.Contains(code))
            {
                return code;
            }
        }
        return "USER-" + Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
    }

    private static string Slug(string name)
    {
        var map = new Dictionary<char, string>
        {
            ['а'] = "a", ['б'] = "b", ['в'] = "v", ['г'] = "g", ['д'] = "d", ['е'] = "e", ['ё'] = "e", ['ж'] = "zh", ['з'] = "z",
            ['и'] = "i", ['й'] = "y", ['к'] = "k", ['л'] = "l", ['м'] = "m", ['н'] = "n", ['о'] = "o", ['п'] = "p", ['р'] = "r",
            ['с'] = "s", ['т'] = "t", ['у'] = "u", ['ф'] = "f", ['х'] = "h", ['ц'] = "ts", ['ч'] = "ch", ['ш'] = "sh", ['щ'] = "sch",
            ['ъ'] = "", ['ы'] = "y", ['ь'] = "", ['э'] = "e", ['ю'] = "yu", ['я'] = "ya",
        };
        var sb = new StringBuilder();
        foreach (var ch in name.ToLowerInvariant())
        {
            if (ch is >= 'a' and <= 'z' or >= '0' and <= '9')
            {
                sb.Append(ch);
            }
            else if (map.TryGetValue(ch, out var mapped))
            {
                sb.Append(mapped);
            }
            else if (sb.Length > 0 && sb[^1] != '-')
            {
                sb.Append('-');
            }
            if (sb.Length >= 36)
            {
                break;
            }
        }
        var slug = sb.ToString().Trim('-');
        return slug.Length == 0 ? "profile" : slug;
    }

    private static bool ValuesEquivalent(string a, string b)
    {
        if (string.Equals(a, b, StringComparison.OrdinalIgnoreCase)) return true;
        return double.TryParse(a, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var da)
               && double.TryParse(b, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var db)
               && Math.Abs(da - db) < 1e-6;
    }
}
