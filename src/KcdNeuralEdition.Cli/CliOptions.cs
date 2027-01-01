using KcdNeuralEdition.Core;

namespace KcdNeuralEdition.Cli;

public sealed class CliOptions
{
    public List<string> Commands { get; } = [];
    public string? Profile { get; set; }
    public string? GamePath { get; set; }
    public bool Offline { get; set; }
    public bool Json { get; set; }
    public bool Verbose { get; set; }
    public string? Output { get; set; }
    public bool DryRun { get; set; }
    public bool AdoptExisting { get; set; }
    public string? UserWeights { get; set; }
    public string? ImportWeights { get; set; }
    public string? ImportArchive { get; set; }
    public string? Language { get; set; }
    public string? BackupId { get; set; }
    public List<string> SetValues { get; } = [];
    public bool Help { get; set; }
    public bool Version { get; set; }
    public bool Force { get; set; }
    public string? UpdateFeed { get; set; }
    public string? SkipUpdate { get; set; }

    public static readonly string[] KnownCommands =
    [
        "--detect", "--status", "--diagnose", "--verify", "--list-profiles", "--install", "--profile",
        "--repair", "--restore", "--uninstall", "--dry-run", "--game-path", "--offline", "--json", "--verbose",
        "--output", "--help", "-h", "--version", "--export-diagnostics", "--import-weights", "--import-archive",
        "--list-backups", "--launch", "--adopt-existing", "--user-weights", "--set", "--lang", "--backup-id", "--force",
        "--backup", "--recover", "--check-updates", "--update-feed", "--skip-update",
    ];
}

public sealed class CliParseException(string message) : Exception(message);

public static class CliParser
{
    public static CliOptions Parse(string[] args)
    {
        var o = new CliOptions();
        for (var i = 0; i < args.Length; i++)
        {
            var a = args[i];
            string? Next(string name)
            {
                if (i + 1 >= args.Length)
                {
                    throw new CliParseException($"Option {name} requires a value.");
                }
                return args[++i];
            }

            switch (a.ToLowerInvariant())
            {
                case "--detect": o.Commands.Add("detect"); break;
                case "--status": o.Commands.Add("status"); break;
                case "--diagnose": o.Commands.Add("diagnose"); break;
                case "--export-diagnostics": o.Commands.Add("export-diagnostics"); break;
                case "--verify": o.Commands.Add("verify"); break;
                case "--list-profiles": o.Commands.Add("list-profiles"); break;
                case "--list-backups": o.Commands.Add("list-backups"); break;
                case "--install":
                    if (!o.Commands.Contains("install")) o.Commands.Add("install");
                    break;
                case "--profile":
                    if (!o.Commands.Contains("install") && !o.Commands.Contains("restore") && !o.Commands.Contains("uninstall")) o.Commands.Add("install");
                    else if (o.Commands.Contains("restore") || o.Commands.Contains("uninstall")) o.Commands.Add("__conflict__");
                    o.Profile = Next("--profile");
                    break;
                case "--repair": o.Commands.Add("repair"); break;
                case "--backup": o.Commands.Add("backup"); break;
                case "--recover": o.Commands.Add("recover"); break;
                case "--check-updates": o.Commands.Add("check-updates"); break;
                case "--update-feed": o.UpdateFeed = Next("--update-feed"); break;
                case "--skip-update":
                    o.Commands.Add("skip-update");
                    o.SkipUpdate = Next("--skip-update");
                    break;
                case "--restore": o.Commands.Add("restore"); break;
                case "--uninstall": o.Commands.Add("uninstall"); break;
                case "--launch": o.Commands.Add("launch"); break;
                case "--import-weights":
                    o.Commands.Add("import-weights");
                    o.ImportWeights = Next("--import-weights");
                    break;
                case "--import-archive":
                    o.Commands.Add("import-archive");
                    o.ImportArchive = Next("--import-archive");
                    break;
                case "--game-path":
                    o.GamePath = Next("--game-path");
                    break;
                case "--offline": o.Offline = true; break;
                case "--json": o.Json = true; break;
                case "--verbose": o.Verbose = true; break;
                case "--dry-run": o.DryRun = true; break;
                case "--adopt-existing": o.AdoptExisting = true; break;
                case "--force": o.Force = true; break;
                case "--output":
                    o.Output = Next("--output");
                    break;
                case "--user-weights":
                    o.UserWeights = Next("--user-weights");
                    break;
                case "--set":
                    o.SetValues.Add(Next("--set")!);
                    break;
                case "--lang":
                    o.Language = Next("--lang");
                    break;
                case "--backup-id":
                    o.BackupId = Next("--backup-id");
                    break;
                case "--help":
                case "-h":
                case "/?":
                    o.Help = true;
                    break;
                case "--version":
                    o.Version = true;
                    break;
                default:
                    throw new CliParseException($"Unknown argument '{a}'. Use --help for usage.");
            }
        }
        return o;
    }

    public static string HelpText => $"""
        KCD Neural Edition — graphics installer for Kingdom Come: Deliverance (v{AppInfo.Version})

        USAGE
          KcdNeuralEdition.exe <command> [options]

        COMMANDS
          --detect                     Detect the game installation and hardware
          --status                     Show install state, active profile and runtime verification
          --diagnose                   Run diagnostics and analyse the last game run
          --export-diagnostics         Create a sanitized diagnostic ZIP (path via --output)
          --verify                     Verify installed files, configuration and backups
          --list-profiles              List profiles with compatibility and expected resolutions
          --list-backups               List backups for the detected game
          --install                    Install using the recommended profile (or --profile)
          --profile <key>              Install or switch to the profile <key>
          --repair                     Re-apply the active profile from verified components
          --backup                     Create a verified backup snapshot of the current game files
          --recover                    Roll back an interrupted installation transaction (journal)
          --restore                    Restore the original game (remove the integration)
          --uninstall                  Remove the KCD Neural Edition integration
          --import-weights <folder>    Validate user-provided Mochi model weights (SHA-256)
          --import-archive <file>      Verify and cache an official component archive (offline)
          --check-updates              Check the configured update feed (nothing is installed automatically)
          --update-feed <url|file>     Override the update feed for --check-updates (HTTPS URL or local JSON)
          --skip-update <id@version>   Remember a specific offered version as skipped
          --launch                     Launch Kingdom Come: Deliverance

        OPTIONS
          --game-path <path>           Game root, Bin\Win64 folder or KingdomCome.exe
          --offline                    Use only verified locally cached archives
          --dry-run                    Show the plan without changing anything
          --adopt-existing             Adopt known existing KCDDLSS components (creates a backup)
          --user-weights <folder>      Folder with user-provided Mochi weights (AMD NR profiles)
          --set key=value              Override a managed setting (custom profiles only; repeatable)
          --backup-id <id>             Backup to restore with --restore
          --lang <en|ru|fr>            Output language for CLI messages
          --json                       Machine-readable JSON on stdout (logs go to stderr)
          --verbose                    Detailed technical log on stderr
          --output <file>              Write JSON result (or diagnostic ZIP) to a file
          --help                       Show this help
          --version                    Show version

        EXIT CODES
          0 success · 1 general error · 2 invalid arguments · 3 game not found · 4 unsupported
          5 install failed · 6 verification failed · 7 conflict · 8 component/offline error
          9 cancelled · 10 not installed · 11 restore failed

        Frame Generation is always OFF. KCD Neural Edition is not affiliated with Warhorse Studios,
        NVIDIA, AMD or the authors of third-party components.
        """;
}
