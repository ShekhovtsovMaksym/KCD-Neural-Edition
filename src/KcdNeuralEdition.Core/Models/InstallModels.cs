using System.Text.Json.Serialization;

namespace KcdNeuralEdition.Core.Models;

public sealed record InstallOptions
{
    public required string GameRoot { get; init; }
    public required string ProfileKey { get; init; }
    public GraphicsBackend Backend { get; init; }
    public bool DryRun { get; init; }
    public bool Offline { get; init; }
    public bool AdoptExisting { get; init; }
    public bool SkipDownload { get; init; }
    public string? DownloadsDirectory { get; init; }
    public IReadOnlyDictionary<string, string>? CustomSettings { get; init; }
    public string? SelectedGpuLuid { get; init; }
    /// <summary>Folder containing user-owned model weight files (AMD Neural Rendering profiles).</summary>
    public string? UserWeightsDirectory { get; init; }
    /// <summary>Optional device override used only by automated tests.</summary>
    public HardwareSnapshot? HardwareOverride { get; init; }
}

public sealed record PlannedOperation
{
    public InstallOperationKind Kind { get; init; }
    public required string RelativePath { get; init; }
    public required string ComponentId { get; init; }
    public string? SourcePath { get; init; }
    public string? ExpectedSha256 { get; init; }
    public long SizeBytes { get; init; }
    public FilePreState PreState { get; init; }
    public string? PreSha256 { get; init; }
    public bool RequiresBackup { get; init; }
    public bool IsConfig { get; init; }
    public string? Description { get; init; }
    public string? BackupId { get; init; }
    public string? BackupRelativePath { get; init; }
}

public sealed record InstallPlan
{
    public required string GameRoot { get; init; }
    public required string InstallId { get; init; }
    public GraphicsBackend Backend { get; init; }
    public required string ProfileKey { get; init; }
    public required IReadOnlyList<PlannedOperation> Operations { get; init; }
    public required IReadOnlyList<ComponentPlan> Components { get; init; }
    public required IReadOnlyList<ConflictInfo> Conflicts { get; init; }
    public bool CanProceed { get; init; }
    public bool RequiresAdoption { get; init; }
    public bool IsDryRun { get; init; }
    public IReadOnlyList<string> Warnings { get; init; } = [];
    public IReadOnlyList<string> BlockingReasons { get; init; } = [];
    public long RequiredDiskBytes { get; init; }
    public string Summary { get; init; } = string.Empty;
}

public sealed record ComponentPlan
{
    public required ComponentDefinition Definition { get; init; }
    public AcquisitionMethod Acquisition { get; init; }
    public string? LocalArchivePath { get; init; }
    public bool NeedsDownload { get; init; }
    public bool IsCached { get; init; }
    public string? Status { get; init; }
}

public sealed record ConflictInfo
{
    public ConflictKind Kind { get; init; }
    public required string RelativePath { get; init; }
    public string Description { get; init; } = string.Empty;
    public string? DetectedComponent { get; init; }
    public bool IsBlocking { get; init; }
    public bool CanAdopt { get; init; }
    public IReadOnlyList<string> ResolutionOptions { get; init; } = [];
    public string? CurrentSha256 { get; init; }
}

public sealed record InstalledFileRecord
{
    public required string RelativePath { get; init; }
    public required string ComponentId { get; init; }
    public FilePreState PreState { get; init; }
    public string? PreSha256 { get; init; }
    public string? PostSha256 { get; init; }
    public long SizeBytes { get; init; }
    public bool HasBackup { get; init; }
    public string? BackupId { get; init; }
    public string? BackupRelativePath { get; init; }
    public bool IsConfig { get; init; }
    public DateTimeOffset ModifiedUtc { get; init; }
}

public sealed record BackupManifest
{
    public int Schema { get; init; } = 1;
    public required string BackupId { get; init; }
    public required string InstallId { get; init; }
    public required string GameRoot { get; init; }
    public required string MachineName { get; init; }
    public GpuVendor GpuVendor { get; init; }
    public string GpuName { get; init; } = string.Empty;
    public DateTimeOffset CreatedUtc { get; init; }
    public string Reason { get; init; } = string.Empty;
    public List<BackupFileRecord> Files { get; init; } = [];
}

public sealed record BackupFileRecord
{
    public required string RelativePath { get; init; }
    public required string BackupRelativePath { get; init; }
    public string Sha256 { get; init; } = string.Empty;
    public long SizeBytes { get; init; }
    public bool ExistedBefore { get; init; }
    public bool Restored { get; set; }
}

public sealed record InstallManifest
{
    public int Schema { get; init; } = 1;
    public required string InstallId { get; init; }
    public required string GameRoot { get; init; }
    public string GameFingerprint { get; init; } = string.Empty;
    public string GameVersion { get; init; } = string.Empty;
    public required string MachineName { get; init; }
    public GpuVendor GpuVendor { get; init; }
    public string GpuName { get; init; } = string.Empty;
    public uint GpuDeviceId { get; init; }
    public GraphicsBackend Backend { get; init; }
    public string ActiveProfileKey { get; init; } = string.Empty;
    /// <summary>Validated custom-profile overrides that were applied on top of the profile defaults (for verify/repair/analysis).</summary>
    public Dictionary<string, string> KcddlssOverrides { get; init; } = [];
    public Dictionary<string, string> AmdnrOverrides { get; init; } = [];
    public string AppVersion { get; init; } = string.Empty;
    public DateTimeOffset InstalledUtc { get; init; }
    public DateTimeOffset UpdatedUtc { get; init; }
    public string? BackupId { get; init; }
    public List<InstalledFileRecord> Files { get; init; } = [];
    public List<InstalledComponentRecord> Components { get; init; } = [];
    public List<string> CreatedDirectories { get; init; } = [];
    public List<string> Notes { get; init; } = [];
}

public sealed record InstalledComponentRecord
{
    public required string Id { get; init; }
    public string Version { get; init; } = string.Empty;
    public string ArchiveSha256 { get; init; } = string.Empty;
}

/// <summary>Write-ahead journal used to recover from an interrupted transaction.</summary>
public sealed record InstallJournal
{
    public int Schema { get; init; } = 1;
    public required string InstallId { get; init; }
    public required string GameRoot { get; init; }
    public required string BackupId { get; init; }
    public required string ProfileKey { get; init; }
    public GraphicsBackend Backend { get; init; }
    public DateTimeOffset StartedUtc { get; init; }
    public InstallManifest? PreviousManifest { get; init; }
    public List<JournalEntry> Entries { get; init; } = [];
    public bool Completed { get; set; }
}

public sealed record JournalEntry
{
    public required string RelativePath { get; init; }
    public required string Operation { get; init; }
    public string? StagedPath { get; init; }
    public string? ExpectedSha256 { get; init; }
    public string? PreviousSha256 { get; init; }
    public bool HadPreviousFile { get; init; }
    public bool BackupVerified { get; init; }
    public string? BackupId { get; init; }
    public string? BackupRelativePath { get; init; }
    public bool Applied { get; set; }
    public bool Verified { get; set; }
}

public sealed record InstallResult
{
    public bool Success { get; init; }
    public bool Cancelled { get; init; }
    public bool DryRun { get; init; }
    public int ExitCode { get; init; }
    public string Message { get; init; } = string.Empty;
    public InstallPlan? Plan { get; init; }
    public InstallManifest? Manifest { get; init; }
    public string? BackupId { get; init; }
    public IReadOnlyList<string> AppliedFiles { get; init; } = [];
    public IReadOnlyList<string> Errors { get; init; } = [];
    public bool RolledBack { get; init; }
}

public sealed record VerificationResult
{
    public bool Success => Issues.Count == 0;
    public List<VerificationIssue> Issues { get; init; } = [];
    public List<VerificationIssue> Passed { get; init; } = [];
    public DateTimeOffset CheckedUtc { get; init; } = DateTimeOffset.UtcNow;
}

public sealed record VerificationIssue
{
    public required string Code { get; init; }
    public required string Message { get; init; }
    public string? RelativePath { get; init; }
    public bool IsError { get; init; } = true;
}

/// <summary>Describes a write-ahead journal left behind by an interrupted transaction.</summary>
public sealed record RecoveryInfo
{
    public bool Pending { get; init; }
    public string? ProfileKey { get; init; }
    public GraphicsBackend Backend { get; init; }
    public DateTimeOffset StartedUtc { get; init; }
    public string? GameRoot { get; init; }
    public int EntryCount { get; init; }
    public int AppliedCount { get; init; }
    public string? Error { get; init; }
}

public sealed record CleanupResult
{
    public bool Success { get; init; }
    public string Message { get; init; } = string.Empty;
    public IReadOnlyList<string> RemovedFiles { get; init; } = [];
    public IReadOnlyList<string> RestoredFiles { get; init; } = [];
    public IReadOnlyList<string> SkippedFiles { get; init; } = [];
    public IReadOnlyList<string> Errors { get; init; } = [];
}
