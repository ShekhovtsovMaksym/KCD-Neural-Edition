using System.Text.Json;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Resources;

namespace KcdNeuralEdition.Core.Localization;

/// <summary>Centralized localization resources (English, Russian, French). UI and CLI read strings only from here.</summary>
public sealed class LocalizationService
{
    public static readonly string[] SupportedCultures = ["en", "ru", "fr"];
    public const string DefaultCulture = "en";

    private readonly Dictionary<string, Dictionary<string, string>> _catalogs = new(StringComparer.OrdinalIgnoreCase);
    private string _currentCulture = DefaultCulture;

    public event EventHandler? CultureChanged;

    public string CurrentCulture => _currentCulture;

    public LocalizationService()
    {
        foreach (var culture in EmbeddedResources.ListLocalizationCultures())
        {
            var json = EmbeddedResources.LocalizationJson(culture);
            var dict = JsonSerializer.Deserialize<Dictionary<string, string>>(json, JsonUtil.Options) ?? [];
            _catalogs[culture] = new Dictionary<string, string>(dict, StringComparer.OrdinalIgnoreCase);
        }
        if (!_catalogs.ContainsKey(DefaultCulture))
        {
            _catalogs[DefaultCulture] = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        }
    }

    public static string NormalizeCulture(string? culture)
    {
        if (string.IsNullOrWhiteSpace(culture))
        {
            return DefaultCulture;
        }
        var c = culture.Trim().ToLowerInvariant();
        if (c.StartsWith("ru")) return "ru";
        if (c.StartsWith("fr")) return "fr";
        if (c.StartsWith("en")) return "en";
        return DefaultCulture;
    }

    public void SetCulture(string? culture)
    {
        var normalized = NormalizeCulture(culture);
        if (!_catalogs.ContainsKey(normalized))
        {
            normalized = DefaultCulture;
        }
        if (_currentCulture != normalized)
        {
            _currentCulture = normalized;
            CultureChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Get(string key) => Get(_currentCulture, key);

    public string Get(string culture, string key)
    {
        if (_catalogs.TryGetValue(culture, out var cat) && cat.TryGetValue(key, out var value))
        {
            return value;
        }
        if (_catalogs[DefaultCulture].TryGetValue(key, out var fallback))
        {
            return fallback;
        }
        return key;
    }

    public string Format(string key, params object[] args)
    {
        var template = Get(key);
        try
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, template, args);
        }
        catch (FormatException)
        {
            return template;
        }
    }

    public IReadOnlyDictionary<string, string> GetCatalog(string culture)
        => _catalogs.TryGetValue(culture, out var c) ? c : _catalogs[DefaultCulture];

    public string this[string key] => Get(key);

    public IReadOnlyList<string> AvailableCultures => _catalogs.Keys.OrderBy(k => k).ToList();
}
