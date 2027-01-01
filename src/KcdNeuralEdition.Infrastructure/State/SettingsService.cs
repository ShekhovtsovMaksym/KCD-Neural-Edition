using KcdNeuralEdition.Core.Json;

namespace KcdNeuralEdition.Infrastructure.State;

public sealed class AppSettings
{
    public string Language { get; set; } = "en";
    public string? GamePath { get; set; }
    public string? SelectedAdapterLuid { get; set; }
    public string? DownloadsDirectory { get; set; }
    public bool KeepDetailedLogs { get; set; } = true;
    public bool AdvancedMode { get; set; }
    public bool OfflineMode { get; set; }
    public string? UpdateFeed { get; set; }
    public List<string> SkippedUpdates { get; set; } = [];
    public List<string> ExcludedGamePaths { get; set; } = [];
    public bool HasAcceptedThirdPartyNotices { get; set; }
}

public sealed class SettingsService
{
    private readonly string _path;

    public AppSettings Current { get; private set; }

    public SettingsService(string settingsPath)
    {
        _path = settingsPath;
        Current = Load();
    }

    private AppSettings Load()
    {
        try
        {
            return JsonUtil.LoadFile<AppSettings>(_path);
        }
        catch
        {
            return new AppSettings();
        }
    }

    public void Save()
    {
        JsonUtil.SaveFile(_path, Current);
    }

    public void Update(Action<AppSettings> mutate)
    {
        mutate(Current);
        Save();
    }
}
