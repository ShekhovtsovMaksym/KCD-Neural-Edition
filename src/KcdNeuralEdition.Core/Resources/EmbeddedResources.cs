using System.Reflection;
using System.Text;

namespace KcdNeuralEdition.Core.Resources;

public static class EmbeddedResources
{
    private const string Prefix = "KcdNeuralEdition.Resources.";
    private static readonly Assembly Assembly = typeof(EmbeddedResources).Assembly;

    public static string ReadText(string logicalSuffix)
    {
        var fullName = Prefix + logicalSuffix;
        using var stream = Assembly.GetManifestResourceStream(fullName)
            ?? throw new InvalidOperationException($"Embedded resource '{fullName}' was not found. Available: {string.Join(", ", Assembly.GetManifestResourceNames())}");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }

    public static bool Exists(string logicalSuffix) => Assembly.GetManifestResourceInfo(Prefix + logicalSuffix) is not null;

    public static IReadOnlyList<string> ListLocalizationCultures()
        => Assembly.GetManifestResourceNames()
            .Where(n => n.StartsWith(Prefix + "localization.", StringComparison.Ordinal))
            .Select(n => Path.GetFileNameWithoutExtension(n[(Prefix + "localization.").Length..]))
            .OrderBy(n => n, StringComparer.Ordinal)
            .ToList();

    public static string CatalogJson => ReadText("catalog.json");
    public static string ComponentsJson => ReadText("components.json");
    public static string LocalizationJson(string culture) => ReadText($"localization.{culture}.json");
}
