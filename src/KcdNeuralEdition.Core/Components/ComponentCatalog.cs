using System.Text.Json;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Resources;
using KcdNeuralEdition.Core.Security;

namespace KcdNeuralEdition.Core.Components;

public sealed class ComponentCatalog
{
    private readonly Dictionary<string, ComponentDefinition> _byId;
    private readonly Dictionary<string, UserProvidedArtifact> _userArtifacts;

    public IReadOnlyList<ComponentDefinition> Components { get; }

    private ComponentCatalog(IReadOnlyList<ComponentDefinition> components, Dictionary<string, UserProvidedArtifact> artifacts)
    {
        Components = components;
        _byId = components.ToDictionary(c => c.Id, StringComparer.OrdinalIgnoreCase);
        _userArtifacts = artifacts;
    }

    public static ComponentCatalog LoadEmbedded() => Load(EmbeddedResources.ComponentsJson);

    public static ComponentCatalog Load(string json)
    {
        var file = JsonUtil.Deserialize<ComponentCatalogFile>(json) ?? throw new InvalidOperationException("Component manifest JSON is invalid.");
        var artifacts = new Dictionary<string, UserProvidedArtifact>(StringComparer.OrdinalIgnoreCase);
        var components = new List<ComponentDefinition>();
        foreach (var raw in file.Components)
        {
            // Re-parse to pick up the optional userProvidedArtifact object.
            components.Add(raw);
        }
        // The optional userProvidedArtifact is stored as a sibling property in components.json.
        using var doc = System.Text.Json.JsonDocument.Parse(json, new System.Text.Json.JsonDocumentOptions { CommentHandling = System.Text.Json.JsonCommentHandling.Skip, AllowTrailingCommas = true });
        foreach (var element in doc.RootElement.GetProperty("components").EnumerateArray())
        {
            if (element.TryGetProperty("userProvidedArtifact", out var art) && art.ValueKind == System.Text.Json.JsonValueKind.Object)
            {
                var artifact = art.Deserialize<UserProvidedArtifact>(JsonUtil.Options);
                if (artifact is not null)
                {
                    artifacts[artifact.Id] = artifact;
                }
            }
        }

        var catalog = new ComponentCatalog(components, artifacts);
        ComponentManifestValidator.Validate(catalog);
        return catalog;
    }

    public ComponentDefinition Get(string id) => _byId.TryGetValue(id, out var c) ? c : throw new KeyNotFoundException($"Component '{id}' is not in the manifest.");

    public bool TryGet(string id, out ComponentDefinition definition) => _byId.TryGetValue(id, out definition!);

    public UserProvidedArtifact? GetUserArtifact(string componentId) => _userArtifacts.TryGetValue(componentId, out var a) ? a : null;

    public IReadOnlyList<UserProvidedArtifact> UserArtifacts => _userArtifacts.Values.ToList();
}

public static class ComponentManifestValidator
{
    public static void Validate(ComponentCatalog catalog)
    {
        var errors = new List<string>();
        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var c in catalog.Components)
        {
            if (string.IsNullOrWhiteSpace(c.Id) || !ids.Add(c.Id))
            {
                errors.Add($"Duplicate or empty component id '{c.Id}'.");
                continue;
            }
            if (string.IsNullOrWhiteSpace(c.Name) || string.IsNullOrWhiteSpace(c.Version))
            {
                errors.Add($"{c.Id}: name and version are required.");
            }
            if (string.IsNullOrWhiteSpace(c.Author) || string.IsNullOrWhiteSpace(c.ProjectUrl))
            {
                errors.Add($"{c.Id}: author and project URL are required.");
            }

            var needsArchive = c.AcquisitionMethod == AcquisitionMethod.OfficialDownload;
            if (needsArchive)
            {
                if (string.IsNullOrWhiteSpace(c.DownloadUrl) || !Uri.TryCreate(c.DownloadUrl, UriKind.Absolute, out var uri) || uri.Scheme != "https")
                {
                    errors.Add($"{c.Id}: OfficialDownload requires an https downloadUrl.");
                }
                if (string.IsNullOrWhiteSpace(c.ArchiveName))
                {
                    errors.Add($"{c.Id}: archiveName is required.");
                }
                if (c.SizeBytes <= 0)
                {
                    errors.Add($"{c.Id}: sizeBytes must be positive.");
                }
                if (!Hashing.IsValidSha256(c.Sha256))
                {
                    errors.Add($"{c.Id}: a real 64-hex SHA-256 is required (no placeholder checksums).");
                }
                if (c.Files.Count == 0)
                {
                    errors.Add($"{c.Id}: at least one extraction rule is required.");
                }
            }
            else
            {
                if (!string.IsNullOrWhiteSpace(c.DownloadUrl))
                {
                    errors.Add($"{c.Id}: non-download acquisition methods must not define a downloadUrl.");
                }
            }

            foreach (var dep in c.Dependencies)
            {
                if (!ids.Contains(dep) && !catalog.Components.Any(x => string.Equals(x.Id, dep, StringComparison.OrdinalIgnoreCase)))
                {
                    errors.Add($"{c.Id}: dependency '{dep}' does not exist.");
                }
            }

            foreach (var f in c.Files)
            {
                if (string.IsNullOrWhiteSpace(f.FromPrefix) && string.IsNullOrWhiteSpace(f.ArchivePath))
                {
                    errors.Add($"{c.Id}: file rule needs archivePath or fromPrefix.");
                }
                if (!string.IsNullOrWhiteSpace(f.ArchivePath) && string.IsNullOrWhiteSpace(f.Destination))
                {
                    errors.Add($"{c.Id}: file rule for '{f.ArchivePath}' has no destination.");
                }
                if (!string.IsNullOrWhiteSpace(f.FromPrefix) && string.IsNullOrWhiteSpace(f.DestinationPrefix))
                {
                    errors.Add($"{c.Id}: prefix rule needs destinationPrefix.");
                }
                if (f.Sha256 is not null && !Hashing.IsValidSha256(f.Sha256))
                {
                    errors.Add($"{c.Id}: invalid sha256 for '{f.ArchivePath}'.");
                }
            }
        }

        foreach (var c in catalog.Components)
        {
            foreach (var dep in c.Dependencies)
            {
                if (!ids.Contains(dep))
                {
                    errors.Add($"{c.Id}: dependency '{dep}' does not exist.");
                }
            }
        }

        if (errors.Count > 0)
        {
            throw new InvalidOperationException("Component manifest validation failed: " + string.Join(" | ", errors));
        }
    }
}
