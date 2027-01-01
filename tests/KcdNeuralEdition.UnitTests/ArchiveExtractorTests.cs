using System.IO.Compression;
using System.Text;
using KcdNeuralEdition.Core.Models;
using KcdNeuralEdition.Infrastructure.Components;
using Xunit;

namespace KcdNeuralEdition.UnitTests;

public class ArchiveExtractorTests
{
    private static string CreateZip(string name, params (string Name, string Content)[] entries)
    {
        var dir = Path.Combine(Path.GetTempPath(), "kcdne-arc-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(dir);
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

    private static ComponentDefinition Component(params ArchiveFileRule[] rules) => new()
    {
        Id = "test",
        Name = "Test component",
        Version = "1.0",
        AcquisitionMethod = AcquisitionMethod.OfficialDownload,
        DownloadUrl = "https://example.invalid/a.zip",
        Sha256 = new string('a', 64),
        ArchiveName = "a.zip",
        SizeBytes = 1,
        Files = [.. rules],
        RequiredFiles = rules.Where(r => r.Destination.Length > 0).Select(r => r.Destination).ToList(),
    };

    [Fact]
    public void ExtractSelected_ExtractsOnlyListedFiles_AndVerifiesHashes()
    {
        var zipPath = CreateZip("pkg.zip",
            ("install/KCDDLSS.asi", "ASI-CONTENT"),
            ("install/version.dll", "LOADER-CONTENT"),
            ("install/FrameGeneration/not-wanted.dll", "SHOULD-NOT-BE-EXTRACTED"),
            ("README.txt", "docs"));
        var staging = Path.Combine(Path.GetTempPath(), "kcdne-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var comp = Component(
                new ArchiveFileRule { ArchivePath = "install/KCDDLSS.asi", Destination = "KCDDLSS.asi", Sha256 = Core.Security.Hashing.Sha256HexOfText("ASI-CONTENT"), SizeBytes = 11 },
                new ArchiveFileRule { ArchivePath = "install/version.dll", Destination = "version.dll" });
            var files = ArchiveExtractor.ExtractSelected(zipPath, comp, staging);
            Assert.Equal(2, files.Count);
            Assert.True(File.Exists(Path.Combine(staging, "KCDDLSS.asi")));
            Assert.True(File.Exists(Path.Combine(staging, "version.dll")));
            Assert.False(File.Exists(Path.Combine(staging, "install", "FrameGeneration", "not-wanted.dll")));
            Assert.False(File.Exists(Path.Combine(staging, "README.txt")));
            Assert.Equal("ASI-CONTENT", File.ReadAllText(Path.Combine(staging, "KCDDLSS.asi")));
            Assert.Equal(Core.Security.Hashing.Sha256HexOfText("ASI-CONTENT"), files.Single(f => f.RelativePath == "KCDDLSS.asi").Sha256);
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    [Fact]
    public void ExtractSelected_PrefixRuleMapsWholeDirectory()
    {
        var zipPath = CreateZip("amd.zip",
            ("OptiScaler.dll", "provider"),
            ("dlssnr-amd/aco/rdna4/kernel.bin", "kernel"),
            ("Licenses/NOTICE.txt", "notice"));
        var staging = Path.Combine(Path.GetTempPath(), "kcdne-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var comp = Component(new ArchiveFileRule { FromPrefix = "*", DestinationPrefix = "AMDNR" });
            var files = ArchiveExtractor.ExtractSelected(zipPath, comp, staging);
            Assert.Equal(3, files.Count);
            Assert.True(File.Exists(Path.Combine(staging, "AMDNR", "OptiScaler.dll")));
            Assert.True(File.Exists(Path.Combine(staging, "AMDNR", "dlssnr-amd", "aco", "rdna4", "kernel.bin")));
            Assert.All(files, f => Assert.StartsWith("AMDNR\\", f.RelativePath));
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    [Fact]
    public void ExtractSelected_WrongHash_ThrowsAndDeletesFile()
    {
        var zipPath = CreateZip("bad.zip", ("install/a.dll", "real content"));
        var staging = Path.Combine(Path.GetTempPath(), "kcdne-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var comp = Component(new ArchiveFileRule { ArchivePath = "install/a.dll", Destination = "a.dll", Sha256 = Core.Security.Hashing.Sha256HexOfText("different") });
            var ex = Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.ExtractSelected(zipPath, comp, staging));
            Assert.Contains("SHA-256 mismatch", ex.Message);
            Assert.False(File.Exists(Path.Combine(staging, "a.dll")));
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    [Fact]
    public void ExtractSelected_MissingEntryOrRequiredFile_Throws()
    {
        var zipPath = CreateZip("miss.zip", ("install/a.dll", "x"));
        var staging = Path.Combine(Path.GetTempPath(), "kcdne-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var comp = Component(new ArchiveFileRule { ArchivePath = "install/not-there.dll", Destination = "not-there.dll" });
            Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.ExtractSelected(zipPath, comp, staging));
            var comp2 = Component(new ArchiveFileRule { ArchivePath = "install/a.dll", Destination = "a.dll" }) with { RequiredFiles = ["required-missing.dll"] };
            Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.ExtractSelected(zipPath, comp2, staging));
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    [Fact]
    public void ExtractSelected_RejectsUnsafeArchiveEntryNames()
    {
        var zipPath = CreateZip("evil.zip", ("../escape.txt", "evil"), ("install/a.dll", "ok"));
        var staging = Path.Combine(Path.GetTempPath(), "kcdne-stage-" + Guid.NewGuid().ToString("N"));
        try
        {
            var comp = Component(new ArchiveFileRule { ArchivePath = "install/a.dll", Destination = "a.dll" });
            Assert.Throws<ArchiveIntegrityException>(() => ArchiveExtractor.ExtractSelected(zipPath, comp, staging));
            Assert.False(File.Exists(Path.Combine(Path.GetDirectoryName(staging)!, "escape.txt")));
        }
        finally
        {
            if (Directory.Exists(staging)) Directory.Delete(staging, true);
            if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true);
        }
    }

    [Fact]
    public void PlanEntries_ListsMatchingFilesWithoutExtracting()
    {
        var zipPath = CreateZip("plan.zip", ("x/a.dll", "1"), ("x/b.txt", "2"), ("y/c.dll", "3"));
        try
        {
            var plan = ArchiveExtractor.PlanEntries(zipPath, [new ArchiveFileRule { ArchivePath = "x/a.dll", Destination = "a.dll" }, new ArchiveFileRule { FromPrefix = "y/", DestinationPrefix = "sub" }]);
            Assert.Equal(2, plan.Count);
            Assert.Contains(plan, p => p.DestinationRelative == "a.dll");
            Assert.Contains(plan, p => p.DestinationRelative == "sub/c.dll");
        }
        finally { if (Directory.Exists(Path.GetDirectoryName(zipPath)!)) Directory.Delete(Path.GetDirectoryName(zipPath)!, true); }
    }
}
