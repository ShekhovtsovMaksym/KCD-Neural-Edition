using System.Text.Json;
using KcdNeuralEdition.Cli;
using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Hosting;
using KcdNeuralEdition.Infrastructure.State;
using Xunit;

namespace KcdNeuralEdition.EndToEndTests;

public class CliEndToEndTests
{
    private static (int ExitCode, string StdOut, string StdErr) Run(string[] args, KcdNeuralEngine? engine = null)
    {
        var stdout = new StringWriter();
        var stderr = new StringWriter();
        var code = CliRunner.RunAsync(args, stdout, stderr, engine).GetAwaiter().GetResult();
        return (code, stdout.ToString(), stderr.ToString());
    }

    [Fact]
    public async Task Cli_HelpAndVersion_WorkWithoutEngine()
    {
        var help = await Task.Run(() => Run(["--help"]));
        Assert.Equal(ExitCodes.Success, help.ExitCode);
        Assert.Contains("--install", help.StdOut);
        var version = await Task.Run(() => Run(["--version"]));
        Assert.Equal(ExitCodes.Success, version.ExitCode);
        Assert.Contains(AppInfo.Version, version.StdOut);
        var none = await Task.Run(() => Run([]));
        Assert.Equal(ExitCodes.InvalidArguments, none.ExitCode);
    }

    [Fact]
    public async Task Cli_ListProfilesJson_IsValidJsonWithBackendIsolation()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", "nvidia:0x2488:NVIDIA GeForce RTX 3070:8192");
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", "1920x1080");
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "en");
            var (code, stdout, stderr) = await Task.Run(() => Run(["--list-profiles", "--json"], engine));
            Assert.Equal(ExitCodes.Success, code);
            using var doc = JsonDocument.Parse(stdout);
            var profiles = doc.RootElement.GetProperty("profiles").EnumerateArray().ToList();
            Assert.NotEmpty(profiles);
            // Both backends are listed, but AMD profiles are explicitly incompatible on an NVIDIA GPU (backend isolation).
            var amdProfiles = profiles.Where(p => p.GetProperty("backend").GetString()!.ToLowerInvariant() == "amd").ToList();
            Assert.NotEmpty(amdProfiles);
            Assert.All(amdProfiles, p => Assert.Equal("Unsupported", p.GetProperty("compatibility").GetString()));
            Assert.All(amdProfiles, p => Assert.DoesNotContain("kcddlss-nvidia", p.GetProperty("components").EnumerateArray().Select(e => e.GetString())));
            var quality = profiles.Single(p => p.GetProperty("key").GetString() == "nvidia-quality");
            Assert.Equal("nvidia", quality.GetProperty("backend").GetString()!.ToLowerInvariant());
            foreach (var p in profiles.Where(p => p.GetProperty("backend").GetString() == "Nvidia"))
            {
                Assert.DoesNotContain(p.GetProperty("components").EnumerateArray().Select(e => e.GetString()), c => c!.StartsWith("amdnr", StringComparison.OrdinalIgnoreCase));
            }
            Assert.Equal("Supported", quality.GetProperty("compatibility").GetString());
            Assert.Equal("1280x720", quality.GetProperty("renderResolution").GetString());
            Assert.Equal("1920x1080", quality.GetProperty("outputResolution").GetString());
            Assert.Contains("kcddlss-nvidia", quality.GetProperty("components").EnumerateArray().Select(e => e.GetString()));
            Assert.True(string.IsNullOrEmpty(stderr) || !stderr.Contains("error", StringComparison.OrdinalIgnoreCase));
        }
        finally
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", null);
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", null);
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Cli_InvalidArgumentsAndImportErrors_ReturnMeaningfulExitCodes()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", "nvidia:0x2488:NVIDIA GeForce RTX 3070:8192");
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "en");
            var unknown = await Task.Run(() => Run(["--does-not-exist"], engine));
            Assert.Equal(ExitCodes.InvalidArguments, unknown.ExitCode);
            var missingWeights = await Task.Run(() => Run(["--import-weights", Path.Combine(dataDir, "nope"), "--json"], engine));
            Assert.Equal(ExitCodes.ComponentError, missingWeights.ExitCode);
            using var doc = JsonDocument.Parse(missingWeights.StdOut);
            Assert.False(doc.RootElement.GetProperty("success").GetBoolean());
            var missingArchive = await Task.Run(() => Run(["--import-archive", Path.Combine(dataDir, "nope.zip"), "--json"], engine));
            Assert.Equal(ExitCodes.ComponentError, missingArchive.ExitCode);
            var multi = await Task.Run(() => Run(["--detect", "--status"], engine));
            Assert.Equal(ExitCodes.InvalidArguments, multi.ExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", null);
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Cli_DetectJson_OnThisMachine_ReportsHardware()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", "nvidia:0x2488:NVIDIA GeForce RTX 3070:8192");
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", "1920x1080");
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "en");
            var (code, stdout, _) = await Task.Run(() => Run(["--detect", "--json"], engine));
            Assert.True(code == ExitCodes.Success || code == ExitCodes.GameNotFound, $"unexpected exit code {code}");
            using var doc = JsonDocument.Parse(stdout);
            var hw = doc.RootElement.GetProperty("hardware");
            Assert.Equal("NVIDIA GeForce RTX 3070", hw.GetProperty("selectedGpu").GetString());
            Assert.Equal("nvidia-quality", hw.GetProperty("recommendedProfile").GetString());
            Assert.False(hw.GetProperty("capabilities").GetProperty("nvidiaNeuralRendering").GetBoolean());
            Assert.True(hw.GetProperty("capabilities").GetProperty("dlssSuperResolution").GetBoolean());
        }
        finally
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", null);
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", null);
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Cli_LocalizationLanguageSwitch_DoesNotThrow()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "ru");
            Assert.Equal("ru", engine.Localization.CurrentCulture);
            Assert.Equal("Обзор", engine.Localization["nav.dashboard"]);
            engine.Localization.SetCulture("fr");
            Assert.Equal("Tableau de bord", engine.Localization["nav.dashboard"]);
            engine.Localization.SetCulture("en");
            Assert.Equal("Dashboard", engine.Localization["nav.dashboard"]);
            await Task.CompletedTask;
        }
        finally
        {
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Cli_CheckUpdates_LocalFeed_ReportsAppUpdate_AndSkipRemembersIt()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(dataDir);
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", "nvidia:0x2488:NVIDIA GeForce RTX 3070:8192");
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", "1920x1080");
            var feedPath = Path.Combine(dataDir, "feed.json");
            var feed = new KcdNeuralEdition.Core.Models.UpdateFeedFile
            {
                Entries =
                [
                    new KcdNeuralEdition.Core.Models.UpdateEntry { Id = "app", Kind = "app", Name = "App", AvailableVersion = "9.9.9", Source = "local-test-feed", Channel = KcdNeuralEdition.Core.Models.UpdateChannel.Stable, Compatibility = "all", Changelog = "test" },
                ],
            };
            File.WriteAllText(feedPath, KcdNeuralEdition.Core.Json.JsonUtil.Serialize(feed));
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "en");

            var first = await Task.Run(() => Run(["--check-updates", "--update-feed", feedPath, "--json"], engine));
            Assert.Equal(ExitCodes.Success, first.ExitCode);
            using (var doc = JsonDocument.Parse(first.StdOut))
            {
                var item = doc.RootElement.GetProperty("result").GetProperty("items").EnumerateArray().Single();
                Assert.Equal("UpdateAvailable", item.GetProperty("status").GetString());
                Assert.Equal("9.9.9", item.GetProperty("availableVersion").GetString());
            }

            var skip = await Task.Run(() => Run(["--skip-update", "app@9.9.9", "--json"], engine));
            Assert.Equal(ExitCodes.Success, skip.ExitCode);

            var second = await Task.Run(() => Run(["--check-updates", "--update-feed", feedPath, "--json"], engine));
            using (var doc = JsonDocument.Parse(second.StdOut))
            {
                var item = doc.RootElement.GetProperty("result").GetProperty("items").EnumerateArray().Single();
                Assert.Equal("Skipped", item.GetProperty("status").GetString());
                Assert.Empty(doc.RootElement.GetProperty("result").GetProperty("available").EnumerateArray());
            }

            var bad = await Task.Run(() => Run(["--skip-update", "invalid", "--json"], engine));
            Assert.Equal(ExitCodes.InvalidArguments, bad.ExitCode);
        }
        finally
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", null);
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", null);
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }

    [Fact]
    public async Task Cli_AmdMock_Rx9070SelectsAmdBackendAndIsolatesNvidiaProfiles()
    {
        var dataDir = Path.Combine(Path.GetTempPath(), "kcdne-e2e-" + Guid.NewGuid().ToString("N"));
        try
        {
            // Mock GPU detection for the AMD regression scenario on a non-AMD machine (no hardware claims).
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", "amd:0x7550:AMD Radeon RX 9070:16191");
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", "3840x2160");
            var engine = KcdNeuralEngine.Create(new AppPaths(dataDir), settingsLanguageOverride: "en");
            var (detectCode, detectOut, _) = await Task.Run(() => Run(["--detect", "--json"], engine));
            Assert.True(detectCode == ExitCodes.Success || detectCode == ExitCodes.GameNotFound);
            using var detectDoc = JsonDocument.Parse(detectOut);
            var hw = detectDoc.RootElement.GetProperty("hardware");
            Assert.Equal("AMD Radeon RX 9070", hw.GetProperty("selectedGpu").GetString());
            Assert.Equal("amd-quality", hw.GetProperty("recommendedProfile").GetString());
            Assert.True(hw.GetProperty("capabilities").GetProperty("amdNrCandidate").GetBoolean());
            Assert.False(hw.GetProperty("capabilities").GetProperty("dlssSuperResolution").GetBoolean());

            var (code, stdout, _) = await Task.Run(() => Run(["--list-profiles", "--json"], engine));
            Assert.Equal(ExitCodes.Success, code);
            using var doc = JsonDocument.Parse(stdout);
            var profiles = doc.RootElement.GetProperty("profiles").EnumerateArray().ToList();
            foreach (var p in profiles.Where(p => p.GetProperty("backend").GetString() == "Nvidia"))
            {
                Assert.Equal("Unsupported", p.GetProperty("compatibility").GetString());
                Assert.DoesNotContain(p.GetProperty("components").EnumerateArray().Select(e => e.GetString()), c => c!.StartsWith("amdnr", StringComparison.OrdinalIgnoreCase));
            }
            var quality = profiles.Single(p => p.GetProperty("key").GetString() == "amd-quality");
            Assert.Equal("Supported", quality.GetProperty("compatibility").GetString());
            Assert.Contains("mochi-model-weights", quality.GetProperty("components").EnumerateArray().Select(e => e.GetString()));
            var fsrOnly = profiles.Single(p => p.GetProperty("key").GetString() == "amd-fsr-only");
            Assert.DoesNotContain("mochi-model-weights", fsrOnly.GetProperty("components").EnumerateArray().Select(e => e.GetString()));
        }
        finally
        {
            Environment.SetEnvironmentVariable("KCDNE_GPU_OVERRIDE", null);
            Environment.SetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE", null);
            try { Directory.Delete(dataDir, true); } catch { }
        }
    }
}
