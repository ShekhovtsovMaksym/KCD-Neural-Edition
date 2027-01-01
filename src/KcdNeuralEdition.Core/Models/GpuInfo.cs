namespace KcdNeuralEdition.Core.Models;

public sealed record GpuInfo
{
    public int AdapterIndex { get; init; }
    public string Name { get; init; } = string.Empty;
    public uint VendorId { get; init; }
    public uint DeviceId { get; init; }
    public GpuVendor Vendor => MapVendor(VendorId);
    public long DedicatedVideoMemoryBytes { get; init; }
    public long SharedSystemMemoryBytes { get; init; }
    public bool IsSoftware { get; init; }
    public bool IsIntegrated { get; init; }
    public string? DriverVersion { get; init; }
    public string? DriverVersionFriendly { get; init; }
    public IReadOnlyList<string> FeatureLevels { get; init; } = [];
    public string HighestFeatureLevel => FeatureLevels.Count > 0 ? FeatureLevels[0] : "Unknown";
    public string? Architecture { get; init; }
    public long AdapterLuid { get; init; }
    public int DisplayCount { get; init; }

    public double DedicatedVideoMemoryMb => Math.Round(DedicatedVideoMemoryBytes / 1048576.0);
    public string DisplayName => $"{Name} ({DedicatedVideoMemoryMb:0} MB)";

    public static GpuVendor MapVendor(uint vendorId) => vendorId switch
    {
        0x10DE => GpuVendor.Nvidia,
        0x1002 => GpuVendor.Amd,
        0x8086 => GpuVendor.Intel,
        0x1414 => GpuVendor.Microsoft,
        _ => GpuVendor.Unknown,
    };
}

public sealed record DisplayInfo
{
    public string DeviceName { get; init; } = string.Empty;
    public string? FriendlyName { get; init; }
    public int Width { get; init; }
    public int Height { get; init; }
    public int RefreshRate { get; init; }
    public bool IsPrimary { get; init; }
}

public sealed record HardwareSnapshot
{
    public IReadOnlyList<GpuInfo> Gpus { get; init; } = [];
    public GpuInfo? SelectedGpu { get; init; }
    public IReadOnlyList<DisplayInfo> Displays { get; init; } = [];
    public DisplayInfo? PrimaryDisplay => Displays.FirstOrDefault(d => d.IsPrimary) ?? Displays.FirstOrDefault();
    public string OsVersion { get; init; } = string.Empty;
    public string OsBuild { get; init; } = string.Empty;
    public string CpuName { get; init; } = string.Empty;
    public int CpuLogicalCores { get; init; }
    public long TotalPhysicalMemoryBytes { get; init; }
    public DateTimeOffset DetectedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public string DetectionSource { get; init; } = string.Empty;
}
