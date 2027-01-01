namespace KcdNeuralEdition.Core.Models;

public enum GpuVendor
{
    Unknown = 0,
    Nvidia = 1,
    Amd = 2,
    Intel = 3,
    Microsoft = 4,
}

public enum GraphicsBackend
{
    None = 0,
    Nvidia = 1,
    Amd = 2,
    Intel = 3,
}

public enum CompatibilityStatus
{
    Unknown = 0,
    Supported = 1,
    Experimental = 2,
    Unsupported = 3,
}

public enum VerificationStatus
{
    NotTested = 0,
    Installed = 1,
    Configured = 2,
    RuntimeVerified = 3,
    PartiallyWorking = 4,
    Failed = 5,
    Unsupported = 6,
    HardwareVerified = 7,
    IntegrationTested = 8,
    Experimental = 9,
    AwaitingHardwareTesting = 10,
}

public enum AcquisitionMethod
{
    OfficialDownload = 0,
    UserProvidedFile = 1,
    LocalImport = 2,
    ExistingInstallation = 3,
    BundledOwnComponent = 4,
    ManualAcquisitionRequired = 5,
}

public enum InstallOperationKind
{
    Add = 0,
    Overwrite = 1,
    Restore = 2,
}

public enum FilePreState
{
    DidNotExist = 0,
    Existed = 1,
    Adopted = 2,
}

public enum ConflictKind
{
    None = 0,
    ExistingKcdNeuralEdition = 1,
    KnownCompatibleComponent = 2,
    UnknownProxyDll = 3,
    UnknownAsiPlugin = 4,
    ThirdPartyGraphicsMod = 5,
    UnknownKcddlssVersion = 6,
    OtherBackendInstalled = 7,
}

public enum ConflictResolution
{
    NotResolved = 0,
    Abort = 1,
    AdoptExisting = 2,
    ReplaceOwned = 3,
}

public enum DetectionPlatform
{
    Unknown = 0,
    Steam = 1,
    Gog = 2,
    Epic = 3,
    Custom = 4,
}

public enum RunState
{
    NotTested = 0,
    Configured = 1,
    RuntimeVerified = 2,
    PartiallyWorking = 3,
    Failed = 4,
}

public enum InstallerLogLevel
{
    Debug = 0,
    Info = 1,
    Warning = 2,
    Error = 3,
}

/// <summary>Process exit codes used by both the GUI-hosted CLI and the standalone CLI.</summary>
public static class ExitCodes
{
    public const int Success = 0;
    public const int GeneralError = 1;
    public const int InvalidArguments = 2;
    public const int GameNotFound = 3;
    public const int Unsupported = 4;
    public const int InstallFailed = 5;
    public const int VerificationFailed = 6;
    public const int Conflict = 7;
    public const int ComponentError = 8;
    public const int Cancelled = 9;
    public const int NotInstalled = 10;
    public const int RestoreFailed = 11;
}
