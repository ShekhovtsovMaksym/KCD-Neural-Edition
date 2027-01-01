using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using KcdNeuralEdition.Core.Models;
using Microsoft.Win32;

namespace KcdNeuralEdition.Infrastructure.Platform;

/// <summary>Enumerates physical GPUs through DXGI 1.1 (vendor/device IDs, dedicated VRAM, LUID, D3D12 feature levels).</summary>
public sealed partial class DxgiGpuDetector
{
    private static readonly Guid IidIDxgiFactory1 = new("770aae78-f26f-4dba-a829-253c83d1b387");
    private static readonly Guid IidID3D12Device = new("189819f1-1db6-4b57-be54-1821339b85f7");
    private const int DxgiAdapterFlagSoftware = 2;
    private const int D3D_FEATURE_LEVEL_12_1 = 0xc100;
    private const int D3D_FEATURE_LEVEL_12_0 = 0xc000;
    private const int D3D_FEATURE_LEVEL_11_1 = 0xb100;
    private const int D3D_FEATURE_LEVEL_11_0 = 0xb000;

    [DllImport("dxgi.dll", ExactSpelling = true)]
    private static extern int CreateDXGIFactory1(ref Guid riid, out IntPtr factory);

    [DllImport("d3d12.dll", ExactSpelling = true)]
    private static extern int D3D12CreateDevice(IntPtr adapter, int minimumFeatureLevel, ref Guid riid, IntPtr device);

    [StructLayout(LayoutKind.Sequential)]
    private struct Luid
    {
        public uint LowPart;
        public int HighPart;
    }

    [StructLayout(LayoutKind.Sequential)]
    private unsafe struct DxgiAdapterDesc1
    {
        public fixed char Description[128];
        public uint VendorId;
        public uint DeviceId;
        public uint SubSysId;
        public uint Revision;
        public nuint DedicatedVideoMemory;
        public nuint DedicatedSystemMemory;
        public nuint SharedSystemMemory;
        public Luid AdapterLuid;
        public uint Flags;
    }

    public unsafe IReadOnlyList<GpuInfo> Enumerate()
    {
        var result = new List<GpuInfo>();
        var iid = IidIDxgiFactory1;
        var hr = CreateDXGIFactory1(ref iid, out var factory);
        if (hr != 0 || factory == IntPtr.Zero)
        {
            return result;
        }
        try
        {
            var vtbl = *(IntPtr**)factory;
            var enumAdapters1 = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)vtbl[12];
            var release = (delegate* unmanaged[Stdcall]<IntPtr, uint>)vtbl[2];

            for (uint index = 0; index < 32; index++)
            {
                IntPtr adapter;
                var ehr = enumAdapters1(factory, index, &adapter);
                if (ehr != 0 || adapter == IntPtr.Zero)
                {
                    break;
                }
                try
                {
                    var avtbl = *(IntPtr**)adapter;
                    var getDesc1 = (delegate* unmanaged[Stdcall]<IntPtr, DxgiAdapterDesc1*, int>)avtbl[10];
                    var enumOutputs = (delegate* unmanaged[Stdcall]<IntPtr, uint, IntPtr*, int>)avtbl[7];
                    var adapterRelease = (delegate* unmanaged[Stdcall]<IntPtr, uint>)avtbl[2];

                    DxgiAdapterDesc1 desc;
                    if (getDesc1(adapter, &desc) != 0)
                    {
                        continue;
                    }

                    var name = new string(desc.Description).TrimEnd('\0');
                    var isSoftware = (desc.Flags & DxgiAdapterFlagSoftware) != 0 || desc.VendorId == 0x1414;
                    var luid = ((long)desc.AdapterLuid.HighPart << 32) | desc.AdapterLuid.LowPart;

                    // Count attached displays (DXGI_ERROR_NOT_FOUND = 0x887A0002 when none).
                    var displays = 0;
                    for (uint o = 0; o < 8; o++)
                    {
                        IntPtr output;
                        var ohr = enumOutputs(adapter, o, &output);
                        if (ohr != 0 || output == IntPtr.Zero)
                        {
                            break;
                        }
                        var ovtbl = *(IntPtr**)output;
                        ((delegate* unmanaged[Stdcall]<IntPtr, uint>)ovtbl[2])(output);
                        displays++;
                    }

                    var dedicated = (long)desc.DedicatedVideoMemory;
                    var vendor = desc.VendorId;
                    var integrated = !isSoftware && (vendor == 0x8086 ||
                                                     (vendor == 0x1002 && dedicated < 1024L * 1024 * 1024 && Regex.IsMatch(name, @"Radeon\(TM\) Graphics|Radeon Vega|Vega \d+|Radeon Graphics", RegexOptions.IgnoreCase)));

                    var (driverRaw, architecture) = QueryDriverInfo(desc.VendorId, desc.DeviceId);
                    var featureLevels = isSoftware ? new List<string>() : QueryFeatureLevels(adapter);
                    var vendorName = GpuInfo.MapVendor(desc.VendorId);

                    result.Add(new GpuInfo
                    {
                        AdapterIndex = (int)index,
                        Name = name,
                        VendorId = desc.VendorId,
                        DeviceId = desc.DeviceId,
                        DedicatedVideoMemoryBytes = dedicated,
                        SharedSystemMemoryBytes = (long)desc.SharedSystemMemory,
                        IsSoftware = isSoftware,
                        IsIntegrated = integrated,
                        DriverVersion = driverRaw,
                        DriverVersionFriendly = FriendlyDriverVersion(vendorName, driverRaw),
                        FeatureLevels = featureLevels,
                        Architecture = architecture,
                        AdapterLuid = luid,
                        DisplayCount = displays,
                    });
                    _ = adapterRelease;
                }
                finally
                {
                    release(adapter);
                }
            }
        }
        finally
        {
            var fvtbl = *(IntPtr**)factory;
            ((delegate* unmanaged[Stdcall]<IntPtr, uint>)fvtbl[2])(factory);
        }
        return result;
    }

    private static unsafe List<string> QueryFeatureLevels(IntPtr adapter)
    {
        var levels = new List<string>();
        var candidates = new (int Level, string Name)[]
        {
            (D3D_FEATURE_LEVEL_12_1, "12_1"),
            (D3D_FEATURE_LEVEL_12_0, "12_0"),
            (D3D_FEATURE_LEVEL_11_1, "11_1"),
            (D3D_FEATURE_LEVEL_11_0, "11_0"),
        };
        try
        {
            var iid = IidID3D12Device;
            foreach (var (level, name) in candidates)
            {
                // Passing a NULL device pointer asks D3D12 whether the adapter can create a device at this level.
                var hr = D3D12CreateDevice(adapter, level, ref iid, IntPtr.Zero);
                if (hr >= 0)
                {
                    levels.Add(name);
                }
            }
        }
        catch
        {
            // d3d12.dll missing: no feature levels reported.
        }
        return levels;
    }

    public static GpuInfo? SelectDefault(IReadOnlyList<GpuInfo> gpus, string? preferredLuid)
    {
        if (gpus.Count == 0)
        {
            return null;
        }
        if (!string.IsNullOrWhiteSpace(preferredLuid) && long.TryParse(preferredLuid, out var luid))
        {
            var match = gpus.FirstOrDefault(g => g.AdapterLuid == luid && !g.IsSoftware);
            if (match is not null)
            {
                return match;
            }
        }
        var hardware = gpus.Where(g => !g.IsSoftware).ToList();
        if (hardware.Count == 0)
        {
            return gpus[0];
        }
        if (hardware.Count == 1)
        {
            return hardware[0];
        }
        // Prefer discrete adapter with most dedicated VRAM; tie-break by NVIDIA/AMD vendor preference.
        return hardware
            .OrderByDescending(g => g.IsIntegrated ? 0 : 1)
            .ThenByDescending(g => g.DedicatedVideoMemoryBytes)
            .ThenBy(g => g.AdapterIndex)
            .First();
    }

    private static (string? Raw, string? Architecture) QueryDriverInfo(uint vendorId, uint deviceId)
    {
        try
        {
            using var baseKey = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (baseKey is null)
            {
                return (null, null);
            }
            var needle = $"ven_{vendorId:x4}&dev_{deviceId:x4}";
            foreach (var subName in baseKey.GetSubKeyNames())
            {
                if (!subName.All(char.IsDigit))
                {
                    continue;
                }
                using var sub = baseKey.OpenSubKey(subName);
                if (sub is null)
                {
                    continue;
                }
                var matching = sub.GetValue("MatchingDeviceId") as string ?? string.Empty;
                if (!matching.Contains(needle, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                var driver = sub.GetValue("DriverVersion") as string;
                return (driver, null);
            }
        }
        catch
        {
            // Registry access failure is non-fatal.
        }
        return (null, null);
    }

    /// <summary>Converts Windows NVIDIA driver version (e.g. 32.0.16.2147) into the marketing version (621.47).</summary>
    public static string? FriendlyDriverVersion(GpuVendor vendor, string? raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
        {
            return null;
        }
        if (vendor == GpuVendor.Nvidia)
        {
            var parts = raw.Split('.');
            if (parts.Length == 4 && int.TryParse(parts[2], out var third) && int.TryParse(parts[3], out var fourth))
            {
                var digits = (third * 10000 + fourth).ToString();
                if (digits.Length >= 5)
                {
                    var last5 = digits[^5..];
                    return $"{last5[..3]}.{last5[3..]}";
                }
            }
        }
        return raw;
    }
}

public static partial class SystemInfoProvider
{
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplaySettingsW(string? deviceName, int modeNum, ref DevMode devMode);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern bool EnumDisplayDevicesW(string? deviceName, uint devNum, ref DisplayDevice deviceData, uint flags);

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DevMode
    {
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
        public short dmSpecVersion;
        public short dmDriverVersion;
        public short dmSize;
        public short dmDriverExtra;
        public int dmFields;
        public int dmPositionX;
        public int dmPositionY;
        public int dmDisplayOrientation;
        public int dmDisplayFixedOutput;
        public short dmColor;
        public short dmDuplex;
        public short dmYResolution;
        public short dmTTOption;
        public short dmCollate;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
        public short dmLogPixels;
        public int dmBitsPerPel;
        public int dmPelsWidth;
        public int dmPelsHeight;
        public int dmDisplayFlags;
        public int dmDisplayFrequency;
        public int dmICMMethod;
        public int dmICMIntent;
        public int dmMediaType;
        public int dmDitherType;
        public int dmReserved1;
        public int dmReserved2;
        public int dmPanningWidth;
        public int dmPanningHeight;
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int cb;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
        public int StateFlags;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
    }

    public static DisplayInfo DetectPrimaryDisplay()
    {
        var dm = new DevMode { dmSize = (short)Marshal.SizeOf<DevMode>() };
        var width = 0;
        var height = 0;
        var refresh = 0;
        var name = "\\\\.\\DISPLAY1";
        if (EnumDisplaySettingsW(null, -1 /* ENUM_CURRENT_SETTINGS */, ref dm))
        {
            width = dm.dmPelsWidth;
            height = dm.dmPelsHeight;
            refresh = dm.dmDisplayFrequency;
            if (!string.IsNullOrWhiteSpace(dm.dmDeviceName))
            {
                name = dm.dmDeviceName;
            }
        }
        string? friendly = null;
        try
        {
            var dd = new DisplayDevice { cb = Marshal.SizeOf<DisplayDevice>() };
            if (EnumDisplayDevicesW(null, 0, ref dd, 0))
            {
                friendly = dd.DeviceString;
            }
        }
        catch
        {
            // optional
        }
        return new DisplayInfo { DeviceName = name, FriendlyName = friendly, Width = width, Height = height, RefreshRate = refresh, IsPrimary = true };
    }

    public static HardwareSnapshot Detect(string? preferredAdapterLuid, string? gpuOverrideName = null)
    {
        IReadOnlyList<GpuInfo> gpus;
        var source = "DXGI 1.1";
        if (!string.IsNullOrWhiteSpace(gpuOverrideName))
        {
            // Test hook (KCDNE_GPU_OVERRIDE): explicit override that replaces DXGI enumeration entirely.
            gpus = ParseGpuOverrides(gpuOverrideName);
            source = "override";
        }
        else
        {
            try
            {
                gpus = new DxgiGpuDetector().Enumerate();
            }
            catch
            {
                gpus = [];
            }
        }
        var selected = DxgiGpuDetector.SelectDefault(gpus, preferredAdapterLuid);
        var display = DetectPrimaryDisplay();
        var os = Environment.OSVersion;
        return new HardwareSnapshot
        {
            Gpus = gpus,
            SelectedGpu = selected,
            Displays = display.Width > 0 ? [display] : [],
            OsVersion = os.VersionString,
            OsBuild = os.Version.Build.ToString(),
            CpuName = GetCpuName(),
            CpuLogicalCores = Environment.ProcessorCount,
            TotalPhysicalMemoryBytes = GetTotalMemoryBytes(),
            DetectionSource = source,
        };
    }

    /// <summary>Override format for tests: "nvidia:0x2488:RTX 3070:8192;intel:0x46d2:Iris Xe:0".</summary>
    public static IReadOnlyList<GpuInfo> ParseGpuOverrides(string value)
    {
        var list = new List<GpuInfo>();
        var idx = 0;
        foreach (var part in value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var f = part.Split(':');
            if (f.Length < 4)
            {
                continue;
            }
            var vendor = f[0].ToLowerInvariant() switch { "nvidia" => 0x10DEu, "amd" => 0x1002u, "intel" => 0x8086u, _ => 0u };
            _ = uint.TryParse(f[1].Replace("0x", string.Empty, StringComparison.OrdinalIgnoreCase), System.Globalization.NumberStyles.HexNumber, null, out var deviceId);
            long.TryParse(f[3], out var vramMb);
            list.Add(new GpuInfo
            {
                AdapterIndex = idx++,
                Name = f[2].Trim(),
                VendorId = vendor,
                DeviceId = deviceId,
                DedicatedVideoMemoryBytes = vramMb * 1024 * 1024,
                IsSoftware = vendor == 0,
                AdapterLuid = idx,
                DisplayCount = 1,
            });
        }
        return list;
    }

    private static string GetCpuName()
    {
        try
        {
            using var key = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0");
            return (key?.GetValue("ProcessorNameString") as string)?.Trim() ?? string.Empty;
        }
        catch
        {
            return string.Empty;
        }
    }

    [DllImport("kernel32.dll", ExactSpelling = true)]
    private static extern bool GetPhysicallyInstalledSystemMemory(out long totalMemoryInKilobytes);

    private static long GetTotalMemoryBytes()
    {
        try
        {
            if (GetPhysicallyInstalledSystemMemory(out var kb))
            {
                return kb * 1024;
            }
        }
        catch
        {
            // ignore
        }
        return 0;
    }
}
