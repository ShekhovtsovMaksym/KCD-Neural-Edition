namespace KcdNeuralEdition.Infrastructure.State;

/// <summary>Resolves all writable application directories. Never hardcodes user names or drive letters.</summary>
public sealed class AppPaths
{
    public string DataRoot { get; }
    public string SettingsFile => Path.Combine(DataRoot, "settings.json");
    public string LogsDirectory => Path.Combine(DataRoot, "logs");
    public string AppLogFile => Path.Combine(LogsDirectory, "app.log");
    public string CacheDirectory => Path.Combine(DataRoot, "cache");
    public string ComponentCacheDirectory => Path.Combine(CacheDirectory, "components");
    public string DownloadsDirectory { get; }
    public string BackupsDirectory => Path.Combine(DataRoot, "backups");
    public string InstallsDirectory => Path.Combine(DataRoot, "installs");
    public string StagingDirectory => Path.Combine(DataRoot, "staging");
    public string DiagnosticsDirectory => Path.Combine(DataRoot, "diagnostics");
    public string UserProfilesDirectory => Path.Combine(DataRoot, "profiles");
    public bool IsPortable { get; }

    public AppPaths(string? dataRootOverride = null, string? downloadsOverride = null, string? baseDirectoryForPortable = null)
    {
        if (!string.IsNullOrWhiteSpace(dataRootOverride))
        {
            DataRoot = Path.GetFullPath(dataRootOverride);
            IsPortable = false;
        }
        else if (!string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KCDNE_DATA_DIR")))
        {
            DataRoot = Path.GetFullPath(Environment.GetEnvironmentVariable("KCDNE_DATA_DIR")!);
        }
        else
        {
            var portableBase = baseDirectoryForPortable ?? AppContext.BaseDirectory;
            var flagPresent = File.Exists(Path.Combine(portableBase, "portable.flag")) ||
                              Environment.GetEnvironmentVariable("KCDNE_PORTABLE") == "1";
            if (flagPresent)
            {
                DataRoot = Path.Combine(portableBase, "data");
                IsPortable = true;
            }
            else
            {
                var localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                if (string.IsNullOrWhiteSpace(localAppData))
                {
                    localAppData = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "AppData", "Local");
                }
                DataRoot = Path.Combine(localAppData, "KCD-Neural-Edition");
            }
        }

        DownloadsDirectory = !string.IsNullOrWhiteSpace(downloadsOverride)
            ? Path.GetFullPath(downloadsOverride)
            : Path.Combine(DataRoot, "downloads");
    }

    public void EnsureCreated()
    {
        Directory.CreateDirectory(DataRoot);
        Directory.CreateDirectory(LogsDirectory);
        Directory.CreateDirectory(ComponentCacheDirectory);
        Directory.CreateDirectory(DownloadsDirectory);
        Directory.CreateDirectory(BackupsDirectory);
        Directory.CreateDirectory(InstallsDirectory);
        Directory.CreateDirectory(StagingDirectory);
        Directory.CreateDirectory(DiagnosticsDirectory);
    }

    public string InstallDirectory(string installKey) => Path.Combine(InstallsDirectory, installKey);
    public string InstallManifestFile(string installKey) => Path.Combine(InstallDirectory(installKey), "install-manifest.json");
    public string JournalFile(string installKey) => Path.Combine(InstallDirectory(installKey), "journal.json");
    public string InstallStateFile(string installKey) => Path.Combine(InstallDirectory(installKey), "state.json");
    public string BackupDirectory(string installKey, string backupId) => Path.Combine(BackupsDirectory, installKey, backupId);
}
