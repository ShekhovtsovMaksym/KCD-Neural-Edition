# NVIDIA Setup (GeForce RTX)

How to install and verify native NVIDIA DLSS Super Resolution / DLAA with KCD Neural Edition.

## Requirements

- NVIDIA GeForce RTX 20-series or newer. Hardware-verified on RTX 3070 only; other RTX models are expected compatible
  but not tested by this project.
- A recent NVIDIA driver that provides the NGX core (`_nvngx.dll`). KCDDLSS 2.0.5 loads the NGX core from the
  installed driver; the DLSS runtime `nvngx_dlss.dll` is downloaded by the user directly from NVIDIA's official
  `NVIDIA/DLSS` GitHub release.
- Kingdom Come: Deliverance 1.9.8 (Steam supported; GOG/Epic experimental).
- No .NET runtime installation is needed for the release EXE.

## What gets downloaded and installed

The app downloads these official archives from their upstream GitHub releases only after you confirm, verifies size and
SHA-256, and extracts only the documented files:

| Component | Version | Archive | Extracted into `Bin\Win64` |
|---|---|---|---|
| KCDDLSS (NVIDIA package) | 2.0.5 | `KCDDLSS-2.0.5.7z` | `KCDDLSS.asi`, `version.dll` (Ultimate ASI Loader 10.0.2), `Ultimate-ASI-Loader-LICENSE.txt`, `NVIDIA-DLSS-LICENSE.txt` (the archive's `nvngx_dlss.dll` is not extracted) |
| NVIDIA DLSS runtime | 310.9.1 | `ngx_dlss_demo_windows.zip` from NVIDIA's official `NVIDIA/DLSS` release | `nvngx_dlss.dll` only |
| Generated | — | — | `KCDDLSS.ini` |

`KCDDLSS.ini` is generated/patched by the app: `Mode`, `Preset` (Transformer/CNN), `Sharpness`,
`FrameGeneration = 0`, `MipBiasOffset = -1.0`, `GIFullRes`, `InventoryFix`, `StableBlur`, `CleanMotionBlur`,
`SmoothRipples`, `ShowInfo`. No `NgxDll` key is ever written for NVIDIA profiles, no OptiScaler or AMDNR is installed,
and the `FrameGeneration` folder from the archive is never extracted.

## Install

GUI:

1. Start `KCD-Neural-Edition.exe` (or use the Dashboard: **Quick Install**).
2. Confirm the detected game, RTX GPU and recommended profile (see README: Recommended Profiles).
3. Confirm the download and click Install. Review conflicts if any; unknown files are never overwritten.
4. Wait for download, verification, backup (if replacing known files) and post-install verification.

CLI:

```powershell
.\KcdNeuralEdition.exe --detect
.\KcdNeuralEdition.exe --install --profile nvidia-quality --dry-run
.\KcdNeuralEdition.exe --install --profile nvidia-quality
.\KcdNeuralEdition.exe --verify
```

Profiles: `nvidia-quality` (NVIDIA-03, recommended at 1080p), `nvidia-dlaa` (NVIDIA-01), `nvidia-ultra-quality`,
`nvidia-balanced`, `nvidia-performance` (recommended at 4K), `nvidia-ultra-performance`, `nvidia-custom` (advanced
options: mode, preset, sharpness). Frame Generation is not available in any profile.

## Verify in the game

1. Launch Kingdom Come: Deliverance.
2. Open **Options → Advanced Graphics**. Set DLSS/Upscaling to the mode of your profile (DLAA or DLSS Quality/Balanced/
   Performance/Ultra Performance), adjust Sharpening and DLSS Model (Transformer/CNN). Changes are written back to
   `KCDDLSS.ini`; select the values you want.
3. Optional console check (console key is left of `1`): `r_DLSSInfo 1` shows mode, render/output resolution, model and FPS.
4. Return to the app and open **Diagnostics** (or run `--diagnose`). The expected log evidence includes
   `NVSDK_NGX_D3D11_Init_ProjectID: result 0x1`, `CreateFeature … result 0x1`, adapter `0x10de:...`, upscaled frames and
   zero errors. Only a log written after the current installation counts; otherwise Diagnostics stays *Not tested*.

## Troubleshooting

| Symptom | Check |
|---|---|
| No RTX detected / unsupported profile | Check `--detect`; vendor `0x10de` with RTX 20+ is required. GTX cards are unsupported. |
| "Conflicting files were found" | Another `version.dll`/`KCDDLSS.asi`/`dxgi.dll` exists. Run `--install --dry-run`; the app never overwrites unknown files. Known KCDDLSS files can be adopted (`--adopt-existing`). |
| Game starts, no upscaling | Ensure a DLSS/DLAA mode is chosen in Options → Advanced Graphics; run `--diagnose`; check `KCDDLSS.log` for `CreateFeature … result 0x1`. |
| Diagnostics "Installed (configured, not runtime-verified)" | Normal before the first game run with this installation. Launch the game, then re-run Diagnostics. |
| SmartScreen warning | Unsigned alpha EXE; verify `SHA256SUMS.txt` before running. |

## Uninstall / restore

GUI: **Backup & Restore → Restore original game** or Dashboard → Uninstall. CLI: `--uninstall` (or `--restore` to
restore a backup). Only files added by this app and unchanged since installation are removed; original game files are
never modified. Keep your own `KCDDLSS.ini` changes: modified files are kept and reported.
