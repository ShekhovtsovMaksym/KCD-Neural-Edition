# 02. Prior AMD integration baseline — summary

This page records what was reused and what was deliberately changed when the earlier private AMD reference integration
became the AMD backend of KCD Neural Edition. Raw audit material and logs from that private stage are not part of this
repository.

## Working AMD architecture (observed earlier on Radeon RX 9070, main menu)

```text
KingdomCome.exe (CryEngine DX11)
  → version.dll (Ultimate ASI Loader 10.0.2, unchanged)
  → KCDDLSS.asi 2.0.5 (reads KCDDLSS.ini: Mode=Performance, FrameGeneration=0, Sharpness=0, NgxDll=AMDNR\OptiScaler.dll)
  → AMDNR\OptiScaler.dll 0.3.5.8.32 (OptiScaler.dll provider build, SHA-256 09402ef7…057538)
      → MochizukiNrRuntime.dll 0.1.1 C-ABI + dlssnr-amd/ (ACO, shaders, weights CC_SILVER_AARDWOLD.bin etc.)
      → FSR 4.1.2 (amd_fidelityfx_upscaler_dx12.dll 4.1.2.4555) via DX11→DX12 bridge (Dx11Upscaler = ffx_12)
      → [Libraries] OptiDllPath = AMDNR\OptiScaler (mandatory: otherwise FFX loads from the legacy OptiScaler folder)
  → 3840x2160 output, native-resolution HUD/UI
```

Reference configurations and main-menu observations from the earlier integration (all Frame Generation OFF):

| Reference profile | Configuration | Result |
|---|---|---|
| ORIGINAL | original OptiScaler 0.9.5 + FSR 4.1.2, KCDDLSS Mode=Quality 2560×1440→3840×2160 | verified then; not offered by this installer |
| AMDNR FSR ONLY | AMDNR + FSR 4.1.2 1920×1080→3840×2160, NR OFF | verified (main menu) |
| AMDNR QUALITY | Mochi 0.1.1 Model A Full (CC_SILVER_AARDWOLD), Before Upscaling, NR 100%, 1 pass, network 1920×1088 (8-row pad), ~7.2 ms GPU | verified (main menu); basis of `amd-quality` |
| BALANCED 85% / PERFORMANCE 70% | AmdModelScale 85% / 70% | limitation: network stays 1920×1088, ~7.16 ms — no gain; not offered |
| AFTER UPSCALING | Mochi after FSR, network 3840×2160, ~29.8 ms GPU | verified (main menu); basis of `amd-after-upscaling` |
| FOVEATED | Before, NR 100%, Foveated ON: work 1536×832 (−38.4% pixels), ~4.56 ms GPU | verified (main menu); basis of `amd-foveated` |

`Insert` opens the AMDNR overlay, `Home` toggles Neural Rendering live.

## What KCD Neural Edition reuses

- The complete AMDNR/OptiScaler configuration key set for all supported profiles (50 managed keys per profile, now
  stored in `profiles/catalog.json`).
- The `NgxDll = AMDNR\OptiScaler.dll` + `[Libraries] OptiDllPath = AMDNR\OptiScaler` + `Dx11Upscaler = ffx_12`
  architecture without a second OptiScaler instance or proxy DLLs.
- Component versions and checksums: AMDNR 0.3.5.8.32 archive, Mochi 0.1.1 component, KCDDLSS 2.0.5, NVIDIA DLSS 310.9.1,
  Ultimate ASI Loader 10.0.2, and the four user-provided weight files.
- The diagnostic concept: `KCDDLSS.log` + `OptiScaler.log` + `lmxxf_backend.log` + `dlssnr_mochi010.log` +
  `amd_bridge.log` evidence, and the distinction between configured and runtime-verified state.

## What was deliberately not carried over

| Old element | Why not reused | Replacement |
|---|---|---|
| PowerShell 5.1 manager (`KCD-NR-Manager.cmd`, `KcdNr.Common.ps1`, 77 KB) | Hardcoded to AMD only, Russian-only UI, game folder edits without a general transaction engine, PowerShell encoding pitfalls | C# .NET 10 engine + WPF GUI + CLI |
| 7 hardcoded profiles 01–07 | Profile 01 "ORIGINAL" is not a product feature; 04/05 have no real effect | New catalog: NVIDIA-01…08 and AMD-01…05 |
| Editing `KCDDLSS.ini` line-by-line via regex helpers | Fragile | `IniDocument` line-preserving parser with comments, duplicates, BOM/encoding preservation |
| `AMDNR\.kcdnr-added` marker + hardcoded `AMDNR` removal | Only safe for the one prepared folder | Install manifest with per-file SHA-256 and verified backups |
| Baseline copy of game binaries (284 MB) | Game binaries must not be redistributed or stored by the app | Only files that the app overwrites are backed up, verified and bound to the installation |
| Copying model weights from a fixed `%LOCALAPPDATA%\AMDNR` path | Machine-specific | Manual import wizard / `--user-weights` with SHA-256 validation |
| `FrameGeneration\` folder deployment | Frame Generation is disabled by policy | Never extracted or installed |
| Raw `AMDNR-v0.3.5.8.32` folder inside `Bin\Win64` | Redundant 451 MB duplicate | Only the deployed `AMDNR\` tree plus the verified archive in the app cache |

## Compatibility with the previous AMD configuration

The generated AMD files are semantically identical for all managed keys:

```ini
; KCDDLSS.ini (AMD backend)
Mode = Performance
Preset = Transformer
Sharpness = 0
FrameGeneration = 0
MipBiasOffset = -1.0
GIFullRes = 1
InventoryFix = 1
StableBlur = 1
CleanMotionBlur = 1
SmoothRipples = 1
ShowInfo = 1
NgxDll = AMDNR\OptiScaler.dll
```

```ini
; AMDNR\OptiScaler.ini ([Upscalers], [Libraries], [DlssNr], [FrameGen], ... sections)
Dx11Upscaler = ffx_12
OptiDllPath = AMDNR\OptiScaler
Enabled = true          ; [DlssNr]
NrBackend = mochizuki
AmdRuntimePath = auto
AmdPlacement = pre
AmdModelScale = 100
Passes = 1
AmdFoveatedNr = false
AmdFinalImage = false
MochiModel = auto
... (full list in profiles/catalog.json)
[FrameGen] Enabled = false
```

A user who already runs the previous AMD integration can adopt it: `KcdNeuralEdition.exe --install --profile amd-quality
--adopt-existing --user-weights "<folder>"`. Known KCDDLSS 2.0.5 files are recognised by SHA-256 and backed up; the
existing `KCDDLSS.ini` and `AMDNR\OptiScaler.ini` are backed up, patched in place (comments and user keys survive) and
restored by `--restore`.
