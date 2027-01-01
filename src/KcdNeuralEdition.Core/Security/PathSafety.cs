namespace KcdNeuralEdition.Core.Security;

/// <summary>Archive and path safety helpers: prevents zip-slip / directory traversal / absolute-path escape,
/// Windows device-name tricks and writes through pre-existing junctions or symbolic links.</summary>
public static class PathSafety
{
    private static readonly HashSet<string> ReservedDeviceNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "CON", "PRN", "AUX", "NUL",
        "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9", "COM\u00B9", "COM\u00B2", "COM\u00B3",
        "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9", "LPT\u00B9", "LPT\u00B2", "LPT\u00B3",
    };

    public static bool IsWithinRoot(string root, string candidate)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(candidate))
        {
            return false;
        }
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
        var fullCandidate = Path.GetFullPath(candidate);
        return fullCandidate.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase) ||
               string.Equals(fullCandidate.TrimEnd(Path.DirectorySeparatorChar), fullRoot.TrimEnd(Path.DirectorySeparatorChar), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Validates an archive entry name and returns a normalized relative path. Returns null when unsafe.</summary>
    public static string? NormalizeArchiveEntry(string? entryName)
    {
        if (string.IsNullOrWhiteSpace(entryName))
        {
            return null;
        }
        var name = entryName.Replace('\\', '/');
        if (name.StartsWith('/') || name.StartsWith('\\'))
        {
            return null;
        }
        if (name.Length >= 2 && name[1] == ':' && char.IsLetter(name[0]))
        {
            return null;
        }
        if (Uri.TryCreate(name, UriKind.Absolute, out var uri) && !string.IsNullOrEmpty(uri.Scheme) && uri.Scheme.Length > 1)
        {
            return null;
        }
        var parts = name.Split('/', StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length == 0)
        {
            return null;
        }
        foreach (var part in parts)
        {
            if (part is "." or "..")
            {
                return null;
            }
            if (part.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            {
                // ':' is already handled above; reject the rest of invalid file name characters.
                return null;
            }
            // Windows silently strips trailing dots/spaces and maps reserved device names (CON, NUL, COM1, ...)
            // even with an extension ("NUL.txt"). Reject both to avoid alias/collision attacks.
            if (part.EndsWith('.') || part.EndsWith(' ') || part.Any(c => c < 0x20))
            {
                return null;
            }
            var stem = part;
            var dot = stem.IndexOf('.');
            if (dot >= 0)
            {
                stem = stem[..dot];
            }
            if (ReservedDeviceNames.Contains(stem.TrimEnd(' ')))
            {
                return null;
            }
        }
        return string.Join('/', parts);
    }

    public static string CombineUnderRoot(string root, string relativePath)
    {
        var full = Path.GetFullPath(Path.Combine(root, relativePath.Replace('/', Path.DirectorySeparatorChar)));
        if (!IsWithinRoot(root, full))
        {
            throw new InvalidOperationException($"Path '{relativePath}' escapes root '{root}'.");
        }
        return full;
    }

    /// <summary>Returns true when the existing file or directory itself is a reparse point (junction / symlink).</summary>
    public static bool IsReparsePoint(string path)
    {
        try
        {
            if (!File.Exists(path) && !Directory.Exists(path))
            {
                return false;
            }
            return (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>Walks each existing component of <paramref name="fullPath"/> under <paramref name="root"/> and returns the
    /// first component that is a reparse point, or null. Used to refuse writes/deletes that would escape the game folder
    /// through a pre-existing junction or symbolic link.</summary>
    public static string? FindReparsePointUnderRoot(string root, string fullPath)
    {
        if (string.IsNullOrWhiteSpace(root) || string.IsNullOrWhiteSpace(fullPath))
        {
            return null;
        }
        var fullRoot = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        var full = Path.GetFullPath(fullPath);
        if (!IsWithinRoot(fullRoot, full))
        {
            return full;
        }
        var relative = Path.GetRelativePath(fullRoot, full);
        if (relative is "." or "")
        {
            return IsReparsePoint(fullRoot) ? fullRoot : null;
        }
        var current = fullRoot;
        foreach (var segment in relative.Split([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar], StringSplitOptions.RemoveEmptyEntries))
        {
            current = Path.Combine(current, segment);
            if (!File.Exists(current) && !Directory.Exists(current))
            {
                break;
            }
            if (IsReparsePoint(current))
            {
                return current;
            }
        }
        return null;
    }

    /// <summary>Relative path with backslashes, used in manifests (Windows-relative).</summary>
    public static string ToRelativeWindows(string archivePath) => archivePath.Replace('/', '\\').TrimStart('\\');
}
