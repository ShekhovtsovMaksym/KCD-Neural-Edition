# 06. GPU Detection

Implementation: `src/KcdNeuralEdition.Infrastructure/Platform/DxgiGpuDetector.cs` and `SystemInfoProvider`.

## DXGI 1.1 (primary source)

`CreateDXGIFactory1` → `IDXGIFactory1::EnumAdapters1` (vtable slot 12) → `IDXGIAdapter1::GetDesc1` (slot 10) gives:

- `Description` (adapter name)
- `VendorId`, `DeviceId` — used for vendor and architecture logic; the name string is never the primary criterion
- `DedicatedVideoMemory`, `SharedSystemMemory`
- `AdapterLuid` (used for manual adapter selection)
- `Flags` (`DXGI_ADAPTER_FLAG_SOFTWARE` → Microsoft Basic Render Driver and similar are excluded from selection)
- attached display count through `IDXGIAdapter::EnumOutputs`

`D3D12CreateDevice(adapter, featureLevel, IID_ID3D12Device, NULL)` probes DirectX 12 feature levels `12_1`, `12_0`,
`11_1`, `11_0` per adapter.

Driver version: registry device class `{4d36e968-e325-11ce-bfc1-08002be10318}` matched by `MatchingDeviceId`
(`ven_10de&dev_2488`…), value `DriverVersion`. For NVIDIA, the Windows version is converted to the marketing version
(`32.0.16.2147` → `621.47`, `31.0.15.3699` → `536.99`; unit tested).

Display: `EnumDisplaySettingsW(ENUM_CURRENT_SETTINGS)` for width/height/refresh rate and `EnumDisplayDevicesW` for the
adapter name. The Windows desktop mode is only read, never changed.

## Other hardware facts

OS version/build (`Environment.OSVersion`), CPU name (registry `ProcessorNameString`), logical cores, physically
installed RAM (`GetPhysicallyInstalledSystemMemory`).

Measured on the development PC (RTX 3070):

```text
Name: NVIDIA GeForce RTX 3070 | vendor 0x10de device 0x2488 | 8017 MB dedicated VRAM
Driver: 32.0.16.2147 (621.47) | Feature levels: 12_1, 12_0, 11_1, 11_0
Display: 1920x1080 @ 60 Hz
```

WMI reported `AdapterRAM = 4293918720` (~4 GB, 32-bit overflow) for the same card — this is why dedicated VRAM comes
from DXGI (`DedicatedVideoMemory`), not WMI.

## Selection

`DxgiGpuDetector.SelectDefault`: explicit `SelectedAdapterLuid` from settings (manual choice in Settings → GPU) → else
hardware (non-software) adapters → prefer non-integrated → highest dedicated VRAM → lowest adapter index. Integrated
graphics are detected (Intel vendor, or AMD with < 1 GB dedicated VRAM and integrated-style names) and shown in the GPU
list, but not selected while a discrete GPU exists. A software adapter is selected only if nothing else exists.

## Vendor and architecture mapping (`HardwareSupport`)

| Vendor (PCI ID) | Detection | Capabilities |
|---|---|---|
| NVIDIA `0x10DE` | name regex `RTX ddxx` → series 20/30/40/50 → Turing/Ampere/Ada/Blackwell; GTX/GT → legacy | RTX 20+: DLSS SR, DLAA, Transformer, CNN; RTX 40+: (frame gen capable, disabled by policy); RTX 50+: NVIDIA DLSS 5 NR candidate |
| AMD `0x1002` | name regex `RX dxxx` → RDNA 4 (9000) / RDNA 3 (7000) / RDNA 2 (6000); device `0x7550` known RX 9070 | RDNA 2+: AMDNR candidate; RX 9070: hardware-verified in the earlier reference integration; other models: Experimental |
| Intel `0x8086` | detected, listed | no backend (unsupported) |
| `0x1414` Microsoft | software adapter | ignored for selection |

Capabilities distinguish **GPU capability** (e.g. RTX 50 has the hardware class for DLSS 5 NR), **SDK/runtime
availability** (NVIDIA runtime is not provided by this project), **KCDDLSS profile capability** (`nvidia-nr-experimental`
is not installable) and **profile compatibility** (`CheckProfileCompatibility`), so the app never implies that a
capable GPU can use a component that is not available.

## Test overrides

For automated tests and the AMD mock regression on a non-AMD machine, `KCDNE_GPU_OVERRIDE` and `KCDNE_DISPLAY_OVERRIDE`
environment variables inject a hardware snapshot, e.g.:

```powershell
$env:KCDNE_GPU_OVERRIDE = "amd:0x7550:AMD Radeon RX 9070:16191"
$env:KCDNE_DISPLAY_OVERRIDE = "3840x2160"
KcdNeuralEdition.exe --list-profiles
```

Overrides are test-only inputs; normal runs always query DXGI. No override is used to claim hardware verification.
