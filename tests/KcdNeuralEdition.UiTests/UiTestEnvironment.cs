using System.Diagnostics;
using System.Text;
using FlaUI.Core;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Tools;
using FlaUI.UIA3;
using KcdNeuralEdition.Infrastructure.Game;

namespace KcdNeuralEdition.UiTests;

/// <summary>Isolated application data + fixture Steam library for automated GUI tests. Never touches the real game or
/// the user's real %LOCALAPPDATA% data folder.</summary>
public sealed class UiTestEnvironment : IDisposable
{
    public string BaseDir { get; }
    public string DataDir { get; }
    public string SteamRoot { get; }
    public string GameRoot { get; }
    public string BinDir { get; }
    public string AltSteamRoot { get; }
    public string AltGameRoot { get; }
    public string ExePath { get; }
    public string SettingsPath => Path.Combine(DataDir, "settings.json");
    public bool KcddlssCacheAvailable { get; }
    public bool DlssSdkCacheAvailable { get; }
    public bool CacheAvailable => KcddlssCacheAvailable && DlssSdkCacheAvailable;
    public bool GameBinariesAvailable { get; }
    public bool CanRun => CacheAvailable && GameBinariesAvailable && File.Exists(ExePath);

    /// <summary>Application version read from the single source of truth (Directory.Build.props).</summary>
    public static string ProjectVersion { get; } = ReadVersion(FindRepoRoot());

    public UiTestEnvironment(bool seedCache = true)
    {
        BaseDir = Path.Combine(Path.GetTempPath(), "kcdne-ui-" + Guid.NewGuid().ToString("N"));
        DataDir = Path.Combine(BaseDir, "data");
        SteamRoot = Path.Combine(BaseDir, "steam");
        AltSteamRoot = Path.Combine(BaseDir, "steam-alt");
        Directory.CreateDirectory(DataDir);
        // Real 1.9.8 game binaries are copied into the isolated fixture so the same SHA-256 validation runs as for a
        // real installation. The real game folder itself is never touched by UI tests.
        var real = FindRealGameBinaries();
        GameBinariesAvailable = real is not null;
        GameRoot = CreateFixtureLibrary(SteamRoot, "KingdomComeDeliverance", real);
        BinDir = Path.Combine(GameRoot, "Bin", "Win64");
        AltGameRoot = CreateFixtureLibrary(AltSteamRoot, "KingdomComeDeliverance", real);

        var repo = FindRepoRoot();
        var version = ReadVersion(repo);
        var artifact = Path.Combine(repo, "artifacts", $"KCD-Neural-Edition-v{version}-win-x64.exe");
        var bin = Path.Combine(repo, "src", "KcdNeuralEdition.App", "bin", "Release", "net10.0-windows", "KcdNeuralEdition.exe");
        ExePath = Environment.GetEnvironmentVariable("KCDNE_UI_EXE") is { Length: > 0 } overridden
            ? overridden
            : File.Exists(artifact) ? artifact : bin;

        KcddlssCacheAvailable = true;
        DlssSdkCacheAvailable = true;
        if (seedCache)
        {
            KcddlssCacheAvailable = SeedCache("kcddlss-nvidia", "KCDDLSS-2.0.5.7z", "KCDNE_UI_CACHE_ARCHIVE");
            // The NVIDIA DLSS runtime is a separate official component (NVIDIA/DLSS release v310.9.1).
            DlssSdkCacheAvailable = SeedCache("nvidia-dlss-runtime", "ngx_dlss_demo_windows-310.9.1.zip", "KCDNE_UI_DLSS_SDK_ARCHIVE");
        }
    }

    private bool SeedCache(string componentId, string fileName, string envVar)
    {
        var archive = FindCachedArchive(componentId, fileName, envVar);
        if (archive is null)
        {
            return false;
        }
        var cacheDir = Path.Combine(DataDir, "cache", "components", componentId);
        Directory.CreateDirectory(cacheDir);
        File.Copy(archive, Path.Combine(cacheDir, fileName), overwrite: true);
        return true;
    }

    public void WriteSettings(bool offline = false, string language = "en", string? gamePath = null)
    {
        var json = "{\n" +
                   $"  \"language\": \"{language}\",\n" +
                   $"  \"offlineMode\": {(offline ? "true" : "false")},\n" +
                   (gamePath is null ? "" : $"  \"gamePath\": \"{gamePath.Replace("\\", "\\\\")}\",\n") +
                   "  \"keepDetailedLogs\": true,\n" +
                   "  \"advancedMode\": false,\n" +
                   "  \"skippedUpdates\": []\n" +
                   "}\n";
        File.WriteAllText(SettingsPath, json, new UTF8Encoding(false));
    }

    public AppSession Launch(string? gpuOverride = null, string? displayOverride = null, bool offline = false)
    {
        var psi = new ProcessStartInfo(ExePath)
        {
            UseShellExecute = false,
            WorkingDirectory = Path.GetDirectoryName(ExePath)!,
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            CreateNoWindow = false,
        };
        psi.Environment["KCDNE_DATA_DIR"] = DataDir;
        psi.Environment["KCDNE_STEAM_ROOT"] = SteamRoot;
        if (offline) psi.Environment["KCDNE_OFFLINE"] = "1";
        if (!string.IsNullOrEmpty(gpuOverride))
        {
            psi.Environment["KCDNE_GPU_OVERRIDE"] = gpuOverride;
        }
        else
        {
            psi.Environment.Remove("KCDNE_GPU_OVERRIDE");
        }
        if (!string.IsNullOrEmpty(displayOverride))
        {
            psi.Environment["KCDNE_DISPLAY_OVERRIDE"] = displayOverride;
        }
        else
        {
            psi.Environment.Remove("KCDNE_DISPLAY_OVERRIDE");
        }
        return AppSession.Launch(psi);
    }

    private static string? FindCachedArchive(string componentId, string fileName, string envVar)
    {
        var env = Environment.GetEnvironmentVariable(envVar);
        if (!string.IsNullOrWhiteSpace(env) && File.Exists(env)) return env;
        var local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        var candidate = Path.Combine(local, "KCD-Neural-Edition", "cache", "components", componentId, fileName);
        return File.Exists(candidate) ? candidate : null;
    }

    private static (string Exe, string Core)? FindRealGameBinaries()
    {
        try
        {
            var detector = new GameDetector();
            var detection = detector.DetectAll();
            var game = detection.Installations.FirstOrDefault(i => i.GameVersion == "1.9.8" && i.ExecutablePath is not null && i.CoreLibraryPath is not null
                && File.Exists(i.ExecutablePath) && File.Exists(i.CoreLibraryPath));
            if (game is null)
            {
                return null;
            }
            return (game.ExecutablePath, game.CoreLibraryPath!);
        }
        catch
        {
            return null;
        }
    }

    private static string CreateFixtureLibrary(string steamRoot, string folderName, (string Exe, string Core)? real)
    {
        var root = Path.Combine(steamRoot, "steamapps", "common", folderName);
        var bin = Path.Combine(root, "Bin", "Win64");
        Directory.CreateDirectory(bin);
        Directory.CreateDirectory(Path.Combine(root, "Data"));
        Directory.CreateDirectory(Path.Combine(root, "Engine"));
        if (real is not null)
        {
            File.Copy(real.Value.Exe, Path.Combine(bin, "KingdomCome.exe"), overwrite: true);
            File.Copy(real.Value.Core, Path.Combine(bin, "WHGame.dll"), overwrite: true);
        }
        else
        {
            File.WriteAllText(Path.Combine(bin, "KingdomCome.exe"), "FIXTURE-EXE-" + folderName);
            File.WriteAllText(Path.Combine(bin, "WHGame.dll"), "FIXTURE-WHGAME-" + folderName);
        }
        var steamApps = Path.Combine(steamRoot, "steamapps");
        Directory.CreateDirectory(steamApps);
        File.WriteAllText(Path.Combine(steamApps, "appmanifest_379430.acf"),
            "\"AppState\"\n{\n\t\"appid\"\t\t\"379430\"\n\t\"installdir\"\t\t\"" + folderName + "\"\n\t\"buildid\"\t\t\"22623230\"\n\t\"SizeOnDisk\"\t\t\"1\"\n}\n");
        return root;
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "KcdNeuralEdition.sln")))
        {
            dir = dir.Parent;
        }
        return dir?.FullName ?? throw new InvalidOperationException("Repository root not found.");
    }

    private static string ReadVersion(string repo)
    {
        var text = File.ReadAllText(Path.Combine(repo, "Directory.Build.props"));
        var m = System.Text.RegularExpressions.Regex.Match(text, @"<KcdNeuralVersion>([^<]+)</KcdNeuralVersion>");
        return m.Success ? m.Groups[1].Value.Trim() : throw new InvalidOperationException("KcdNeuralVersion not found.");
    }

    public void Dispose()
    {
        if (Environment.GetEnvironmentVariable("KCDNE_UI_KEEP") == "1")
        {
            return;
        }
        try
        {
            if (Directory.Exists(BaseDir)) Directory.Delete(BaseDir, true);
        }
        catch { }
    }
}

public sealed class AppSession : IDisposable
{
    public required Application App { get; init; }
    public required UIA3Automation Automation { get; init; }
    public required Window Main { get; init; }
    public int ProcessId => App.ProcessId;

    public static AppSession Launch(ProcessStartInfo psi)
    {
        var app = Application.Launch(psi);
        var automation = new UIA3Automation();
        Window? main = null;
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < TimeSpan.FromSeconds(30))
        {
            try
            {
                main = app.GetMainWindow(automation, TimeSpan.FromSeconds(2));
                if (main is not null && !main.IsOffscreen) break;
            }
            catch { }
            Thread.Sleep(200);
        }
        if (main is null)
        {
            try { app.Kill(); } catch { }
            throw new InvalidOperationException("Application main window did not appear.");
        }
        // Wait until initial dashboard detection populated the game value.
        Ui.WaitForText(main, "GameValue", s => !string.IsNullOrWhiteSpace(s) && s != "-", 25000);
        try { main.SetForeground(); } catch { }
        return new AppSession { App = app, Automation = automation, Main = main };
    }

    public void Dispose()
    {
        try
        {
            if (!App.HasExited)
            {
                App.Kill();
            }
        }
        catch { }
        try { Automation.Dispose(); } catch { }
        try { App.Dispose(); } catch { }
    }
}
