using KcdNeuralEdition.Core;
using KcdNeuralEdition.Core.Compatibility;
using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Localization;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Infrastructure.Components;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Install;
using KcdNeuralEdition.Infrastructure.Logging;
using KcdNeuralEdition.Infrastructure.Platform;
using KcdNeuralEdition.Infrastructure.State;
using KcdNeuralEdition.Infrastructure.Updates;

namespace KcdNeuralEdition.Infrastructure.Hosting;

/// <summary>Composition root shared by the WPF application and the CLI. Both front-ends exercise exactly the same installation engine.</summary>
public sealed class KcdNeuralEngine
{
    public AppPaths Paths { get; }
    public SettingsService Settings { get; }
    public LocalizationService Localization { get; }
    public FileLogger Logger { get; }
    public ComponentCatalog Components { get; }
    public ProfileCatalog Profiles { get; private set; }
    public UserProfileStore UserProfiles { get; }
    public ComponentStore Store { get; }
    public InstallationService Installer { get; }
    public UpdateService Updates { get; }
    public GameDetector Detector { get; private set; }
    private readonly Func<HardwareSnapshot> _hardwareProvider;

    private KcdNeuralEngine(AppPaths paths, SettingsService settings, LocalizationService localization, FileLogger logger,
        ComponentCatalog components, ProfileCatalog profiles, UserProfileStore userProfiles, ComponentStore store, InstallationService installer, GameDetector detector,
        Func<HardwareSnapshot> hardwareProvider, UpdateService updates)
    {
        Paths = paths;
        Settings = settings;
        Localization = localization;
        Logger = logger;
        Components = components;
        Profiles = profiles;
        UserProfiles = userProfiles;
        Store = store;
        Installer = installer;
        Detector = detector;
        Updates = updates;
        _hardwareProvider = hardwareProvider;
        Localization.SetCulture(settings.Current.Language);
    }

    public static KcdNeuralEngine Create(AppPaths? paths = null, Func<HardwareSnapshot>? hardwareProvider = null, string? settingsLanguageOverride = null)
    {
        paths ??= new AppPaths();
        paths.EnsureCreated();
        var settings = new SettingsService(paths.SettingsFile);
        var localization = new LocalizationService();
        var logger = new FileLogger(paths.AppLogFile, settings.Current.KeepDetailedLogs);
        var components = ComponentCatalog.LoadEmbedded();
        var embeddedProfiles = ProfileCatalog.LoadEmbedded();
        var userProfiles = new UserProfileStore(paths.UserProfilesDirectory, embeddedProfiles);
        var profiles = userProfiles.BuildCatalog();
        var store = new ComponentStore(paths, logger);
        hardwareProvider ??= DefaultHardwareProvider;
        var exclusions = settings.Current.ExcludedGamePaths.Concat([paths.DataRoot]).ToList();
        var detector = new GameDetector(exclusions);
        var installer = new InstallationService(paths, components, profiles, store, logger, hardwareProvider, detector);
        var updates = new UpdateService(settings, logger);
        logger.Info("app", $"{AppInfo.ProductName} {AppInfo.Version} started (data root: {paths.DataRoot}, portable: {paths.IsPortable})");
        var engine = new KcdNeuralEngine(paths, settings, localization, logger, components, profiles, userProfiles, store, installer, detector, hardwareProvider, updates);
        if (!string.IsNullOrWhiteSpace(settingsLanguageOverride))
        {
            localization.SetCulture(settingsLanguageOverride);
        }
        return engine;
    }

    private static HardwareSnapshot DefaultHardwareProvider()
    {
        var overrideGpu = Environment.GetEnvironmentVariable("KCDNE_GPU_OVERRIDE");
        var displayOverride = Environment.GetEnvironmentVariable("KCDNE_DISPLAY_OVERRIDE");
        if (!string.IsNullOrWhiteSpace(overrideGpu) || !string.IsNullOrWhiteSpace(displayOverride))
        {
            var snapshot = SystemInfoProvider.Detect(null, overrideGpu);
            if (!string.IsNullOrWhiteSpace(displayOverride))
            {
                var parts = displayOverride.Split('x');
                if (parts.Length >= 2 && int.TryParse(parts[0], out var w) && int.TryParse(parts[1], out var h))
                {
                    snapshot = snapshot with { Displays = [new DisplayInfo { DeviceName = "\\\\.\\DISPLAY1", Width = w, Height = h, RefreshRate = 60, IsPrimary = true }] };
                }
            }
            return snapshot;
        }
        // Never hardcode machine data: DXGI + display APIs only.
        return KcdNeuralEdition.Infrastructure.Platform.SystemInfoProvider.Detect(null);
    }

    /// <summary>Rebuilds the effective profile catalog after user profile files changed on disk.</summary>
    public void ReloadProfiles()
    {
        Profiles = UserProfiles.BuildCatalog();
        Installer.UpdateProfiles(Profiles);
        Logger.Info("profiles", $"Profile catalog reloaded: {Profiles.Profiles.Count} profiles ({Profiles.Profiles.Count(p => p.IsCustom)} custom).");
    }

    public void RefreshDetector()
    {
        var exclusions = Settings.Current.ExcludedGamePaths.Concat([Paths.DataRoot]).ToList();
        Detector = new GameDetector(exclusions);
    }

    public HardwareSnapshot DetectHardware()
    {
        var snapshot = _hardwareProvider();
        if (string.IsNullOrWhiteSpace(Environment.GetEnvironmentVariable("KCDNE_GPU_OVERRIDE")) && !string.IsNullOrWhiteSpace(Settings.Current.SelectedAdapterLuid))
        {
            var selected = DxgiGpuDetector.SelectDefault(snapshot.Gpus, Settings.Current.SelectedAdapterLuid);
            if (selected is not null)
            {
                snapshot = snapshot with { SelectedGpu = selected };
            }
        }
        return snapshot;
    }

    public GpuInfo? SelectedGpu => DetectHardware().SelectedGpu;

    public DisplayInfo? PrimaryDisplay => DetectHardware().PrimaryDisplay ?? SystemInfoProvider.DetectPrimaryDisplay();

    public GameDetectionResult DetectGame()
    {
        RefreshDetector();
        var result = Detector.DetectAll();
        // Configured manual path takes priority when valid.
        if (!string.IsNullOrWhiteSpace(Settings.Current.GamePath))
        {
            var manual = Detector.ResolveManualPath(Settings.Current.GamePath);
            if (manual is not null && manual.Status is CompatibilityStatus.Supported or CompatibilityStatus.Experimental)
            {
                result.Installations.RemoveAll(i => string.Equals(i.RootPath, manual.RootPath, StringComparison.OrdinalIgnoreCase));
                result.Installations.Insert(0, manual);
            }
        }
        return result;
    }

    public GameInstallation? FindInstalledGame()
    {
        var result = DetectGame();
        var best = result.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Supported)
                   ?? result.Installations.FirstOrDefault(i => i.Status == CompatibilityStatus.Experimental);
        return best;
    }

    public InstallManifest? CurrentManifest(GameInstallation? game) => game is null ? null : Installer.LoadManifest(game);

    /// <summary>True when the user selected offline mode in settings or via the KCDNE_OFFLINE=1 test/deployment hook.</summary>
    public bool IsOfflineMode => Settings.Current.OfflineMode || Environment.GetEnvironmentVariable("KCDNE_OFFLINE") == "1";

    /// <summary>Checks whether the user-provided model weights required by a profile are already present and verified in the game folder.</summary>
    public UserWeightsCheck CheckWeightsInGame(GameInstallation game, ProfileDefinition profile)
    {
        if (!profile.RequiresNeuralModel)
        {
            return new UserWeightsCheck();
        }
        var artifact = Components.GetUserArtifact("mochi-model-weights");
        return artifact is null
            ? new UserWeightsCheck { MissingFiles = ["mochi-model-weights"] }
            : UserProvidedFileInspector.InspectGame(artifact, game.BinDirectory);
    }

    public UserWeightsCheck CheckWeightsFolder(string folder)
    {
        var artifact = Components.GetUserArtifact("mochi-model-weights");
        return artifact is null
            ? new UserWeightsCheck { MissingFiles = ["mochi-model-weights"] }
            : UserProvidedFileInspector.InspectFolder(artifact, folder);
    }

    public ProfileDefinition? RecommendedProfile(GpuInfo? gpu, DisplayInfo? display)
        => ProfileRecommender.Recommend(Profiles, gpu ?? SelectedGpu, display ?? PrimaryDisplay);

    public CompatibilityReport Compatibility(GameInstallation? game, HardwareSnapshot? hardware, ProfileDefinition? profile)
        => CompatibilityAnalyzer.Analyze(game, hardware ?? DetectHardware(), profile);

    public ComponentResolution ResolveComponents(ProfileDefinition profile, GpuInfo? gpu = null)
        => ComponentResolver.Resolve(Components, profile.Backend, profile, gpu ?? SelectedGpu);

    public string LaunchGame(GameInstallation game)
    {
        if (!File.Exists(game.ExecutablePath))
        {
            throw new FileNotFoundException("KingdomCome.exe was not found.", game.ExecutablePath);
        }
        var psi = new System.Diagnostics.ProcessStartInfo
        {
            FileName = game.ExecutablePath,
            WorkingDirectory = game.RootPath,
            UseShellExecute = false,
        };
        var proc = System.Diagnostics.Process.Start(psi);
        Logger.Info("launch", $"Launched game process (pid {proc?.Id})");
        return $"Game launched (PID {proc?.Id}).";
    }
}
