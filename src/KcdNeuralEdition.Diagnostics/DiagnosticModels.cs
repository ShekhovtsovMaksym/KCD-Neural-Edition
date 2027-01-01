using KcdNeuralEdition.Core.Models;

namespace KcdNeuralEdition.Diagnostics;

public sealed class KcddlssLogAnalysis
{
    public bool LogPresent { get; set; }
    public string? PluginVersion { get; set; }
    public string? NgxProviderPath { get; set; }
    public bool NgxProviderFromIni { get; set; }
    public bool NgxFromDriver { get; set; }
    public string? NgxInitResult { get; set; }
    public bool NgxExportsOk { get; set; }
    public string? AdapterName { get; set; }
    public string? AdapterVendorId { get; set; }
    public string? AdapterDeviceId { get; set; }
    public int? AdapterVramMb { get; set; }
    public string? ConfiguredMode { get; set; }
    public int ConfiguredPresetIndex { get; set; } = -1;
    public string? AppliedMode { get; set; }
    public int? NativeWidth { get; set; }
    public int? NativeHeight { get; set; }
    public int? RenderWidth { get; set; }
    public int? RenderHeight { get; set; }
    public int? OutputWidth { get; set; }
    public int? OutputHeight { get; set; }
    public string? FeatureMode { get; set; }
    public string? FeatureFlags { get; set; }
    public string? FeatureResult { get; set; }
    public bool FeatureCreated { get; set; }
    public string? RenderPresetKind { get; set; }
    public string? RenderPresetLetter { get; set; }
    public int? FramesUpscaled { get; set; }
    public int? Errors { get; set; }
    public bool FirstFrameCopied { get; set; }
    public bool MotionBlurAfterUpscaler { get; set; }
    public bool MenuPatched { get; set; }
    public bool FrameGenerationActivitySeen { get; set; }
    public bool FallbackDetected { get; set; }
    public List<string> FallbackReasons { get; set; } = [];
    public List<string> ErrorLines { get; set; } = [];
    public List<string> KeyLines { get; set; } = [];

    // Derived
    public bool IsAmdProvider => NgxProviderFromIni && (NgxProviderPath?.Contains("OptiScaler", StringComparison.OrdinalIgnoreCase) ?? false);
    public bool IsAmdnrProvider => NgxProviderFromIni && (NgxProviderPath?.Contains(@"AMDNR\OptiScaler.dll", StringComparison.OrdinalIgnoreCase) ?? false);
    public bool IsNvidiaDriverNgx => NgxFromDriver && !NgxProviderFromIni && (NgxInitResult == "0x1");
    public bool HasAnyError => ErrorLines.Count > 0;
}

public sealed class AmdnrLogAnalysis
{
    public bool AnyLogPresent { get; set; }
    public bool OptiScalerLogPresent { get; set; }
    public string? OptiScalerVersion { get; set; }
    public string? FsrVersion { get; set; }
    public bool FsrLoadedFromAmdnrFolder { get; set; }
    public bool FsrLoadedFromLegacyFolder { get; set; }
    public string? NrBackend { get; set; }
    public string? PipelineRuntime { get; set; }
    public string? PipelinePlacement { get; set; }
    public string? PipelineInput { get; set; }
    public string? PipelineOutput { get; set; }
    public string? PipelineFg { get; set; }
    public bool PipelineFoveated { get; set; }
    public bool MochiRuntimeLoaded { get; set; }
    public string? MochiRuntimeVersion { get; set; }
    public bool DirectD3D12Aco { get; set; }
    public string? DirectD3D12Resolution { get; set; }
    public string? MochiModel { get; set; }
    public string? MochiNetworkSize { get; set; }
    public double? MochiGpuMsAvg { get; set; }
    public int? MochiTimingFirstFrame { get; set; }
    public int? MochiTimingLastFrame { get; set; }
    public string? NrFirstOutput { get; set; }
    public string? DiagLine { get; set; }
    public bool CrashLogPresent { get; set; }
    public List<string> ErrorLines { get; set; } = [];
    public List<string> KeyLines { get; set; } = [];
}

public sealed class RunAnalysis
{
    public RunState State { get; set; } = RunState.NotTested;
    public VerificationStatus Verification { get; set; } = VerificationStatus.NotTested;
    public string Summary { get; set; } = string.Empty;
    public string? ExpectedProfileKey { get; set; }
    public string? DetectedProfileKey { get; set; }
    public string? ActiveBackend { get; set; }
    public bool ExpectedBackendConfirmed { get; set; }
    public bool UpscalerInitialized { get; set; }
    public bool UpscalingActive { get; set; }
    public bool NeuralRenderingActive { get; set; }
    public bool FrameGenerationActive { get; set; }
    public bool FallbackDetected { get; set; }
    public List<string> FallbackReasons { get; set; } = [];
    public List<string> CriteriaMet { get; set; } = [];
    public List<string> CriteriaFailed { get; set; } = [];
    public List<string> Notes { get; set; } = [];
    public double? NeuralGpuTimeMs { get; set; }
    public bool StaleLogDetected { get; set; }
    public DateTimeOffset? LogLastWriteUtc { get; set; }
    public DateTimeOffset? InstallUpdatedUtc { get; set; }
    public KcddlssLogAnalysis? Kcddlss { get; set; }
    public AmdnrLogAnalysis? Amdnr { get; set; }
}

public sealed class DiagnosticCheck
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public bool Passed { get; init; }
    public string Detail { get; init; } = string.Empty;
    public bool IsWarning { get; init; }
}

public sealed class DiagnosticReport
{
    public DateTimeOffset GeneratedUtc { get; init; } = DateTimeOffset.UtcNow;
    public string AppVersion { get; init; } = string.Empty;
    public string? ProfileKey { get; init; }
    public string? Backend { get; init; }
    public List<DiagnosticCheck> Checks { get; init; } = [];
    public RunAnalysis Run { get; init; } = new();
    public List<string> LogFilesPresent { get; init; } = [];
}
