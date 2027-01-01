using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Core.Security;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.Platform;
using KcdNeuralEdition.Infrastructure.State;
using KcdNeuralEdition.Infrastructure.Updates;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class Alpha2RegressionTests
{
    private sealed class NullLogger : IAppLogger
    {
        public string? LogFilePath => null;
        public event Action<string>? LineWritten { add { } remove { } }
        public void Log(InstallerLogLevel level, string category, string message) { }
        public void Debug(string c, string m) { }
        public void Info(string c, string m) { }
        public void Warn(string c, string m) { }
        public void Error(string c, string m) { }
    }

    private sealed class StubHandler(Func<HttpRequestMessage, HttpResponseMessage> respond) : HttpMessageHandler
    {
        public int Calls;
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref Calls);
            return Task.FromResult(respond(request));
        }
    }

    private static string TempDir(string prefix)
    {
        var dir = Path.Combine(Path.GetTempPath(), prefix + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        return dir;
    }

    // ---------------- version single source ----------------

    [Fact]
    public void AppVersion_ComesFromDirectoryBuildProps_SingleSource()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Directory.Build.props")))
        {
            dir = dir.Parent;
        }
        Assert.NotNull(dir);
        var text = File.ReadAllText(Path.Combine(dir!.FullName, "Directory.Build.props"));
        var m = System.Text.RegularExpressions.Regex.Match(text, @"<KcdNeuralVersion>([^<]+)</KcdNeuralVersion>");
        Assert.True(m.Success);
        Assert.Equal(AppInfo.Version, m.Groups[1].Value.Trim());
        Assert.Equal(AppInfo.ReleaseTag, "v" + m.Groups[1].Value.Trim());
        Assert.DoesNotContain("alpha.1", AppInfo.Version);
    }

    // ---------------- path safety ----------------

    [Theory]
    [InlineData("CON")]
    [InlineData("nul.txt")]
    [InlineData("dir/COM1.log")]
    [InlineData("LPT1")]
    [InlineData("file.")]
    [InlineData("dir /file")]
    [InlineData("..\\escape.txt")]
    [InlineData("/rooted.txt")]
    [InlineData("C:/windows/file.dll")]
    public void PathSafety_RejectsDeviceNamesTrailingDotsAndEscapes(string entry)
    {
        Assert.Null(PathSafety.NormalizeArchiveEntry(entry));
    }

    [Theory]
    [InlineData("KCDDLSS/install/KCDDLSS.asi")]
    [InlineData("AMDNR/dlssnr-amd/CC_SILVER_AARDWOLD.bin")]
    [InlineData("OptiScaler/D3D12_OptiScaler/D3D12Core.dll")]
    public void PathSafety_AcceptsNormalArchivePaths(string entry)
    {
        Assert.Equal(entry, PathSafety.NormalizeArchiveEntry(entry));
    }

    [Fact]
    public void PathSafety_CombineUnderRoot_BlocksTraversal()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-root");
        Assert.Throws<InvalidOperationException>(() => PathSafety.CombineUnderRoot(root, "..\\outside.txt"));
        Assert.Throws<InvalidOperationException>(() => PathSafety.CombineUnderRoot(root, "C:\\Windows\\win.ini"));
        Assert.True(PathSafety.IsWithinRoot(root, Path.Combine(root, "sub", "file.txt")));
    }

    [Fact]
    public void PathSafety_FindReparsePointUnderRoot_DetectsJunction()
    {
        var dir = TempDir("kcdne-junction-");
        try
        {
            var root = Path.Combine(dir, "root");
            var outside = Path.Combine(dir, "outside");
            Directory.CreateDirectory(root);
            Directory.CreateDirectory(outside);
            var junction = Path.Combine(root, "linked");
            var psi = new System.Diagnostics.ProcessStartInfo("cmd.exe", $"/c mklink /J \"{junction}\" \"{outside}\"")
            {
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true,
            };
            using var proc = System.Diagnostics.Process.Start(psi)!;
            proc.WaitForExit(5000);
            if (!Directory.Exists(junction) || !PathSafety.IsReparsePoint(junction))
            {
                return; // Junction creation is not available in this environment; normal path checks are covered elsewhere.
            }
            var found = PathSafety.FindReparsePointUnderRoot(root, Path.Combine(junction, "file.txt"));
            Assert.Equal(Path.GetFullPath(junction), found, ignoreCase: true);
            Assert.Null(PathSafety.FindReparsePointUnderRoot(root, Path.Combine(root, "normal", "file.txt")));
        }
        finally
        {
            try { Directory.Delete(dir, true); } catch { }
        }
    }

    // ---------------- archive extraction ----------------

    private static string CreateZip(string name, params (string Name, string Content)[] entries)
    {
        var dir = TempDir("kcdne-arc2-");
        var path = Path.Combine(dir, name);
        using var fs = File.Create(path);
        using var zip = new ZipArchive(fs, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            var entry = zip.CreateEntry(entryName);
            using var w = new StreamWriter(entry.Open(), new UTF8Encoding(false));
            w.Write(content);
        }
        return path;
    }

    [Fact]
    public void ArchiveExtractor_RejectsTwoEntriesMappingToSameDestination()
    {
        var zipPath = CreateZip("dup.zip",
            ("a/file.txt", "A"),
            ("b/file.txt", "B"));
        try
        {
            var rules = new[]
            {
                new ArchiveFileRule { FromPrefix = "a", DestinationPrefix = "out" },
                new ArchiveFileRule { FromPrefix = "b", DestinationPrefix = "out" },
            };
            var ex = Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.PlanEntries(zipPath, rules));
            Assert.Contains("same destination", ex.Message, StringComparison.OrdinalIgnoreCase);
        }
        finally
        {
            try { Directory.Delete(Path.GetDirectoryName(zipPath)!, true); } catch { }
        }
    }

    [Fact]
    public void ArchiveExtractor_PrefixRule_RejectsReservedDeviceNameInArchive()
    {
        var zipPath = CreateZip("dev.zip", ("folder/CON.txt", "X"));
        try
        {
            var comp = new ComponentDefinition
            {
                Id = "c", Name = "c", Version = "1", AcquisitionMethod = AcquisitionMethod.OfficialDownload,
                Files = [new ArchiveFileRule { FromPrefix = "*", DestinationPrefix = "AMDNR" }],
            };
            var staging = TempDir("kcdne-stage2-");
            try
            {
                Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.ExtractSelected(zipPath, comp, staging));
            }
            finally { try { Directory.Delete(staging, true); } catch { } }
        }
        finally { try { Directory.Delete(Path.GetDirectoryName(zipPath)!, true); } catch { } }
    }

    // ---------------- component download ----------------

    [Fact]
    public async Task ComponentStore_404_IsNotRetried_AndPointsToManualImport()
    {
        var data = TempDir("kcdne-store-");
        try
        {
            var handler = new StubHandler(_ => new HttpResponseMessage(HttpStatusCode.NotFound) { RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/a.zip") });
            var paths = new AppPaths(data);
            var store = new ComponentStore(paths, new NullLogger(), new HttpClient(handler));
            var component = new ComponentDefinition
            {
                Id = "c", Name = "c", Version = "1", AcquisitionMethod = AcquisitionMethod.OfficialDownload,
                DownloadUrl = "https://example.invalid/a.zip", ArchiveName = "a.zip", SizeBytes = 10, Sha256 = new string('a', 64),
            };
            var ex = await Assert.ThrowsAsync<ComponentException>(() => store.AcquireAsync(component, offline: false, extraDirectory: null, progress: null, CancellationToken.None));
            Assert.Equal(1, handler.Calls);
            Assert.Contains("--import-archive", ex.Message);
            Assert.Contains("HTTP 404", ex.Message);
        }
        finally { try { Directory.Delete(data, true); } catch { } }
    }

    [Fact]
    public async Task ComponentStore_RetriesTransientHttpFailures()
    {
        var data = TempDir("kcdne-store2-");
        try
        {
            var calls = 0;
            var handler = new StubHandler(_ =>
            {
                calls++;
                return new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) { RequestMessage = new HttpRequestMessage(HttpMethod.Get, "https://example.invalid/a.zip") };
            });
            var store = new ComponentStore(new AppPaths(data), new NullLogger(), new HttpClient(handler));
            var component = new ComponentDefinition
            {
                Id = "c", Name = "c", Version = "1", AcquisitionMethod = AcquisitionMethod.OfficialDownload,
                DownloadUrl = "https://example.invalid/a.zip", ArchiveName = "a.zip", SizeBytes = 10, Sha256 = new string('a', 64),
            };
            var ex = await Assert.ThrowsAsync<ComponentException>(() => store.AcquireAsync(component, offline: false, extraDirectory: null, progress: null, CancellationToken.None));
            Assert.Equal(3, calls);
            Assert.Contains("3 attempts", ex.Message);
        }
        finally { try { Directory.Delete(data, true); } catch { } }
    }

    // ---------------- update system ----------------

    [Theory]
    [InlineData("0.1.0-alpha.3", "0.1.0-alpha.2", 1)]
    [InlineData("0.1.0-beta.1", "0.1.0-alpha.9", 1)]
    [InlineData("0.1.0", "0.1.0-rc.1", 1)]
    [InlineData("0.1.0-alpha.2", "0.1.0-alpha.2", 0)]
    [InlineData("0.1.0-alpha.1", "0.1.0-alpha.2", -1)]
    [InlineData("0.3.5.8.32", "0.3.5.8.31", 1)]
    [InlineData("2.0.5", "2.0.5", 0)]
    public void AppVersionComparer_HandlesSemVerAndDottedVersions(string left, string right, int expectedSign)
    {
        Assert.Equal(expectedSign, Math.Sign(AppVersionComparer.Compare(left, right)));
    }

    [Fact]
    public async Task UpdateService_LocalFeed_FindsAppAndComponentUpdates_AppliesCompatibilityAndSkip()
    {
        var dir = TempDir("kcdne-upd-");
        try
        {
            var settings = new SettingsService(Path.Combine(dir, "settings.json"));
            var service = new UpdateService(settings, new NullLogger());
            var feedPath = Path.Combine(dir, "feed.json");
            var feed = new UpdateFeedFile
            {
                Project = "KCD Neural Edition",
                GeneratedUtc = DateTimeOffset.UtcNow,
                Entries =
                [
                    new UpdateEntry { Id = "app", Kind = "app", Name = "KCD Neural Edition", AvailableVersion = "0.1.0-alpha.5", ReleaseDate = DateTimeOffset.UtcNow, Changelog = "Fixes", Source = "test-feed", Channel = UpdateChannel.Preview, Compatibility = "all" },
                    new UpdateEntry { Id = "kcddlss-nvidia", Kind = "component", Name = "KCDDLSS", AvailableVersion = "2.0.6", Source = "test-feed", Channel = UpdateChannel.Experimental, Compatibility = "nvidia-rtx20plus" },
                    new UpdateEntry { Id = "amdnr-main", Kind = "component", Name = "AMDNR", AvailableVersion = "0.3.5.8.33", Source = "test-feed", Channel = UpdateChannel.Unverified, Compatibility = "amd-rdna2plus" },
                    new UpdateEntry { Id = "not-installed", Kind = "component", Name = "Other", AvailableVersion = "9.9.9", Compatibility = "all" },
                ],
            };
            File.WriteAllText(feedPath, Core.Json.JsonUtil.Serialize(feed));
            var gpu = new GpuInfo { Name = "NVIDIA GeForce RTX 3070", VendorId = 0x10DE, DeviceId = 0x2488 };
            var hardware = new HardwareSnapshot { Gpus = [gpu], SelectedGpu = gpu, Displays = [] };
            var manifest = new InstallManifest
            {
                InstallId = "k", GameRoot = "C:\\game", MachineName = "PC",
                Components = [new InstalledComponentRecord { Id = "kcddlss-nvidia", Version = "2.0.5" }, new InstalledComponentRecord { Id = "amdnr-main", Version = "0.3.5.8.32" }],
            };

            var result = await service.CheckAsync(null, manifest, hardware, feedPath);
            Assert.True(result.Success);
            Assert.True(result.FeedConfigured);
            Assert.Equal("UpdateAvailable", result.Items.Single(i => i.Id == "app").Status);
            Assert.Equal("UpdateAvailable", result.Items.Single(i => i.Id == "kcddlss-nvidia").Status);
            Assert.Equal("Incompatible", result.Items.Single(i => i.Id == "amdnr-main").Status); // AMD tag does not match NVIDIA GPU
            Assert.Equal("NotInstalled", result.Items.Single(i => i.Id == "not-installed").Status);
            Assert.Equal(2, result.Available.Count);

            service.Skip("app", "0.1.0-alpha.5");
            var afterSkip = await service.CheckAsync(null, manifest, hardware, feedPath);
            Assert.Equal("Skipped", afterSkip.Items.Single(i => i.Id == "app").Status);

            service.Unskip("app", "0.1.0-alpha.5");
            var afterUnskip = await service.CheckAsync(null, manifest, hardware, feedPath);
            Assert.Equal("UpdateAvailable", afterUnskip.Items.Single(i => i.Id == "app").Status);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Fact]
    public async Task UpdateService_ControlledHttpResponse_Works_AndHttpIsRejected_AndNoFeedIsQuiet()
    {
        var dir = TempDir("kcdne-upd-http-");
        try
        {
            var settings = new SettingsService(Path.Combine(dir, "settings.json"));
            var json = Core.Json.JsonUtil.Serialize(new UpdateFeedFile
            {
                Entries = [new UpdateEntry { Id = "app", Kind = "app", Name = "App", AvailableVersion = "99.0.0", Compatibility = "all", Source = "mock-http" }],
            });
            var handler = new StubHandler(req => new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
                RequestMessage = new HttpRequestMessage(HttpMethod.Get, req.RequestUri!),
            });
            var service = new UpdateService(settings, new NullLogger(), handler);
            var result = await service.CheckAsync(null, null, null, "https://updates.example.invalid/feed.json");
            Assert.True(result.Success);
            Assert.Equal("UpdateAvailable", result.Items.Single().Status);
            Assert.Equal(1, handler.Calls);

            var http = await service.CheckAsync(null, null, null, "http://updates.example.invalid/feed.json");
            Assert.False(http.Success);
            Assert.Contains("HTTPS", http.Message);

            var none = await service.CheckAsync(null, null, null, null);
            Assert.True(none.Success);
            Assert.False(none.FeedConfigured);
            Assert.Empty(none.Items);
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    // ---------------- user profiles ----------------

    [Fact]
    public void UserProfiles_CrudExportImportValidation_AndEffectiveCatalog()
    {
        var dir = TempDir("kcdne-userprof-");
        try
        {
            var baseCatalog = ProfileCatalog.LoadEmbedded();
            var store = new UserProfileStore(dir, baseCatalog);
            var created = store.CreateFromBase(ProfileKeys.NvidiaQuality, "My DLAA Профиль");
            Assert.StartsWith("user-", created.Key);
            Assert.Equal(ProfileKeys.NvidiaQuality, created.BaseProfileKey);
            Assert.Matches("^USER-\\d{2}$", created.Code);

            var updated = store.UpdateOverrides(created.Key, new Dictionary<string, string> { ["Mode"] = "DLAA", ["Sharpness"] = "0.3" }, null);
            var changes = store.PreviewChanges(updated);
            Assert.Contains(changes, c => c.Contains("Mode") && c.Contains("DLAA"));
            Assert.Contains(changes, c => c.Contains("Sharpness"));

            var renamed = store.Rename(created.Key, "Renamed");
            Assert.Equal("Renamed", renamed.Name);
            var dup = store.Duplicate(created.Key, "Copy");
            Assert.NotEqual(created.Key, dup.Key);
            Assert.Equal(2, store.LoadAll().Count);

            var catalog = store.BuildCatalog();
            var effective = catalog.Get(created.Key);
            Assert.True(effective.IsCustom);
            Assert.Equal("DLAA", effective.Kcddlss["Mode"]);
            Assert.Equal("0.3", effective.Kcddlss["Sharpness"]);
            Assert.False(effective.FrameGeneration);

            var exported = store.Export(created.Key);
            Assert.DoesNotContain("KCDDLSS.asi", exported);
            var before = store.LoadAll().Count;
            var imported = store.Import(exported);
            Assert.Equal(before + 1, store.LoadAll().Count);
            Assert.NotEqual(created.Key, imported.Key);
            Assert.Equal("DLAA", store.BuildCatalog().Get(imported.Key).Kcddlss["Mode"]);

            var reset = store.Reset(created.Key);
            Assert.Equal("Quality", reset.Kcddlss["Mode"]);
            store.Delete(dup.Key);
            store.Delete(imported.Key);
            Assert.Single(store.LoadAll());
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    [Theory]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"nvidia-quality\",\"kcddlss\":{\"NgxDll\":\"evil.dll\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"nvidia-quality\",\"kcddlss\":{\"FrameGeneration\":\"2\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"nvidia-quality\",\"kcddlss\":{\"UnknownKey\":\"1\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"amd-quality\",\"amdnr\":{\"FrameGen.Enabled\":\"true\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"amd-quality\",\"amdnr\":{\"DlssNr.AmdPlacement\":\"sideways\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"amd-quality\",\"amdnr\":{\"DlssNr.AmdModelScale\":\"500\"}}")]
    [InlineData("{\"schema\":1,\"key\":\"user-x\",\"code\":\"USER-99\",\"name\":\"x\",\"baseProfileKey\":\"does-not-exist\"}")]
    [InlineData("{not json")]
    public void UserProfiles_Import_RejectsInvalidOrDangerousPayloads(string json)
    {
        var dir = TempDir("kcdne-userprof-bad-");
        try
        {
            var store = new UserProfileStore(dir, ProfileCatalog.LoadEmbedded());
            Assert.Throws<InvalidOperationException>(() => store.Import(json));
            Assert.Empty(store.LoadAll());
        }
        finally { try { Directory.Delete(dir, true); } catch { } }
    }

    // ---------------- detector exclusions ----------------

    [Theory]
    [InlineData(@"C:\Games\AMD-Reference\Win64")]
    [InlineData(@"C:\Games\NVIDIA-Reference\Win64")]
    [InlineData(@"C:\Users\me\backup\KingdomComeDeliverance")]
    [InlineData(@"C:\Users\me\backups\KingdomComeDeliverance")]
    [InlineData(@"C:\Temp\staging\KingdomComeDeliverance")]
    [InlineData(@"C:\repo\fixtures\game")]
    [InlineData(@"C:\Downloads\unpacked\KingdomComeDeliverance")]
    public void GameDetector_ExcludesReferencesBackupsStagingFixturesAndUnpacked(string path)
    {
        var detector = new GameDetector();
        Assert.True(detector.IsExcludedPath(path));
    }

    [Fact]
    public void GameDetector_DoesNotExcludeNormalSteamPath()
    {
        var detector = new GameDetector();
        Assert.False(detector.IsExcludedPath(@"D:\SteamLibrary\steamapps\common\KingdomComeDeliverance"));
    }
}
