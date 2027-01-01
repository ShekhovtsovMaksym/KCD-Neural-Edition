using KcdNeuralEdition.Core.Components;
using KcdNeuralEdition.Core.Configuration;
using KcdNeuralEdition.Core.Ini;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Core.Profiles;
using KcdNeuralEdition.Core.Security;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class ManifestAndConfigTests
{
    [Fact]
    public void EmbeddedComponentManifest_IsValidAndHasRealChecksums()
    {
        var catalog = ComponentCatalog.LoadEmbedded();
        Assert.True(catalog.Components.Count >= 6);
        foreach (var c in catalog.Components.Where(c => c.AcquisitionMethod == AcquisitionMethod.OfficialDownload))
        {
            Assert.True(Uri.TryCreate(c.DownloadUrl, UriKind.Absolute, out var uri) && uri.Scheme == "https", $"{c.Id} needs https URL");
            Assert.True(Hashing.IsValidSha256(c.Sha256), $"{c.Id} needs a real SHA-256");
            Assert.True(c.SizeBytes > 0);
            Assert.NotEmpty(c.Files);
            Assert.NotEmpty(c.RequiredFiles);
            Assert.Contains(c.VerificationStatus, new[] { VerificationStatus.HardwareVerified, VerificationStatus.IntegrationTested });
        }
        var weights = catalog.Get("mochi-model-weights");
        Assert.Equal(AcquisitionMethod.UserProvidedFile, weights.AcquisitionMethod);
        Assert.Null(weights.DownloadUrl);
        Assert.False(weights.Redistributable);
        Assert.NotNull(catalog.GetUserArtifact("mochi-model-weights"));
        var nr = catalog.Get("nvidia-dlssnr");
        Assert.Equal(AcquisitionMethod.ManualAcquisitionRequired, nr.AcquisitionMethod);
        Assert.Null(nr.DownloadUrl);
        Assert.False(nr.Redistributable);
    }

    [Fact]
    public void EmbeddedComponentManifest_ThirdPartyComponents_AreNeverRedistributable_AndDownloadOnlyFromOfficialRepository()
    {
        var catalog = ComponentCatalog.LoadEmbedded();
        Assert.NotEmpty(catalog.Components);
        foreach (var c in catalog.Components)
        {
            Assert.False(c.Redistributable, $"{c.Id} must not be redistributable by KCD Neural Edition");
            Assert.False(string.IsNullOrWhiteSpace(c.License), $"{c.Id} needs a license description");
            Assert.True(Uri.TryCreate(c.ProjectUrl, UriKind.Absolute, out var projectUri) && projectUri.Scheme == "https", $"{c.Id} needs an https projectUrl");
            if (c.AcquisitionMethod == AcquisitionMethod.OfficialDownload)
            {
                Assert.False(string.IsNullOrWhiteSpace(c.LicenseUrl), $"{c.Id} needs a licenseUrl");
                Assert.True(Uri.TryCreate(c.DownloadUrl, UriKind.Absolute, out var downloadUri) && downloadUri.Scheme == "https", $"{c.Id} needs an https downloadUrl");
                Assert.Equal("github.com", downloadUri!.Host);
                Assert.Equal(projectUri!.Host, downloadUri.Host);
                // The download must belong to the same official upstream repository as the project page.
                var projectPath = projectUri.AbsolutePath.Trim('/').Split('/');
                var downloadPath = downloadUri.AbsolutePath.Trim('/').Split('/');
                Assert.True(projectPath.Length >= 2 && downloadPath.Length >= 2
                    && projectPath[0].Equals(downloadPath[0], StringComparison.OrdinalIgnoreCase)
                    && projectPath[1].Equals(downloadPath[1], StringComparison.OrdinalIgnoreCase),
                    $"{c.Id}: downloadUrl must point to the official project repository");
                Assert.Contains("/releases/", downloadUri.AbsolutePath, StringComparison.Ordinal);
            }
            else
            {
                Assert.True(string.IsNullOrWhiteSpace(c.DownloadUrl), $"{c.Id}: non-download components must not define a downloadUrl");
            }
        }
    }

    [Theory]
    [InlineData("{\"schema\":1,\"components\":[{\"id\":\"x\",\"name\":\"X\",\"version\":\"1\",\"author\":\"a\",\"projectUrl\":\"https://x\",\"downloadUrl\":\"https://x/a.zip\",\"archiveName\":\"a.zip\",\"sizeBytes\":10,\"sha256\":\"not-a-sha\",\"acquisitionMethod\":\"OfficialDownload\",\"files\":[{\"archivePath\":\"a\",\"destination\":\"a\"}]}]}", "SHA-256")]
    [InlineData("{\"schema\":1,\"components\":[{\"id\":\"x\",\"name\":\"X\",\"version\":\"1\",\"author\":\"a\",\"projectUrl\":\"https://x\",\"downloadUrl\":\"http://x/a.zip\",\"archiveName\":\"a.zip\",\"sizeBytes\":10,\"sha256\":\"c3f1cb331f79d1f359fd330019fddbdd576720ec918a28107755d0ede596aa8e\",\"acquisitionMethod\":\"OfficialDownload\",\"files\":[{\"archivePath\":\"a\",\"destination\":\"a\"}]}]}", "https")]
    [InlineData("{\"schema\":1,\"components\":[{\"id\":\"x\",\"name\":\"X\",\"version\":\"1\",\"author\":\"a\",\"projectUrl\":\"https://x\",\"acquisitionMethod\":\"LocalImport\",\"downloadUrl\":\"https://x/a.zip\",\"dependencies\":[\"missing\"]}]}", "not")]
    [InlineData("{\"schema\":1,\"components\":[{\"id\":\"x\",\"name\":\"X\",\"version\":\"1\",\"author\":\"a\",\"projectUrl\":\"https://x\",\"acquisitionMethod\":\"OfficialDownload\",\"downloadUrl\":\"https://x/a.zip\",\"archiveName\":\"a.zip\",\"sizeBytes\":10,\"sha256\":\"c3f1cb331f79d1f359fd330019fddbdd576720ec918a28107755d0ede596aa8e\",\"files\":[]}]}", "extraction rule")]
    public void ComponentManifest_RejectsInvalidDefinitions(string json, string expectedMessagePart)
    {
        var ex = Assert.Throws<InvalidOperationException>(() => ComponentCatalog.Load(json));
        Assert.Contains(expectedMessagePart, ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void ProfileCatalog_RejectsPolicyViolations()
    {
        const string fg = """
            {"schema":1,"profiles":[{"key":"bad","code":"X-1","name":"Bad","description":"d","backend":"Nvidia","frameGeneration":true,"kcddlss":{"Mode":"Quality","FrameGeneration":"0"}}]}
            """;
        Assert.Throws<InvalidOperationException>(() => ProfileCatalog.Load(fg));
        const string ngx = """
            {"schema":1,"profiles":[{"key":"bad","code":"X-1","name":"Bad","description":"d","backend":"Nvidia","kcddlss":{"Mode":"Quality","FrameGeneration":"0","NgxDll":"AMDNR\\OptiScaler.dll"}}]}
            """;
        Assert.Throws<InvalidOperationException>(() => ProfileCatalog.Load(ngx));
        const string amdFg = """
            {"schema":1,"profiles":[{"key":"bad","code":"X-1","name":"Bad","description":"d","backend":"Amd","kcddlss":{"Mode":"Performance","FrameGeneration":"0","NgxDll":"AMDNR\\OptiScaler.dll"},"amdnr":{"FrameGen.Enabled":"true"}}]}
            """;
        Assert.Throws<InvalidOperationException>(() => ProfileCatalog.Load(amdFg));
    }

    [Fact]
    public void KcddlssIni_NvidiaProfile_HasNoNgxDll_AndFrameGenOff()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var text = ConfigGenerator.BuildKcddlssIniText(catalog.Get(ProfileKeys.NvidiaQuality));
        var doc = IniDocument.Parse(text);
        Assert.Equal("Quality", doc.Get("Mode"));
        Assert.Equal("Transformer", doc.Get("Preset"));
        Assert.Equal("0", doc.Get("FrameGeneration"));
        Assert.Equal("0", doc.Get("Sharpness"));
        Assert.False(doc.ContainsKey("NgxDll"));
        Assert.Contains("; KCD DLSS settings", text);
    }

    [Fact]
    public void KcddlssIni_AmdProfile_ForcesAmdnrProvider()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var doc = IniDocument.Parse(ConfigGenerator.BuildKcddlssIniText(catalog.Get(ProfileKeys.AmdQuality)));
        Assert.Equal("Performance", doc.Get("Mode"));
        Assert.Equal(@"AMDNR\OptiScaler.dll", doc.Get("NgxDll"));
        Assert.Equal("0", doc.Get("FrameGeneration"));
        Assert.Equal("1", doc.Get("ShowInfo"));
    }

    [Fact]
    public void SwitchingNvidiaToDlaa_RemovesNgxDllAndPreservesUserKeys()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var doc = IniDocument.Parse("; my note\nMode = Performance\nNgxDll = AMDNR\\OptiScaler.dll\nExec = r_DLSSInfo 1\nFrameGeneration = 0\nSharpness = 0.3\n");
        ConfigGenerator.ApplyKcddlssSettings(doc, catalog.Get(ProfileKeys.NvidiaDlaa));
        var text = doc.ToText();
        Assert.Equal("DLAA", doc.Get("Mode"));
        Assert.Null(doc.Get("NgxDll"));
        Assert.DoesNotContain("NgxDll", text);
        Assert.Contains("; my note", text);
        Assert.Equal("r_DLSSInfo 1", doc.Get("Exec"));
        Assert.Equal("0", doc.Get("FrameGeneration"));
    }

    [Fact]
    public void CustomOverrides_Validation()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var custom = catalog.Get(ProfileKeys.NvidiaCustom);
        var settings = ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["Preset"] = "CNN", ["Mode"] = "Balanced", ["Sharpness"] = "0.6" });
        Assert.Equal("CNN", settings["Preset"]);
        Assert.Equal("Balanced", settings["Mode"]);
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["FrameGeneration"] = "2" }));
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["Mode"] = "Turbo" }));
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["NgxDll"] = "evil.dll" }));
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["Sharpness"] = "4" }));
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveKcddlssSettings(custom, new Dictionary<string, string> { ["UnknownKey"] = "1" }));
    }

    [Fact]
    public void AmdnrSettings_MapDottedKeysToSections()
    {
        var catalog = ProfileCatalog.LoadEmbedded();
        var quality = catalog.Get(ProfileKeys.AmdQuality);
        var baseIni = IniDocument.Parse("; OptiScaler config\n[Upscalers]\nDx11Upscaler = auto\n\n[DlssNr]\n; nr comment\nEnabled = false\nPasses = 1\n");
        Assert.True(ConfigGenerator.ApplyAmdnrSettings(baseIni, quality));
        var text = baseIni.ToText();
        Assert.Contains("; OptiScaler config", text);
        Assert.Contains("; nr comment", text);
        Assert.Equal("ffx_12", baseIni.Get("Dx11Upscaler", "Upscalers"));
        Assert.Equal("true", baseIni.Get("Enabled", "DlssNr"));
        Assert.Equal("mochizuki", baseIni.Get("NrBackend", "DlssNr"));
        Assert.Equal("pre", baseIni.Get("AmdPlacement", "DlssNr"));
        Assert.Equal("AMDNR\\OptiScaler", baseIni.Get("OptiDllPath", "Libraries"));
        Assert.Empty(ConfigGenerator.CompareAmdnrSettings(quality.Amdnr, baseIni));

        var foveated = catalog.Get(ProfileKeys.AmdFoveated);
        ConfigGenerator.ApplyAmdnrSettings(baseIni, foveated);
        Assert.Equal("true", baseIni.Get("AmdFoveatedNr", "DlssNr"));
        ConfigGenerator.ApplyAmdnrSettings(baseIni, catalog.Get(ProfileKeys.AmdAfterUpscaling));
        Assert.Equal("post", baseIni.Get("AmdPlacement", "DlssNr"));
        ConfigGenerator.ApplyAmdnrSettings(baseIni, catalog.Get(ProfileKeys.AmdFsrOnly));
        Assert.Equal("false", baseIni.Get("Enabled", "DlssNr"));
        Assert.Equal("pre", baseIni.Get("AmdPlacement", "DlssNr"));

        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveAmdnrSettings(quality, new Dictionary<string, string> { ["FrameGen.Enabled"] = "true" }));
        Assert.Throws<InvalidOperationException>(() => ConfigGenerator.EffectiveAmdnrSettings(quality, new Dictionary<string, string> { ["NotManaged.Key"] = "1" }));
    }

    [Fact]
    public void ResolutionCalculator_MatchesMeasured1080pValues()
    {
        Assert.Equal((1280, 720), R(1920, 1080, UpscaleMode.Quality));
        Assert.Equal((1114, 626), R(1920, 1080, UpscaleMode.Balanced));
        Assert.Equal((960, 540), R(1920, 1080, UpscaleMode.Performance));
        Assert.Equal((640, 360), R(1920, 1080, UpscaleMode.UltraPerformance));
        Assert.Equal((1594, 896), R(1920, 1080, UpscaleMode.UltraQuality));
        Assert.Equal((1920, 1080), R(1920, 1080, UpscaleMode.DLAA));
        Assert.Equal((1920, 1080), R(1920, 1080, UpscaleMode.Native));
        Assert.True(ResolutionCalculator.IsMeasured(1920, 1080, UpscaleMode.Quality));
        Assert.False(ResolutionCalculator.IsMeasured(3840, 2160, UpscaleMode.Quality));
        // Generic factor fallback for other resolutions (estimated, even rounding)
        var est = ResolutionCalculator.Calculate(3840, 2160, UpscaleMode.Quality);
        Assert.Equal((2560, 1440), (est.RenderWidth, est.RenderHeight));
        Assert.Equal((1920, 1080), (ResolutionCalculator.Calculate(3840, 2160, UpscaleMode.Performance).RenderWidth, ResolutionCalculator.Calculate(3840, 2160, UpscaleMode.Performance).RenderHeight));
        Assert.Equal((3187, 1793), (ResolutionCalculator.Calculate(3840, 2160, UpscaleMode.UltraQuality).RenderWidth, ResolutionCalculator.Calculate(3840, 2160, UpscaleMode.UltraQuality).RenderHeight));
        static (int, int) R(int w, int h, UpscaleMode m)
        {
            var r = ResolutionCalculator.Calculate(w, h, m);
            return (r.RenderWidth, r.RenderHeight);
        }
    }

    [Fact]
    public void Hashing_DetectsTamperingAndValidatesFormat()
    {
        var dir = Path.Combine(Path.GetTempPath(), "kcdne-hash-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
        try
        {
            var file = Path.Combine(dir, "a.bin");
            File.WriteAllText(file, "hello world");
            Assert.Equal("b94d27b9934d3e08a52e52d7da7dabfac484efe37a5380ee9088f7ace2efcde9", Hashing.Sha256Hex(file));
            Assert.True(Hashing.IsValidSha256(Hashing.Sha256Hex(file)));
            Assert.False(Hashing.IsValidSha256("abc"));
            Assert.False(Hashing.IsValidSha256(new string('z', 64)));
            Assert.True(Hashing.FixedTimeEqualsHex("B94D27B9934D3E08A52E52D7DA7DABFAC484EFE37A5380EE9088F7ACE2EFCDE9", Hashing.Sha256Hex(file)));
        }
        finally { Directory.Delete(dir, true); }
    }

    [Theory]
    [InlineData("../evil.txt", false)]
    [InlineData("a/../../evil.txt", false)]
    [InlineData("/etc/passwd", false)]
    [InlineData("C:\\Windows\\evil.dll", false)]
    [InlineData("\\\\server\\share\\x.dll", false)]
    [InlineData("ok/path/file.dll", true)]
    [InlineData("dir\\sub\\file.txt", true)]
    public void PathSafety_NormalizesOrRejectsArchiveEntries(string entry, bool expected)
    {
        var result = Core.Security.PathSafety.NormalizeArchiveEntry(entry);
        Assert.Equal(expected, result is not null);
    }

    [Fact]
    public void PathSafety_CombineUnderRoot_PreventsEscape()
    {
        var root = Path.Combine(Path.GetTempPath(), "kcdne-root");
        Assert.Throws<InvalidOperationException>(() => PathSafety.CombineUnderRoot(root, "..\\outside.txt"));
        var ok = PathSafety.CombineUnderRoot(root, "sub\\file.txt");
        Assert.StartsWith(Path.GetFullPath(root), ok);
    }
}
