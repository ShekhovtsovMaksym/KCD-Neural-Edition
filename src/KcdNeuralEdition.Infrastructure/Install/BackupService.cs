using System.Text.RegularExpressions;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.State;

namespace KcdNeuralEdition.Infrastructure.Install;

/// <summary>Verified, per-installation backups. A backup records machine, GPU vendor and game root so it can never be restored on another computer by mistake.</summary>
public sealed class BackupService
{
    private readonly AppPaths _paths;
    private readonly IAppLogger _logger;

    public BackupService(AppPaths paths, IAppLogger logger)
    {
        _paths = paths;
        _logger = logger;
    }

    public static string SanitizeId(string value) => Regex.Replace(value, @"[^\w\.\-]", "_");

    public BackupManifest CreateBackup(string installKey, string gameRoot, GpuInfo? gpu, string machineName, string reason,
        IEnumerable<(string RelativePath, string FullPath)> filesToBackup, string? explicitId = null)
    {
        var backupId = explicitId ?? $"{DateTimeOffset.Now:yyyyMMdd-HHmmss}-{SanitizeId(reason)}";
        var dir = _paths.BackupDirectory(installKey, backupId);
        var filesDir = Path.Combine(dir, "files");
        if (Directory.Exists(dir))
        {
            backupId += "-" + Guid.NewGuid().ToString("N")[..4];
            dir = _paths.BackupDirectory(installKey, backupId);
        }
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(filesDir);

        var manifest = new BackupManifest
        {
            BackupId = backupId,
            InstallId = installKey,
            GameRoot = Path.GetFullPath(gameRoot),
            MachineName = machineName,
            GpuVendor = gpu?.Vendor ?? GpuVendor.Unknown,
            GpuName = gpu?.Name ?? string.Empty,
            CreatedUtc = DateTimeOffset.UtcNow,
            Reason = reason,
        };

        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (rel, full) in filesToBackup)
        {
            if (!seen.Add(rel) || !File.Exists(full))
            {
                continue;
            }
            var destRel = rel.Replace('/', '\\');
            var backupFile = PathSafety.CombineUnderRoot(filesDir, destRel);
            Directory.CreateDirectory(Path.GetDirectoryName(backupFile)!);
            File.Copy(full, backupFile, overwrite: true);
            var hash = Hashing.Sha256Hex(full);
            var hashCopy = Hashing.Sha256Hex(backupFile);
            if (!string.Equals(hash, hashCopy, StringComparison.OrdinalIgnoreCase))
            {
                throw new IOException($"Backup verification failed for '{rel}'.");
            }
            manifest.Files.Add(new BackupFileRecord
            {
                RelativePath = destRel,
                BackupRelativePath = destRel,
                Sha256 = hash,
                SizeBytes = new FileInfo(full).Length,
                ExistedBefore = true,
            });
        }

        JsonUtil.SaveFile(Path.Combine(dir, "backup-manifest.json"), manifest);
        _logger.Info("backup", $"Created backup {backupId} with {manifest.Files.Count} file(s) for install {installKey}");
        return manifest;
    }

    public BackupManifest? Load(string installKey, string backupId)
    {
        var file = Path.Combine(_paths.BackupDirectory(installKey, backupId), "backup-manifest.json");
        if (!File.Exists(file))
        {
            return null;
        }
        return JsonUtil.Deserialize<BackupManifest>(File.ReadAllText(file));
    }

    public IReadOnlyList<BackupManifest> ListBackups(string installKey)
    {
        var root = Path.Combine(_paths.BackupsDirectory, installKey);
        var result = new List<BackupManifest>();
        if (!Directory.Exists(root))
        {
            return result;
        }
        foreach (var dir in Directory.GetDirectories(root))
        {
            var m = Load(installKey, Path.GetFileName(dir));
            if (m is not null)
            {
                result.Add(m);
            }
        }
        return result.OrderByDescending(b => b.CreatedUtc).ToList();
    }

    public string GetBackupFilePath(string installKey, string backupId, string backupRelativePath)
        => PathSafety.CombineUnderRoot(Path.Combine(_paths.BackupDirectory(installKey, backupId), "files"), backupRelativePath);

    public bool VerifyBackup(BackupManifest manifest, out List<string> errors)
    {
        errors = [];
        var installKey = InstallKeyFromManifest(manifest);
        foreach (var f in manifest.Files.Where(f => f.ExistedBefore))
        {
            var path = GetBackupFilePath(installKey, manifest.BackupId, f.BackupRelativePath);
            if (!File.Exists(path))
            {
                errors.Add($"Backup file missing: {f.BackupRelativePath}");
                continue;
            }
            var hash = Hashing.Sha256Hex(path);
            if (!string.Equals(hash, f.Sha256, StringComparison.OrdinalIgnoreCase))
            {
                errors.Add($"Backup file corrupted: {f.BackupRelativePath}");
            }
        }
        return errors.Count == 0;
    }

    private static string InstallKeyFromManifest(BackupManifest manifest) => manifest.InstallId;

    /// <summary>Cross-machine safety gate: restores are only allowed for the same game root, machine and GPU vendor.</summary>
    public static bool CanRestoreOnThisMachine(BackupManifest manifest, string gameRoot, string machineName, GpuVendor currentVendor, out string reason)
    {
        reason = string.Empty;
        if (!string.Equals(Path.GetFullPath(manifest.GameRoot).TrimEnd('\\'), Path.GetFullPath(gameRoot).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase))
        {
            reason = "Backup belongs to a different game installation path.";
            return false;
        }
        if (manifest.GpuVendor != GpuVendor.Unknown && currentVendor != GpuVendor.Unknown && manifest.GpuVendor != currentVendor)
        {
            reason = $"Backup was created on a {manifest.GpuVendor} system and cannot be restored on a {currentVendor} system.";
            return false;
        }
        if (!string.IsNullOrEmpty(manifest.MachineName) && !string.IsNullOrEmpty(machineName) &&
            !string.Equals(manifest.MachineName, machineName, StringComparison.OrdinalIgnoreCase))
        {
            reason = $"Backup belongs to machine '{manifest.MachineName}', current machine is '{machineName}'. Cross-computer restore is refused.";
            return false;
        }
        return true;
    }
}
