using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;

namespace KcdNeuralEdition.Core.Components;

public sealed record UserWeightsCheck
{
    public bool Valid => MissingFiles.Count == 0 && MismatchedFiles.Count == 0;
    public List<string> MissingFiles { get; init; } = [];
    public List<string> MismatchedFiles { get; init; } = [];
}

/// <summary>Checks user-provided model weight files (SHA-256 + size) in a selected folder or in the game folder.
/// Used by the GUI preflight so missing weights are reported before installation starts, not at the last step.</summary>
public static class UserProvidedFileInspector
{
    public static UserWeightsCheck InspectFolder(UserProvidedArtifact artifact, string? folder)
    {
        var missing = new List<string>();
        var mismatched = new List<string>();
        if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder))
        {
            missing.AddRange(artifact.Files.Select(f => Path.GetFileName(f.Destination.Replace('/', '\\'))));
            return new UserWeightsCheck { MissingFiles = missing, MismatchedFiles = mismatched };
        }
        foreach (var f in artifact.Files)
        {
            var name = Path.GetFileName(f.Destination.Replace('/', '\\'));
            string? candidate = null;
            try
            {
                candidate = Directory.EnumerateFiles(folder, name, SearchOption.AllDirectories).FirstOrDefault();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                candidate = null;
            }
            if (candidate is null)
            {
                missing.Add(name);
                continue;
            }
            if (!Matches(f, candidate))
            {
                mismatched.Add(name);
            }
        }
        return new UserWeightsCheck { MissingFiles = missing, MismatchedFiles = mismatched };
    }

    public static UserWeightsCheck InspectGame(UserProvidedArtifact artifact, string binDirectory)
    {
        var missing = new List<string>();
        var mismatched = new List<string>();
        foreach (var f in artifact.Files)
        {
            var candidate = Path.Combine(binDirectory, f.Destination.Replace('/', '\\'));
            if (!File.Exists(candidate))
            {
                missing.Add(Path.GetFileName(f.Destination));
                continue;
            }
            if (!Matches(f, candidate))
            {
                mismatched.Add(Path.GetFileName(f.Destination));
            }
        }
        return new UserWeightsCheck { MissingFiles = missing, MismatchedFiles = mismatched };
    }

    private static bool Matches(UserProvidedFile expected, string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (expected.SizeBytes > 0 && info.Length != expected.SizeBytes)
            {
                return false;
            }
            return string.Equals(Hashing.Sha256Hex(path), Hashing.NormalizeSha256(expected.Sha256), StringComparison.OrdinalIgnoreCase);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return false;
        }
    }
}
