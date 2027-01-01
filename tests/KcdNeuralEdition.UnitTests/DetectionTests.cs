using KcdNeuralEdition.Core.Detection;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Game;
using KcdNeuralEdition.Infrastructure.Platform;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class DetectionTests
{
    private const string LibraryFoldersVdf = """
        "libraryfolders"
        {
        	"0"
        	{
        		"path"		"C:\\Program Files (x86)\\Steam"
        		"label"		""
        		"apps"
        		{
        			"228980"		"220482207"
        		}
        	}
        	"1"
        	{
        		"path"		"D:\\SteamLibrary"
        		"apps"
        		{
        			"379430"		"87870617934"
        			"1771300"		"187302012343"
        		}
        	}
        }
        """;

    [Fact]
    public void Vdf_ParsesSteamLibraryFolders()
    {
        var libs = GameDetector.ParseSteamLibraryFolders(LibraryFoldersVdf, @"C:\Program Files (x86)\Steam");
        Assert.Equal(2, libs.Count);
        Assert.Equal(@"C:\Program Files (x86)\Steam", libs[0]);
        Assert.Equal(@"D:\SteamLibrary", libs[1]);
    }

    [Fact]
    public void Vdf_ParsesEscapedCharactersAndLegacyFormat()
    {
        var legacy = """
            "libraryfolders"
            {
            	"TimeNextStatsReport"		"12345"
            	"ContentStatsID"		"-42"
            	"1"		"E:\\Steam Library"
            }
            """;
        var libs = GameDetector.ParseSteamLibraryFolders(legacy, @"C:\Steam");
        Assert.Contains(@"E:\Steam Library", libs);
        Assert.Contains(@"C:\Steam", libs);
    }

    [Fact]
    public void Vdf_ParsesAppManifest()
    {
        var acf = "\"AppState\"\n{\n\t\"appid\"\t\t\"379430\"\n\t\"name\"\t\t\"Kingdom Come: Deliverance\"\n\t\"installdir\"\t\t\"KingdomComeDeliverance\"\n\t\"buildid\"\t\t\"22623230\"\n\t\"SizeOnDisk\"\t\t\"87870617934\"\n}\n";
        Assert.Equal("KingdomComeDeliverance", GameDetector.ParseSteamManifestInstallDir(acf));
        Assert.Equal("22623230", GameDetector.ParseSteamManifestBuildId(acf));
        Assert.Equal("87870617934", GameDetector.ParseSteamManifestSize(acf));
    }

    [Fact]
    public void Vdf_MalformedThrowsFormatException()
    {
        Assert.Throws<FormatException>(() => VdfParser.Parse("\"root\"\n{\n\"unterminated\"\n"));
    }

    private static string CreateFakeGame(string root, bool withData = true, bool withWhGame = true, bool secondGame = false)
    {
        var bin = Path.Combine(root, "Bin", secondGame ? "Win64MasterMasterEpicPGO" : "Win64");
        Directory.CreateDirectory(bin);
        File.WriteAllText(Path.Combine(bin, "KingdomCome.exe"), "fake exe " + Guid.NewGuid());
        if (withWhGame) File.WriteAllText(Path.Combine(bin, "WHGame.dll"), "fake whgame " + Guid.NewGuid());
        if (withData)
        {
            Directory.CreateDirectory(Path.Combine(root, "Data"));
            Directory.CreateDirectory(Path.Combine(root, "Engine"));
        }
        return root;
    }

    [Fact]
    public void GameDetector_ValidatesCompleteSteamBuild()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-game-" + Guid.NewGuid().ToString("N"));
        try
        {
            CreateFakeGame(root);
            var detector = new GameDetector();
            var g = detector.TryValidate(root, DetectionPlatform.Steam, "test", "22623230", 1234, out _);
            Assert.NotNull(g);
            Assert.Equal(CompatibilityStatus.Supported, g!.Status);
            Assert.Equal("1.9.8", g.GameVersion);
            Assert.Equal("22623230", g.BuildId);
            Assert.True(g.IsCompleteStructure);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void GameDetector_RejectsTransferredWin64WithoutGameData()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-w64-" + Guid.NewGuid().ToString("N"));
        try
        {
            CreateFakeGame(root, withData: false);
            var detector = new GameDetector();
            var g = detector.TryValidate(root, DetectionPlatform.Steam, "test", "22623230", null, out var reason);
            Assert.Null(g);
            Assert.Contains("incomplete", reason, StringComparison.OrdinalIgnoreCase);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void GameDetector_RejectsSecondGame()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-kcd2-" + Guid.NewGuid().ToString("N"), "KingdomComeDeliverance2");
        try
        {
            CreateFakeGame(root, secondGame: true);
            var detector = new GameDetector();
            var g = detector.TryValidate(root, DetectionPlatform.Steam, "test", null, null, out _);
            Assert.NotNull(g);
            Assert.True(g!.IsSecondGame);
            Assert.Equal(CompatibilityStatus.Unsupported, g.Status);
        }
        finally { Directory.Delete(Path.GetDirectoryName(root)!, true); }
    }

    [Fact]
    public void GameDetector_ExcludesReferenceDirectories()
    {
        var baseDir = Path.Combine(Path.GetTempPath(), "kcdne-excl-" + Guid.NewGuid().ToString("N"));
        try
        {
            var referenced = Path.Combine(baseDir, "AMD-Reference", "Win64");
            var nvidiaRef = Path.Combine(baseDir, "NVIDIA-Reference", "game");
            var good = Path.Combine(baseDir, "SteamLibrary", "KingdomComeDeliverance");
            CreateFakeGame(referenced);
            CreateFakeGame(nvidiaRef);
            CreateFakeGame(good);
            var detector = new GameDetector([baseDir]);
            Assert.True(detector.IsExcludedPath(referenced));
            Assert.True(detector.IsExcludedPath(nvidiaRef));
            Assert.True(detector.IsExcludedPath(good)); // excluded root is honoured
            var detector2 = new GameDetector();
            Assert.True(detector2.IsExcludedPath(Path.Combine(baseDir, "AMD-Reference", "x")));
            Assert.True(detector2.IsExcludedPath(Path.Combine(baseDir, "NVIDIA-Reference", "x")));
            Assert.False(detector2.IsExcludedPath(good));
        }
        finally { Directory.Delete(baseDir, true); }
    }

    [Fact]
    public void GameDetector_ManualPathAcceptsRootWin64AndExe()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-manual-" + Guid.NewGuid().ToString("N"));
        try
        {
            CreateFakeGame(root);
            var detector = new GameDetector();
            var fromRoot = detector.ResolveManualPath(root);
            var fromExe = detector.ResolveManualPath(Path.Combine(root, "Bin", "Win64", "KingdomCome.exe"));
            var fromBin = detector.ResolveManualPath(Path.Combine(root, "Bin", "Win64"));
            foreach (var g in new[] { fromRoot, fromExe, fromBin })
            {
                Assert.NotNull(g);
                Assert.Equal(Path.GetFullPath(root), g!.RootPath);
            }
            Assert.Null(detector.ResolveManualPath(Path.Combine(root, "non-existing")));
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void GameDetector_UnknownBuildIsNotSupported()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-unknown-" + Guid.NewGuid().ToString("N"));
        try
        {
            CreateFakeGame(root);
            var detector = new GameDetector();
            var g = detector.TryValidate(root, DetectionPlatform.Steam, "test", "99999999", null, out _);
            Assert.NotNull(g);
            Assert.Equal(CompatibilityStatus.Unknown, g!.Status);
        }
        finally { Directory.Delete(root, true); }
    }

    [Fact]
    public void GameDetector_NonSteamKnownBuildIsExperimental()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-gog-" + Guid.NewGuid().ToString("N"));
        try
        {
            CreateFakeGame(root);
            var detector = new GameDetector();
            var g = detector.TryValidate(root, DetectionPlatform.Gog, "test", "22623230", null, out _);
            Assert.NotNull(g);
            Assert.Equal(CompatibilityStatus.Experimental, g!.Status);
        }
        finally { Directory.Delete(root, true); }
    }

    [Theory]
    [InlineData("32.0.16.2147", "621.47")]
    [InlineData("31.0.15.3699", "536.99")]
    [InlineData("garbage", null)]
    public void FriendlyDriverVersion_ConvertsNvidiaScheme(string raw, string? expected)
    {
        var vendor = raw == "garbage" ? GpuVendor.Amd : GpuVendor.Nvidia;
        var result = DxgiGpuDetector.FriendlyDriverVersion(vendor, raw == "garbage" ? "garbage" : raw);
        Assert.Equal(expected ?? "garbage", result);
    }
}
