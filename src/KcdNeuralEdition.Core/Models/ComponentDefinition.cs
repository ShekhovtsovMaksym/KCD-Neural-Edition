namespace KcdNeuralEdition.Core.Models;

/// <summary>How one file from an archive maps into the game's Win64 directory.</summary>
public sealed record ArchiveFileRule
{
    /// <summary>Path inside the archive (forward slashes, case-insensitive match). Empty with <see cref="FromPrefix"/> for whole-directory rules.</summary>
    public string ArchivePath { get; init; } = string.Empty;
    /// <summary>Optional archive prefix used to copy all entries below it (e.g. <c>dlssnr-amd/</c>).</summary>
    public string? FromPrefix { get; init; }
    /// <summary>Destination directory relative to Bin\Win64 when <see cref="FromPrefix"/> is set.</summary>
    public string DestinationPrefix { get; init; } = string.Empty;
    /// <summary>Destination file relative to Bin\Win64. For prefix rules this is the base directory.</summary>
    public string Destination { get; init; } = string.Empty;
    /// <summary>Expected SHA-256 of the extracted file, when fixed. Empty for whole-directory rules.</summary>
    public string? Sha256 { get; init; }
    public long? SizeBytes { get; init; }
}

public sealed record ComponentDefinition
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Version { get; init; }
    public string Author { get; init; } = string.Empty;
    public string ProjectUrl { get; init; } = string.Empty;
    public string? DownloadUrl { get; init; }
    public string? ArchiveName { get; init; }
    public long SizeBytes { get; init; }
    public string? Sha256 { get; init; }
    public string License { get; init; } = string.Empty;
    public string? LicenseUrl { get; init; }
    public List<string> Dependencies { get; init; } = [];
    /// <summary>Hardware tags, e.g. <c>nvidia-rtx20plus</c>, <c>amd-rdna2plus</c>, <c>any</c>.</summary>
    public List<string> SupportedHardware { get; init; } = [];
    /// <summary>Deployment roots this component belongs to (e.g. <c>Win64</c>, <c>Win64\AMDNR</c>).</summary>
    public List<string> InstallRoots { get; init; } = [];
    public List<ArchiveFileRule> Files { get; init; } = [];
    /// <summary>Files that must exist (relative to Bin\Win64) after this component is staged.</summary>
    public List<string> RequiredFiles { get; init; } = [];
    public string InstallationRules { get; init; } = string.Empty;
    public string RemovalRules { get; init; } = string.Empty;
    public VerificationStatus VerificationStatus { get; init; }
    public AcquisitionMethod AcquisitionMethod { get; init; }
    /// <summary>Milestone id referenced from the manifest (e.g. <c>NVIDIA-005</c>).</summary>
    public string? VerificationReference { get; init; }
    public string? Notes { get; init; }
    public bool Redistributable { get; init; }
    public int? ExpectedFileCount { get; init; }
    public string? ArchiveRootStrip { get; init; }
}

public sealed record ComponentCatalogFile
{
    public int Schema { get; init; } = 1;
    public string Project { get; init; } = string.Empty;
    public List<ComponentDefinition> Components { get; init; } = [];
}

/// <summary>Optional user-provided artifact with expected hashes (model weights extracted from the user's own DLL).</summary>
public sealed record UserProvidedArtifact
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
   public List<UserProvidedFile> Files { get; init; } = [];
}

public sealed record UserProvidedFile
{
    public required string Destination { get; init; }
    public required string Sha256 { get; init; }
    public long SizeBytes { get; init; }
}

public sealed record ComponentResolution
{
    public required GraphicsBackend Backend { get; init; }
    public required IReadOnlyList<ComponentDefinition> Required { get; init; }
    public required IReadOnlyList<ComponentDefinition> Optional { get; init; }
    public required IReadOnlyList<UserProvidedArtifact> UserProvided { get; init; }
    public bool SupportsProfile { get; init; }
    public string? Reason { get; init; }
}
