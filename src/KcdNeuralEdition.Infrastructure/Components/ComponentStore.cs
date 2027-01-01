using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.State;

namespace KcdNeuralEdition.Infrastructure.Components;

public sealed record ProgressReport
{
    public string Stage { get; init; } = string.Empty;
    public string Message { get; init; } = string.Empty;
    public double? Percent { get; init; }
    public long BytesReceived { get; init; }
    public long? TotalBytes { get; init; }
    public bool IsIndeterminate => Percent is null;
}

public sealed class ComponentException : Exception
{
    public int ExitCode { get; }
    public ComponentException(string message, int exitCode = ExitCodes.ComponentError, Exception? inner = null) : base(message, inner) => ExitCode = exitCode;
}

public sealed record VerifiedArchive
{
    public required ComponentDefinition Component { get; init; }
    public required string ArchivePath { get; init; }
    public bool WasAlreadyCached { get; init; }
}

/// <summary>Local component cache: verified downloads with resume/retry/cancel, local import and offline reuse.</summary>
public sealed class ComponentStore
{
    private readonly AppPaths _paths;
    private readonly IAppLogger _logger;
    private readonly HttpClient _http;
    private readonly Func<string, string?, CancellationToken, Task>? _downloadOverride;

    public ComponentStore(AppPaths paths, IAppLogger logger, HttpClient? httpClient = null, Func<string, string?, CancellationToken, Task>? downloadOverride = null)
    {
        _paths = paths;
        _logger = logger;
        _http = httpClient ?? CreateHttpClient();
        _downloadOverride = downloadOverride;
    }

    private static HttpClient CreateHttpClient()
    {
        var handler = new SocketsHttpHandler
        {
            AllowAutoRedirect = true,
            MaxAutomaticRedirections = 8,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(20),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
        var client = new HttpClient(handler)
        {
            // Large component archives (AMDNR is >400 MB) are bounded by the cancellation token and stall detection below,
            // not by a hard total timeout that would abort a slow but healthy download.
            Timeout = Timeout.InfiniteTimeSpan,
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd("KCD-Neural-Edition/" + AppInfo.Version);
        return client;
    }

    public string CachePathFor(ComponentDefinition component)
    {
        if (string.IsNullOrWhiteSpace(component.ArchiveName))
        {
            throw new ComponentException($"Component '{component.Id}' has no archive name.");
        }
        return Path.Combine(_paths.ComponentCacheDirectory, component.Id, component.ArchiveName!);
    }

    public bool VerifyArchiveFile(ComponentDefinition component, string path, out string reason)
    {
        reason = string.Empty;
        if (!File.Exists(path))
        {
            reason = "file does not exist";
            return false;
        }
        var info = new FileInfo(path);
        if (component.SizeBytes > 0 && info.Length != component.SizeBytes)
        {
            reason = $"size mismatch ({info.Length} != {component.SizeBytes})";
            return false;
        }
        if (!Hashing.IsValidSha256(component.Sha256))
        {
            reason = "manifest has no valid SHA-256";
            return false;
        }
        var hash = Hashing.Sha256Hex(path);
        if (!string.Equals(hash, Hashing.NormalizeSha256(component.Sha256), StringComparison.OrdinalIgnoreCase))
        {
            reason = $"SHA-256 mismatch ({hash})";
            return false;
        }
        return true;
    }

    /// <summary>Finds an already verified archive: component cache first, then the user's downloads folder.</summary>
    public string? FindVerifiedArchive(ComponentDefinition component, string? extraDirectory = null)
    {
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(component.ArchiveName))
        {
            candidates.Add(CachePathFor(component));
            if (!string.IsNullOrWhiteSpace(_paths.DownloadsDirectory)) candidates.Add(Path.Combine(_paths.DownloadsDirectory, component.ArchiveName!));
            if (!string.IsNullOrWhiteSpace(extraDirectory)) candidates.Add(Path.Combine(extraDirectory, component.ArchiveName!));
        }
        foreach (var c in candidates.Distinct(StringComparer.OrdinalIgnoreCase))
        {
            if (File.Exists(c) && VerifyArchiveFile(component, c, out _))
            {
                return c;
            }
        }
        return null;
    }

    public async Task<VerifiedArchive> AcquireAsync(ComponentDefinition component, bool offline, string? extraDirectory, IProgress<ProgressReport>? progress, CancellationToken ct)
    {
        if (component.AcquisitionMethod != AcquisitionMethod.OfficialDownload)
        {
            throw new ComponentException($"Component '{component.Id}' cannot be downloaded ({component.AcquisitionMethod}).");
        }
        var existing = FindVerifiedArchive(component, extraDirectory);
        if (existing is not null)
        {
            _logger.Info("components", $"Reusing verified archive for {component.Id}: {existing}");
            return new VerifiedArchive { Component = component, ArchivePath = existing, WasAlreadyCached = true };
        }
        if (offline)
        {
            throw new ComponentException($"Offline mode: verified archive for '{component.Id}' ({component.ArchiveName}) was not found in the cache or downloads folder.", ExitCodes.ComponentError);
        }
        if (string.IsNullOrWhiteSpace(component.DownloadUrl))
        {
            throw new ComponentException($"Component '{component.Id}' has no download URL.");
        }

        var target = CachePathFor(component);
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        var part = target + ".part";
        // A previous run may have finished downloading the complete archive but died before verification/move.
        if (File.Exists(part) && VerifyArchiveFile(component, part, out _))
        {
            File.Move(part, target, overwrite: true);
            _logger.Info("components", $"Recovered fully downloaded archive for {component.Id} from a previous run");
            return new VerifiedArchive { Component = component, ArchivePath = target, WasAlreadyCached = true };
        }
        Exception? lastError = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            ct.ThrowIfCancellationRequested();
            try
            {
                _logger.Info("components", $"Downloading {component.Id} {component.Version} from {component.DownloadUrl} (attempt {attempt}/3)");
                if (_downloadOverride is not null)
                {
                    await _downloadOverride(component.DownloadUrl!, part, ct).ConfigureAwait(false);
                }
                else
                {
                    await DownloadWithResumeAsync(component, part, progress, ct).ConfigureAwait(false);
                }

                if (File.Exists(target))
                {
                    File.Delete(target);
                }
                File.Move(part, target);
                if (!VerifyArchiveFile(component, target, out var reason))
                {
                    File.Delete(target);
                    throw new ComponentException($"Downloaded archive for '{component.Id}' failed integrity verification: {reason}.", ExitCodes.ComponentError);
                }
                progress?.Report(new ProgressReport { Stage = "download", Message = $"{component.Name} verified", Percent = 100 });
                _logger.Info("components", $"Downloaded and verified {component.Id} ({new FileInfo(target).Length} bytes, SHA-256 matches manifest)");
                return new VerifiedArchive { Component = component, ArchivePath = target, WasAlreadyCached = false };
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (ComponentException)
            {
                throw;
            }
            catch (HttpRequestException hex) when (hex.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                // Permanent server-side errors must not be retried; the user needs an actionable explanation instead.
                throw new ComponentException(
                    $"The official download for '{component.Id}' ({component.ArchiveName}) is not available at the manifest URL (HTTP {(int)hex.StatusCode}). " +
                    $"The release may have been removed or renamed. Download {component.ArchiveName} manually from {component.ProjectUrl} and import it locally (CLI: --import-archive \"<file>\"; GUI: Components > Import local archive).",
                    ExitCodes.ComponentError, hex);
            }
            catch (Exception ex)
            {
                lastError = ex;
                _logger.Warn("components", $"Download attempt {attempt} for {component.Id} failed: {ex.Message}");
                if (attempt < 3)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(500 * attempt), ct).ConfigureAwait(false);
                }
            }
        }
        throw new ComponentException($"Download failed for '{component.Id}' after 3 attempts: {lastError?.Message}. Check your internet connection or import a manually downloaded {component.ArchiveName} from {component.ProjectUrl} (CLI: --import-archive; GUI: Components > Import local archive).", ExitCodes.ComponentError, lastError);
    }

    private async Task DownloadWithResumeAsync(ComponentDefinition component, string partPath, IProgress<ProgressReport>? progress, CancellationToken ct)
    {
        long existing = File.Exists(partPath) ? new FileInfo(partPath).Length : 0;
        if (existing > component.SizeBytes)
        {
            File.Delete(partPath);
            existing = 0;
        }
        using var request = new HttpRequestMessage(HttpMethod.Get, component.DownloadUrl);
        if (existing > 0)
        {
            request.Headers.Range = new RangeHeaderValue(existing, null);
        }
        using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        if (response.RequestMessage?.RequestUri is { Scheme: not "https" } finalUri)
        {
            throw new HttpRequestException($"Refusing a download that redirected to a non-HTTPS URL: {finalUri}");
        }
        if (existing > 0 && response.StatusCode == HttpStatusCode.OK)
        {
            // Server ignored the Range header: restart cleanly.
            existing = 0;
            File.Delete(partPath);
        }
        else if (existing > 0 && response.StatusCode == HttpStatusCode.RequestedRangeNotSatisfiable)
        {
            // Stale/corrupt partial file: drop it and let the retry start from byte 0.
            File.Delete(partPath);
            throw new IOException("Server rejected the resume range (HTTP 416); the partial file was discarded, retrying from the beginning.");
        }
        else if (existing > 0 && response.StatusCode != HttpStatusCode.PartialContent)
        {
            throw new HttpRequestException($"Unexpected HTTP status {(int)response.StatusCode} while resuming.", null, response.StatusCode);
        }
        else if (existing == 0 && !response.IsSuccessStatusCode)
        {
            throw new HttpRequestException($"HTTP {(int)response.StatusCode} {response.ReasonPhrase}", null, response.StatusCode);
        }

        var total = response.Content.Headers.ContentLength is { } len ? len + existing : component.SizeBytes;
        await using var source = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
        await using var file = new FileStream(partPath, existing > 0 ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None, 1024 * 128, useAsync: true);
        var buffer = new byte[1024 * 128];
        var received = existing;
        var lastReport = DateTime.UtcNow;
        using var stallCts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var stallTimeout = TimeSpan.FromSeconds(90);
        int read;
        while (true)
        {
            stallCts.CancelAfter(stallTimeout);
            try
            {
                read = await source.ReadAsync(buffer, stallCts.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException) when (!ct.IsCancellationRequested)
            {
                throw new IOException("Download stalled for more than 90 seconds. The partial file is kept and the next attempt resumes.");
            }
            if (read <= 0)
            {
                break;
            }
            await file.WriteAsync(buffer.AsMemory(0, read), ct).ConfigureAwait(false);
            received += read;
            if (progress is not null && (DateTime.UtcNow - lastReport).TotalMilliseconds > 120)
            {
                lastReport = DateTime.UtcNow;
                progress.Report(new ProgressReport
                {
                    Stage = "download",
                    Message = $"Downloading {component.Name}",
                    BytesReceived = received,
                    TotalBytes = total > 0 ? total : null,
                    Percent = total > 0 ? Math.Min(100, received * 100.0 / total) : null,
                });
            }
        }
        if (component.SizeBytes > 0 && received != component.SizeBytes)
        {
            throw new IOException($"Download incomplete ({received} of {component.SizeBytes} bytes). Partial file kept for resume.");
        }
    }

    /// <summary>Imports a local archive (for example manually downloaded from the official source) after SHA-256 verification.</summary>
    public VerifiedArchive ImportLocalArchive(ComponentDefinition component, string sourcePath)
    {
        if (!File.Exists(sourcePath))
        {
            throw new ComponentException($"File not found: {sourcePath}");
        }
        if (!VerifyArchiveFile(component, sourcePath, out var reason))
        {
            throw new ComponentException($"'{Path.GetFileName(sourcePath)}' is not a valid archive for {component.Id}: {reason}");
        }
        var cache = CachePathFor(component);
        if (!string.Equals(Path.GetFullPath(sourcePath), Path.GetFullPath(cache), StringComparison.OrdinalIgnoreCase))
        {
            Directory.CreateDirectory(Path.GetDirectoryName(cache)!);
            File.Copy(sourcePath, cache, overwrite: true);
        }
        _logger.Info("components", $"Imported local archive for {component.Id}: {sourcePath}");
        return new VerifiedArchive { Component = component, ArchivePath = cache, WasAlreadyCached = false };
    }

    public void ClearCache()
    {
        if (Directory.Exists(_paths.ComponentCacheDirectory))
        {
            foreach (var dir in Directory.GetDirectories(_paths.ComponentCacheDirectory))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }
}
