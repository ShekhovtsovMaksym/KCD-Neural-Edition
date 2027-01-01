using System.Net.Http;
using System.Text.Json;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Json;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.State;

namespace KcdNeuralEdition.Infrastructure.Updates;

/// <summary>
/// Opt-in update check. Reads a user-configured update feed (HTTPS URL or local JSON file), compares app and installed
/// component versions, applies hardware compatibility filters and honours skipped versions. It never downloads or
/// installs anything automatically. No live feed URL is bundled: local test feeds and controlled HTTP responses are used.
/// </summary>
public sealed class UpdateService
{
    private const long MaxFeedBytes = 1024 * 1024;
    private readonly SettingsService _settings;
    private readonly IAppLogger _logger;
    private readonly HttpClient _http;

    public UpdateService(SettingsService settings, IAppLogger logger, HttpMessageHandler? handler = null)
    {
        _settings = settings;
        _logger = logger;
        _http = new HttpClient(handler ?? new SocketsHttpHandler { ConnectTimeout = TimeSpan.FromSeconds(15) })
        {
            Timeout = TimeSpan.FromSeconds(20),
        };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("KCD-Neural-Edition/" + AppInfo.Version);
    }

    public async Task<UpdateCheckResult> CheckAsync(GameInstallation? game, InstallManifest? manifest, HardwareSnapshot? hardware, string? feedOverride = null, CancellationToken ct = default)
    {
        var configured = !string.IsNullOrWhiteSpace(feedOverride) ? feedOverride!.Trim() : _settings.Current.UpdateFeed?.Trim();
        if (string.IsNullOrWhiteSpace(configured))
        {
            return new UpdateCheckResult { Success = true, FeedConfigured = false, Message = "No update feed configured. Set settings.UpdateFeed or pass --update-feed <https-url|file>." };
        }
        UpdateFeedFile? feed;
        try
        {
            var json = await LoadFeedAsync(configured, ct).ConfigureAwait(false);
            feed = JsonUtil.Deserialize<UpdateFeedFile>(json);
            if (feed is null || feed.Schema != 1)
            {
                return Fail(configured, "Update feed has an unsupported schema (expected schema 1).");
            }
            if (feed.Entries.Count > 200)
            {
                return Fail(configured, "Update feed contains too many entries.");
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or IOException or UnauthorizedAccessException or JsonException or InvalidOperationException or TaskCanceledException)
        {
            _logger.Warn("updates", $"Update feed check failed: {ex.Message}");
            return Fail(configured, ex.Message);
        }

        var items = new List<UpdateCheckItem>();
        var gpu = hardware?.SelectedGpu;
        foreach (var entry in feed.Entries)
        {
            if (string.IsNullOrWhiteSpace(entry.Id) || string.IsNullOrWhiteSpace(entry.AvailableVersion))
            {
                continue;
            }
            var kind = entry.Kind.Equals("app", StringComparison.OrdinalIgnoreCase) ? "app" : "component";
            string? current = null;
            if (kind == "app")
            {
                current = AppInfo.Version;
            }
            else
            {
                current = manifest?.Components.FirstOrDefault(c => string.Equals(c.Id, entry.Id, StringComparison.OrdinalIgnoreCase))?.Version;
            }
            if (current is null)
            {
                // Not installed on this computer: information only, never offered for installation.
                items.Add(BuildItem(entry, kind, "", true, "NotInstalled"));
                continue;
            }
            var compatible = IsCompatible(entry.Compatibility, gpu);
            var newer = AppVersionComparer.IsNewer(entry.AvailableVersion, current);
            var skipped = _settings.Current.SkippedUpdates.Any(s => string.Equals(s, $"{entry.Id}@{entry.AvailableVersion}", StringComparison.OrdinalIgnoreCase));
            var status = !newer ? "UpToDate" : !compatible ? "Incompatible" : skipped ? "Skipped" : "UpdateAvailable";
            items.Add(BuildItem(entry, kind, current, compatible, status));
        }
        return new UpdateCheckResult
        {
            Success = true,
            FeedConfigured = true,
            FeedSource = configured,
            Message = items.Any(i => i.Status == "UpdateAvailable") ? "Updates are available; nothing is installed automatically." : "No applicable updates.",
            Items = items,
        };
    }

    public void Skip(string id, string version)
    {
        var token = $"{id}@{version}";
        if (!_settings.Current.SkippedUpdates.Contains(token, StringComparer.OrdinalIgnoreCase))
        {
            _settings.Update(s => s.SkippedUpdates.Add(token));
        }
    }

    public void Unskip(string id, string version)
    {
        var token = $"{id}@{version}";
        _settings.Update(s => s.SkippedUpdates.RemoveAll(x => string.Equals(x, token, StringComparison.OrdinalIgnoreCase)));
    }

    public static bool IsCompatible(string? compatibility, GpuInfo? gpu)
    {
        if (string.IsNullOrWhiteSpace(compatibility))
        {
            return true;
        }
        var tags = compatibility.Split([',', ';', ' '], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tags.Any(t => string.Equals(t, "all", StringComparison.OrdinalIgnoreCase)))
        {
            return true;
        }
        if (gpu is null)
        {
            return false;
        }
        return tags.Any(t => HardwareSupport.MatchesHardwareTag(gpu, t));
    }

    private UpdateCheckItem BuildItem(UpdateEntry entry, string kind, string current, bool compatible, string status) => new()
    {
        Id = entry.Id,
        Kind = kind,
        Name = string.IsNullOrWhiteSpace(entry.Name) ? entry.Id : entry.Name,
        CurrentVersion = current,
        AvailableVersion = entry.AvailableVersion,
        ReleaseDate = entry.ReleaseDate,
        Changelog = entry.Changelog,
        Source = entry.Source,
        Channel = entry.Channel,
        Compatibility = entry.Compatibility,
        Compatible = compatible,
        Status = status,
    };

    private async Task<string> LoadFeedAsync(string location, CancellationToken ct)
    {
        if (Uri.TryCreate(location, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
        {
            if (uri.Scheme != "https")
            {
                throw new InvalidOperationException("Update feed URL must use HTTPS.");
            }
            using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"Update feed returned HTTP {(int)response.StatusCode}.");
            }
            if (response.Content.Headers.ContentLength is > MaxFeedBytes)
            {
                throw new InvalidOperationException("Update feed is larger than 1 MB.");
            }
            await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            using var reader = new StreamReader(stream);
            var buffer = new char[MaxFeedBytes + 1];
            var read = await reader.ReadBlockAsync(buffer.AsMemory(0, buffer.Length), ct).ConfigureAwait(false);
            if (read > MaxFeedBytes)
            {
                throw new InvalidOperationException("Update feed is larger than 1 MB.");
            }
            return new string(buffer, 0, read);
        }
        var path = Path.GetFullPath(location);
        var info = new FileInfo(path);
        if (!info.Exists)
        {
            throw new FileNotFoundException("Update feed file was not found: " + path);
        }
        if (info.Length > MaxFeedBytes)
        {
            throw new InvalidOperationException("Update feed is larger than 1 MB.");
        }
        return await File.ReadAllTextAsync(path, ct).ConfigureAwait(false);
    }

    private static UpdateCheckResult Fail(string source, string message) => new()
    {
        Success = false,
        FeedConfigured = true,
        FeedSource = source,
        Message = message,
    };
}
