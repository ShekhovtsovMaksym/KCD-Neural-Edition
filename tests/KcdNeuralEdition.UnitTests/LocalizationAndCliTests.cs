using System.Text.RegularExpressions;
using KcdNeuralEdition.Cli;
using KcdNeuralEdition.Core.Localization;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public static class RepoRoot
{
    public static string Find()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "KcdNeuralEdition.sln")) || Directory.Exists(Path.Combine(dir.FullName, "profiles")) && File.Exists(Path.Combine(dir.FullName, "profiles", "catalog.json")))
            {
                return dir.FullName;
            }
            dir = dir.Parent;
        }
        throw new InvalidOperationException("Repository root not found from " + AppContext.BaseDirectory);
    }
}

public class LocalizationAndCliTests
{
    [Fact]
    public void AllCultures_HaveIdenticalKeySets()
    {
        var loc = new LocalizationService();
        var en = loc.GetCatalog("en");
        Assert.True(en.Count > 100, $"expected a substantial English catalog, got {en.Count}");
        foreach (var culture in new[] { "ru", "fr" })
        {
            var other = loc.GetCatalog(culture);
            var missing = en.Keys.Except(other.Keys, StringComparer.OrdinalIgnoreCase).ToList();
            var extra = other.Keys.Except(en.Keys, StringComparer.OrdinalIgnoreCase).ToList();
            Assert.True(missing.Count == 0, $"{culture} is missing keys: {string.Join(", ", missing.Take(10))}");
            Assert.True(extra.Count == 0, $"{culture} has unknown keys: {string.Join(", ", extra.Take(10))}");
            foreach (var key in en.Keys)
            {
                Assert.False(string.IsNullOrWhiteSpace(other[key]), $"{culture}:{key} is empty");
            }
        }
    }

    [Fact]
    public void CultureNormalization_FallsBackToEnglish()
    {
        var loc = new LocalizationService();
        Assert.Equal("ru", LocalizationService.NormalizeCulture("ru-RU"));
        Assert.Equal("fr", LocalizationService.NormalizeCulture("FR"));
        Assert.Equal("en", LocalizationService.NormalizeCulture("de-DE"));
        Assert.Equal("en", LocalizationService.NormalizeCulture(null));
        loc.SetCulture("ru");
        Assert.Equal("ru", loc.CurrentCulture);
        var changed = 0;
        loc.CultureChanged += (_, _) => changed++;
        loc.SetCulture("fr");
        loc.SetCulture("fr");
        Assert.Equal(1, changed);
        Assert.Equal("Dashboard", loc.Get("en", "nav.dashboard"));
        Assert.NotEqual(loc.Get("ru", "nav.dashboard"), loc.Get("en", "nav.dashboard"));
        Assert.Equal("missing.key.value", loc.Get("missing.key.value"));
    }

    [Fact]
    public void AllLocalizationKeysUsedInXamlAndViewModels_ExistInResources()
    {
        var root = RepoRoot.Find();
        var loc = new LocalizationService();
        var catalog = loc.GetCatalog("en");
        var missing = new List<string>();
        var xamlFiles = Directory.EnumerateFiles(Path.Combine(root, "src", "KcdNeuralEdition.App"), "*.xaml", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
        foreach (var file in xamlFiles)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"\{loc:Loc\s+([A-Za-z0-9_\.]+)\}"))
            {
                var key = m.Groups[1].Value;
                if (!catalog.ContainsKey(key)) missing.Add($"{Path.GetFileName(file)}: {key}");
            }
        }
        var csFiles = Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories)
            .Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar));
        foreach (var file in csFiles)
        {
            var text = File.ReadAllText(file);
            foreach (Match m in Regex.Matches(text, @"(?:loc|Loc)\[""([A-Za-z0-9_\.]+)""\]"))
            {
                var key = m.Groups[1].Value;
                if (!catalog.ContainsKey(key)) missing.Add($"{Path.GetFileName(file)}: {key}");
            }
        }
        Assert.True(missing.Count == 0, "Missing localization keys: " + string.Join("; ", missing.Distinct()));
    }

    [Fact]
    public void BusinessLogicProjects_DoNotContainUserFacingRussianStrings()
    {
        // Localization policy: business logic (Core, Diagnostics, Infrastructure) must not embed localized UI text.
        var root = RepoRoot.Find();
        var offenders = new List<string>();
        foreach (var project in new[] { "KcdNeuralEdition.Core", "KcdNeuralEdition.Diagnostics", "KcdNeuralEdition.Infrastructure" })
        {
            foreach (var file in Directory.EnumerateFiles(Path.Combine(root, "src", project), "*.cs", SearchOption.AllDirectories))
            {
                if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) || file.Contains(Path.DirectorySeparatorChar + "bin" + Path.DirectorySeparatorChar)) continue;
                var text = File.ReadAllText(file);
                if (Regex.IsMatch(text, "[А-Яа-яЁё]{4,}")) offenders.Add(Path.GetFileName(file));
            }
        }
        Assert.True(offenders.Count == 0, "Cyrillic text found in business logic: " + string.Join(", ", offenders));
    }

    [Fact]
    public void CliParser_ParsesAllDocumentedCommands()
    {
        var o = CliParser.Parse(["--profile", "nvidia-quality", "--game-path", @"D:\Game", "--offline", "--json", "--verbose", "--dry-run", "--adopt-existing", "--output", "out.json", "--set", "Preset=CNN", "--lang", "ru", "--user-weights", @"D:\w"]);
        Assert.Equal(["install"], o.Commands);
        Assert.Equal("nvidia-quality", o.Profile);
        Assert.Equal(@"D:\Game", o.GamePath);
        Assert.True(o.Offline && o.Json && o.Verbose && o.DryRun && o.AdoptExisting);
        Assert.Equal("out.json", o.Output);
        Assert.Equal(["Preset=CNN"], o.SetValues);
        Assert.Equal("ru", o.Language);
        Assert.Equal(@"D:\w", o.UserWeights);

        foreach (var cmd in new[] { "--detect", "--status", "--diagnose", "--verify", "--list-profiles", "--install", "--repair", "--restore", "--uninstall", "--list-backups", "--launch" })
        {
            var parsed = CliParser.Parse([cmd]);
            Assert.Single(parsed.Commands);
        }
        Assert.True(CliParser.Parse(["--help"]).Help);
        Assert.True(CliParser.Parse(["--version"]).Version);
        // --install combined with --profile is one install command
        var combo = CliParser.Parse(["--install", "--profile", "nvidia-quality", "--dry-run"]);
        Assert.Equal(["install"], combo.Commands);
        Assert.Equal("nvidia-quality", combo.Profile);
    }

    [Fact]
    public void CliParser_RejectsUnknownOrIncompleteArguments()
    {
        Assert.Throws<CliParseException>(() => CliParser.Parse(["--unknown-flag"]));
        Assert.Throws<CliParseException>(() => CliParser.Parse(["--profile"]));
        Assert.Throws<CliParseException>(() => CliParser.Parse(["--game-path"]));
        Assert.Throws<CliParseException>(() => CliParser.Parse(["--output"]));
    }

    [Fact]
    public void HelpText_DocumentsCommandsAndExitCodes()
    {
        var help = CliParser.HelpText;
        foreach (var token in new[] { "--detect", "--status", "--diagnose", "--verify", "--list-profiles", "--install", "--profile", "--repair", "--restore", "--uninstall", "--dry-run", "--game-path", "--offline", "--json", "--verbose", "--output", "--help", "--version", "EXIT CODES" })
        {
            Assert.Contains(token, help);
        }
    }
}
