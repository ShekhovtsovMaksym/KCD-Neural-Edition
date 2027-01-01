using System.Security.Cryptography;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;
using SharpCompress.Archives;

namespace KcdNeuralEdition.Infrastructure.Components;

public sealed class ArchiveIntegrityException : Exception
{
    public ArchiveIntegrityException(string message) : base(message) { }
}

public sealed record StagedFile
{
    public required string ComponentId { get; init; }
    public required string RelativePath { get; init; }
    public required string StagedPath { get; init; }
    public required string Sha256 { get; init; }
    public long SizeBytes { get; init; }
}

public sealed record ExtractionPlanEntry
{
    public required string EntryKey { get; init; }
    public required string DestinationRelative { get; init; }
    public string? ExpectedSha256 { get; init; }
    public long? ExpectedSize { get; init; }
    public string? FixedDestination { get; init; }
}

/// <summary>Safe selective archive extraction (zip / 7z). Never trusts entry paths and never executes anything.</summary>
public static class ArchiveExtractor
{
    private const long MaxSingleEntryBytes = 3L * 1024 * 1024 * 1024;
    /// <summary>Upper bound for all bytes extracted from one archive (zip-bomb guard). The largest official component
    /// (AMDNR 0.3.5.8.32) expands to several GB, well below this ceiling.</summary>
    public const long MaxTotalExtractedBytes = 24L * 1024 * 1024 * 1024;

    /// <summary>Lists entries that match the component rules without extracting anything.</summary>
    public static IReadOnlyList<ExtractionPlanEntry> PlanEntries(string archivePath, IReadOnlyList<ArchiveFileRule> rules)
    {
        using var archive = ArchiveFactory.Open(archivePath);
        var entries = archive.Entries.Where(e => !e.IsDirectory && e.Key is not null).ToList();
        return Match(entries.Select(e => (e.Key!, (long?)e.Size)).ToList(), rules);
    }

    private static IReadOnlyList<ExtractionPlanEntry> Match(IReadOnlyList<(string Key, long? Size)> entries, IReadOnlyList<ArchiveFileRule> rules)
    {
        var normalized = entries
            .Select(e => (Safe: PathSafety.NormalizeArchiveEntry(e.Key), Raw: e.Key, e.Size))
            .Where(e => e.Safe is not null)
            .Select(e => (Safe: e.Safe!, Raw: e.Raw, Size: e.Size))
            .ToList();

        var plan = new List<ExtractionPlanEntry>();
        var matchedKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var destinations = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        void AddPlanned(ExtractionPlanEntry entry)
        {
            var normalizedDest = PathSafety.NormalizeArchiveEntry(entry.DestinationRelative)
                ?? throw new ArchiveIntegrityException($"Unsafe destination path '{entry.DestinationRelative}'.");
            if (destinations.TryGetValue(normalizedDest, out var otherEntry) && !string.Equals(otherEntry, entry.EntryKey, StringComparison.OrdinalIgnoreCase))
            {
                throw new ArchiveIntegrityException($"Archive entries '{otherEntry}' and '{entry.EntryKey}' map to the same destination '{normalizedDest}'.");
            }
            destinations[normalizedDest] = entry.EntryKey;
            plan.Add(entry with { DestinationRelative = normalizedDest });
        }
        foreach (var rule in rules)
        {
            if (!string.IsNullOrWhiteSpace(rule.FromPrefix) || rule.ArchivePath.Length == 0)
            {
                var prefix = (rule.FromPrefix ?? string.Empty) == "*" ? string.Empty : (rule.FromPrefix ?? string.Empty).Replace('\\', '/').Trim('/');
                foreach (var e in normalized)
                {
                    if (prefix.Length > 0 && !e.Safe.StartsWith(prefix + "/", StringComparison.OrdinalIgnoreCase))
                    {
                        continue;
                    }
                    if (!matchedKeys.Add(e.Safe))
                    {
                        continue;
                    }
                    var remainder = e.Safe[(prefix.Length == 0 ? 0 : prefix.Length + 1)..];
                    if (remainder.Length == 0)
                    {
                        continue;
                    }
                    var dest = string.IsNullOrWhiteSpace(rule.DestinationPrefix) ? remainder : rule.DestinationPrefix.TrimEnd('/') + "/" + remainder;
                    AddPlanned(new ExtractionPlanEntry { EntryKey = e.Safe, DestinationRelative = dest, ExpectedSha256 = rule.Sha256 });
                }
            }
            else
            {
                var wanted = PathSafety.NormalizeArchiveEntry(rule.ArchivePath);
                if (wanted is null)
                {
                    throw new ArchiveIntegrityException($"Unsafe archive path in manifest rule: '{rule.ArchivePath}'.");
                }
                var hit = normalized.FirstOrDefault(e => string.Equals(e.Safe, wanted, StringComparison.OrdinalIgnoreCase));
                if (hit.Safe is null)
                {
                    throw new ArchiveIntegrityException($"Archive entry '{rule.ArchivePath}' was not found in the archive.");
                }
                if (!matchedKeys.Add(hit.Safe))
                {
                    continue;
                }
                var dest = PathSafety.NormalizeArchiveEntry(rule.Destination);
                if (dest is null)
                {
                    throw new ArchiveIntegrityException($"Unsafe destination in manifest rule: '{rule.Destination}'.");
                }
                AddPlanned(new ExtractionPlanEntry
                {
                    EntryKey = hit.Safe,
                    DestinationRelative = dest,
                    ExpectedSha256 = rule.Sha256,
                    ExpectedSize = rule.SizeBytes,
                    FixedDestination = dest,
                });
            }
        }
        return plan;
    }

    /// <summary>Extracts only the files covered by manifest rules into <paramref name="stagingRoot"/>. Verifies every fixed SHA-256.</summary>
    public static IReadOnlyList<StagedFile> ExtractSelected(string archivePath, ComponentDefinition component, string stagingRoot, CancellationToken ct = default)
    {
        var result = new List<StagedFile>();
        Directory.CreateDirectory(stagingRoot);
        using var archive = ArchiveFactory.Open(archivePath);
        var entries = archive.Entries.Where(e => !e.IsDirectory && e.Key is not null).ToList();

        // Reject any archive that contains unsafe entry names at all (defence in depth) before extracting a single byte.
        foreach (var entry in entries)
        {
            if (PathSafety.NormalizeArchiveEntry(entry.Key) is null)
            {
                throw new ArchiveIntegrityException($"Archive contains an unsafe entry path: '{entry.Key}'.");
            }
        }

        var plan = Match(entries.Select(e => (e.Key!, (long?)e.Size)).ToList(), component.Files);
        var planByKey = plan.ToDictionary(p => p.EntryKey, StringComparer.OrdinalIgnoreCase);
        Directory.CreateDirectory(stagingRoot);
        long totalExtractedBytes = 0;

        foreach (var entry in entries)
        {
            ct.ThrowIfCancellationRequested();
            var safeKey = PathSafety.NormalizeArchiveEntry(entry.Key);
            if (safeKey is null || !planByKey.TryGetValue(safeKey, out var p))
            {
                continue;
            }
            if (entry.Size > MaxSingleEntryBytes)
            {
                throw new ArchiveIntegrityException($"Archive entry '{entry.Key}' exceeds the maximum allowed size.");
            }
            var destPath = PathSafety.CombineUnderRoot(stagingRoot, p.DestinationRelative.Replace('/', Path.DirectorySeparatorChar));
            Directory.CreateDirectory(Path.GetDirectoryName(destPath)!);
            string sha;
            long size = 0;
            using (var input = entry.OpenEntryStream())
            using (var output = new FileStream(destPath, FileMode.Create, FileAccess.Write, FileShare.None))
            using (var hasher = IncrementalHash.CreateHash(HashAlgorithmName.SHA256))
            {
                var buffer = new byte[1024 * 128];
                int read;
                while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, read);
                    hasher.AppendData(buffer, 0, read);
                    size += read;
                    if (size > MaxSingleEntryBytes)
                    {
                        throw new ArchiveIntegrityException($"Archive entry '{entry.Key}' is larger than allowed.");
                    }
                    if (totalExtractedBytes + size > MaxTotalExtractedBytes)
                    {
                        TryDelete(destPath);
                        throw new ArchiveIntegrityException("Archive expands beyond the maximum allowed total size.");
                    }
                }
                sha = Convert.ToHexString(hasher.GetHashAndReset()).ToLowerInvariant();
            }
            totalExtractedBytes += size;

            if (p.ExpectedSha256 is not null)
            {
                if (!string.Equals(sha, Hashing.NormalizeSha256(p.ExpectedSha256), StringComparison.OrdinalIgnoreCase))
                {
                    TryDelete(destPath);
                    throw new ArchiveIntegrityException($"SHA-256 mismatch for extracted file '{p.DestinationRelative}' (archive entry '{entry.Key}').");
                }
                if (p.ExpectedSize is not null && p.ExpectedSize != size)
                {
                    TryDelete(destPath);
                    throw new ArchiveIntegrityException($"Size mismatch for extracted file '{p.DestinationRelative}'.");
                }
            }
            result.Add(new StagedFile
            {
                ComponentId = component.Id,
                RelativePath = p.DestinationRelative.Replace('/', '\\'),
                StagedPath = destPath,
                Sha256 = sha,
                SizeBytes = size,
            });
        }

        // Every planned file must have been extracted.
        var extracted = new HashSet<string>(result.Select(r => r.RelativePath.Replace('\\', '/')), StringComparer.OrdinalIgnoreCase);
        var missing = plan.Where(p => !extracted.Contains(p.DestinationRelative)).Select(p => p.DestinationRelative).ToList();
        if (missing.Count > 0)
        {
            throw new ArchiveIntegrityException($"Archive '{Path.GetFileName(archivePath)}' is missing expected entries: {string.Join(", ", missing.Take(5))}");
        }

        // RequiredFiles check for fixed-location components.
        foreach (var required in component.RequiredFiles)
        {
            if (!extracted.Contains(required.Replace('\\', '/')))
            {
                throw new ArchiveIntegrityException($"Component '{component.Id}' did not provide required file '{required}'.");
            }
        }
        return result;
    }

    private static void TryDelete(string path)
    {
        try { File.Delete(path); } catch { }
    }
}
