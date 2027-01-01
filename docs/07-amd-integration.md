# 07. AMD Backend Integration

Backend id: `amd`. Status: **HARDWARE VERIFIED** on Radeon RX 9070 with this installer (owner hardware test of alpha.3,
2027-01-01; detailed logs pending archive) and **SOFTWARE TESTED** with real official archives and AMD GPU override.
The original modification and neural rendering were also hardware-verified earlier in a separate private reference
integration (main menu only). Other Radeon models remain experimental.

## Components deployed by the AMD backend

| Component | Files placed in `Bin\Win64` | Source |
|---|---|---|
| `kcddlss-amd` 2.0.5 | `KCDDLSS.asi`, `version.dll` (Ultimate ASI Loader 10.0.2), `Ultimate-ASI-Loader-LICENSE.txt` | `KCDDLSS-2.0.5-OptiScaler.7z` → `KCDDLSS-OptiScaler/install/` |
| `amdnr-main` 0.3.5.8.32 | full `AMDNR\` tree (406 entries): `OptiScaler.dll`, `OptiScaler.ini`, `OptiScaler\` FFX/XeSS/D3D12 libraries, `FSR4Fast\`, `dlssnr-amd\aco|shaders`, `Licenses\`, docs | `AMDNR-v0.3.5.8.32.zip` |
| `amdnr-mochi` 0.1.1 | overlay into `AMDNR\` (2986 entries): `MochizukiNrRuntime.dll`, `model-tools\dlssnr_extract_model.exe`, ACO/shaders | `AMDNR-Mochi-0.1.1-component.zip` |
| `mochi-model-weights` (user-provided) | `AMDNR\dlssnr-amd\CC_SILVER_AARDWOLD.bin`, `CC_SILVER_AARDWOLD_OPTIMIZED.bin`, `CC_SILVER_AARDWOLD_OPTIMIZED_INT4.bin`, `CC_SMALL_FP8.bin` | user's own files |
| generated configuration | `KCDDLSS.ini`, `AMDNR\OptiScaler.ini` | `ConfigGenerator` |

Not installed by this backend: the OptiScaler 0.9.5 folder bundled in the KCDDLSS OptiScaler archive, `FrameGeneration\`,
launchers, the AMDNR zip itself, any NVIDIA DLL. `OptiScaler.ini` inside `AMDNR\` is the actual configuration read by
AMDNR; the copy inside the archive is patched in staging, never at runtime.

## Runtime chain

```text
KingdomCome.exe → version.dll (Ultimate ASI Loader) → KCDDLSS.asi
KCDDLSS.ini: NgxDll = AMDNR\OptiScaler.dll, Mode = Performance, FrameGeneration = 0, Sharpness = 0
KCDDLSS → LoadLibraryW(Bin\Win64\AMDNR\OptiScaler.dll) as NGX provider  (single OptiScaler instance, no proxy DLL)
AMDNR\OptiScaler.ini:
  [Upscalers] Dx11Upscaler = ffx_12             → FSR 4.1.2 via DX11→DX12 bridge
  [Libraries] OptiDllPath  = AMDNR\OptiScaler   → FFX/XeSS libraries loaded from AMDNR's own folder
  [DlssNr]    Enabled = true, NrBackend = mochizuki, AmdRuntimePath = auto
              AmdPlacement = pre|post, AmdModelScale = 100, Passes = 1
              AmdFoveatedNr = false|true, AmdFinalImage = false, MochiModel = auto
  [FrameGen]  Enabled = false
```

## Profiles

| Key | Code | Configuration | Neural model | Verification |
|---|---|---|---|---|
| `amd-fsr-only` | AMD-01 | AMDNR + FSR 4.1.2, NR OFF | not required | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED |
| `amd-quality` | AMD-02 | Mochi 0.1.1 Model A Full, Before Upscaling, NR 100%, 1 pass, Foveated OFF | required | HARDWARE VERIFIED in earlier reference integration (main menu) — recommended for RX 9070 at 4K; SOFTWARE TESTED |
| `amd-foveated` | AMD-03 | Before Upscaling, NR 100%, Foveated ON (work 1536×832 at 1080p render size, −38.4% pixels) | required | HARDWARE VERIFIED in earlier reference integration (main menu) — recommended for other AMD models/displays; SOFTWARE TESTED |
| `amd-after-upscaling` | AMD-04 | After Upscaling, NR 100% (network at output size, ~29.8 ms at 4K in the earlier reference measurement) | required | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED |
| `amd-custom` | AMD-05 | user-editable overrides of the 50 managed AMDNR/KCDDLSS keys | required | EXPERIMENTAL |

All AMD profiles: `FrameGeneration = 0`, `FrameGen.Enabled = false`, `DlssNr.AmdFinalImage = false`. The earlier
reference profiles 04 (AmdModelScale 85) and 05 (70) are intentionally **not** offered: Mochi 0.1.1 does not reduce its
network size and they showed no gain. They remain reachable through `amd-custom --set DlssNr.AmdModelScale=85` with the
limitation documented.

The full managed key set (50 keys per profile) is defined in `profiles/catalog.json` in this repository.
`ConfigGenerator.CompareAmdnrSettings` is used by `--verify` and tests to prove the generated file matches the profile.

## Neural model weights import

Required only for profiles where `requiresNeuralModel = true`. The GUI wizard step "Neural Model Import" and
Components → Import accept a folder; `--user-weights <folder>` is the CLI equivalent; `--import-weights <folder>`
validates only. Every one of the four files must match its SHA-256 and size (table in
[04-component-management.md](04-component-management.md)); partial or wrong files are rejected with a message naming
each file and the game directory is left as it was. If the files already exist in the game folder with matching hashes
they are adopted as existing files (backed up, managed, removed on uninstall). Without weights, use `amd-fsr-only` or
click "Skip and use FSR Only" in the wizard.

The weights are **not supplied** by this project. If you already have the four files from your own copy, import them
via the wizard or `--import-weights`; the app never downloads `nvngx_dlssnr.dll`, never extracts weights itself, never
uploads them and excludes them from diagnostic archives. The `model-tools\dlssnr_extract_model.exe` file included in the
official AMDNR package is never executed by KCD Neural Edition.

## Hardware compatibility

| GPU | Compatibility | Reason |
|---|---|---|
| Radeon RX 9070 (device `0x7550`) | Supported | Earlier private reference integration on RX 9070 (main menu only); installer backend awaiting physical re-test |
| Other Radeon RX 9000 (RDNA 4) | Experimental | AMDNR/FSR 4 designed for RDNA 4; not individually tested |
| Radeon RX 7000 / RX 6000 | Experimental | AMDNR supports RDNA 2/3 per upstream; not hardware-tested by this project |
| Older Radeon / integrated | Unsupported | Outside RDNA 2+ target |
| NVIDIA / Intel | Unsupported | Backend isolation |

AMDNR 0.3.5.8.x has no published source code (upstream promises it for v0.3.6); see [LICENSE-AUDIT.md](LICENSE-AUDIT.md)
for the licensing status and open questions.

## Verification expectations (logs)

`KcdNeuralEdition.exe --diagnose` for an AMD NR profile checks:

- `NGX provider from KCDDLSS.ini NgxDll: …\AMDNR\OptiScaler.dll`; no `NgxFromDriver`;
- `OptiScaler.log`: `FSR upscaler in use: '4.1.2'`, `amd_fidelityfx_upscaler_dx12.dll loaded from Opti dll path:
  …\AMDNR\OptiScaler\…` (not the legacy `Bin\Win64\OptiScaler`), `[AMDNR-PIPELINE-SNAP] rt=mochi009 … place=before
  … fg=none … fov=off`;
- `lmxxf_backend.log`: `[MOCHI009-CABI] loaded version=0.1.1`, `native Direct D3D12 ACO passthrough active at 1920x1080`;
- `dlssnr_mochi010.log`: `network CC_SILVER_AARDWOLD … for 1920x1088`, `timing: … GPU avg 7.2 ms … 1920x1088`.

`Foveated` additionally expects the `[AMDNR-FOVEATED] active runtime=mochi-d3d12 full=1920x1080 -> work=1536x832`
line / `fov=on`; `After Upscaling` expects `place=post`; `FSR Only` expects no `mochi009` runtime.

## Software / regression coverage

- Unit: analyzer tests with real-format AMDNR log excerpts for quality/foveated/after/fsr-only expectations.
- Integration: full AMD install flow with synthetic component archives (FSR Only → weight requirement error → bad
  weights error → Quality with weights → Foveated switch) verifying the generated `KCDDLSS.ini` / `AMDNR\OptiScaler.ini`
  managed keys, backend isolation and uninstall; NVIDIA→AMD→NVIDIA backend switches.
- Real official archives: software install/verify/uninstall of 3,260 files under an isolated fixture game folder with an
  AMD GPU override (no physical AMD hardware claim).
- CLI mock: `KCDNE_GPU_OVERRIDE="amd:0x7550:AMD Radeon RX 9070:16191"` `--list-profiles` marks the AMD profiles
  Supported/Experimental accordingly and NVIDIA profiles Unsupported.
- Physical RX 9070 regression with this installer: follow [HARDWARE-TESTING.md](HARDWARE-TESTING.md) and
  [AMD-SETUP.md](AMD-SETUP.md).
