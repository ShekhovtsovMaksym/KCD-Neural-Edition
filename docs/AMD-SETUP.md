# AMD Setup (Radeon RDNA 2+)

How to install and verify AMDNR + FSR 4.1.2 and optional Mochi 0.1.1 neural rendering with KCD Neural Edition.

## Requirements

- AMD Radeon RX 6000 / 7000 / 9000 (RDNA 2+). The alpha.3 installer is **HARDWARE VERIFIED** on Radeon RX 9070
  (owner hardware test, 2027-01-01) and in the earlier private reference integration (main menu only); it is also
  software tested with the real official archives. RX 6000/7000 and other models remain experimental.
- Kingdom Come: Deliverance 1.9.8 (Steam supported; GOG/Epic experimental).
- For neural rendering profiles (`amd-quality`, `amd-foveated`, `amd-after-upscaling`): your own Mochi 0.1.1 weights
  (four `.bin` files). For `amd-fsr-only` no weights are needed.
- No .NET runtime installation is needed for the release EXE.

## What gets downloaded and installed

Downloaded from official upstream GitHub releases only after confirmation, verified by size + SHA-256:

| Component | Version | Archive | Notes |
|---|---|---|---|
| KCDDLSS (AMD package) | 2.0.5 | `KCDDLSS-2.0.5-OptiScaler.7z` | Only `KCDDLSS.asi`, `version.dll` and the Ultimate ASI Loader license are extracted. The OptiScaler folder in that archive is **not** installed. |
| AMDNR | 0.3.5.8.32 | `AMDNR-v0.3.5.8.32.zip` | Extracted into `Bin\Win64\AMDNR\` using explicit rules (provider `OptiScaler.dll`, FSR libraries, `Licenses\*`, etc.). |
| AMDNR Mochi component | 0.1.1 | `AMDNR-Mochi-0.1.1-component.zip` | Overlay into `Bin\Win64\AMDNR\` (Mochi runtime, neural shaders, license files). |
| Mochi model weights | 0.1.1 | user-provided | Four `.bin` files, SHA-256 checked, never downloaded or uploaded. |

Resulting architecture: `KCDDLSS.asi` loads `AMDNR\OptiScaler.dll` through `NgxDll`; AMDNR loads FSR libraries from
`AMDNR\OptiScaler` through `[Libraries] OptiDllPath`; `Dx11Upscaler = ffx_12` selects FSR 4.1.2 over the DX11→DX12
bridge. Neural rendering settings include `DlssNr.Enabled = true`, `NrBackend = mochizuki`, `AmdRuntimePath = auto`.
`FrameGen.Enabled` is forced OFF; Frame Generation is never installed. FSR 3 is not offered.

## Profiles

| Profile | Key | Neural Rendering | Requires weights |
|---|---|---|---|
| AMD-01 | `amd-fsr-only` | OFF | No |
| AMD-02 | `amd-quality` | Mochi Before Upscaling, NR 100%, 1 pass, Foveated OFF | Yes |
| AMD-03 | `amd-foveated` | Mochi Before Upscaling, Foveated ON | Yes |
| AMD-04 | `amd-after-upscaling` | Mochi After Upscaling, NR 100% | Yes |
| AMD-05 | `amd-custom` | configurable advanced options | Yes for NR options |

Mochi 0.1.1 does not reduce the network for NR Resolution below 100%, so 85%/70% profiles are not offered.

## Install

1. Import weights if you have them: GUI **Import Neural Model...** or
   `.\KcdNeuralEdition.exe --import-weights "D:\weights"`. All four SHA-256 values are verified.
2. If you do not have weights, use `amd-fsr-only` (or choose **Install FSR Only** in the Quick Install preflight).
3. Install via GUI Quick Install / Installation Wizard or CLI:
   ```powershell
   .\KcdNeuralEdition.exe --detect
   .\KcdNeuralEdition.exe --list-profiles
   .\KcdNeuralEdition.exe --install --profile amd-quality --user-weights "D:\weights" --dry-run
   .\KcdNeuralEdition.exe --install --profile amd-quality --user-weights "D:\weights"
   .\KcdNeuralEdition.exe --verify
   ```
4. The install is transactional; errors/cancel roll back. Pre-existing `KCDDLSS.ini`/`OptiScaler.ini` are backed up and
   patched preserving your own keys/comments; known previous files require adoption (`--adopt-existing` or GUI).

## Verify in the game

1. Launch the game. `Insert` opens the AMDNR overlay; `Home` toggles neural rendering live when enabled.
2. Check that upscaling/FSR 4.1.2 and (for NR profiles) Mochi 0.1.1 are active; the game's log files under the game
   folder/AMDNR log are read by Diagnostics.
3. Run **Diagnostics** or `--diagnose`: only logs written after the current installation count. Expected evidence
   includes the FSR upscaler version 4.1.2, the Mochi C-ABI runtime version 0.1.1, Before/After placement, foveated
   flags and zero frame errors where applicable.

## Troubleshooting

| Symptom | Check |
|---|---|
| "AMD profile asks for weights" | Import four `.bin` files with `--import-weights` / GUI, or use `amd-fsr-only`. |
| Weights rejected | SHA-256 mismatch: files must be the pinned Mochi 0.1.1 weights; the app never accepts unknown files. |
| "Adoption required" | Known KCDDLSS/previous-manager files exist. Confirm adoption in the GUI or `--adopt-existing`; a backup is created first. |
| Diagnostics "Not tested" after install | No fresh game log yet, or the log predates the installation. Run the game once, then re-run Diagnostics. |
| Old manager left files | The app detects unknown files and refuses to overwrite them; restore the old configuration first or use a clean backup. |

## Uninstall / restore

GUI: **Backup & Restore → Restore original game**. CLI: `--uninstall`, or `--restore [--backup-id <id>]`. Only files
added by this app and unchanged are removed; pre-existing configs are restored from verified backups; user-modified
files and unknown files are kept and reported.

## Hardware regression testing

Physical RX 9070 verification of this installer is the top open hardware task. Follow [HARDWARE-TESTING.md](HARDWARE-TESTING.md)
and use the AMD test pack (`artifacts\KCD-Neural-Edition-v<version>-amd-test.zip`, not attached to public Releases).
Record results in [19-amd-hardware-testing.md](19-amd-hardware-testing.md) and `PROJECT_STATE.md`.
