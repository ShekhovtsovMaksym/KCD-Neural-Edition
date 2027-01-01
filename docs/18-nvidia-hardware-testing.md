# 18. NVIDIA Hardware Testing — GeForce RTX 3070

This page summarizes the public, sanitized results of real hardware testing on an NVIDIA GeForce RTX 3070. Raw logs,
screenshots, baseline copies and per-run evidence stay in a private local evidence folder and are not part of the
repository. Test methodology: [HARDWARE-TESTING.md](HARDWARE-TESTING.md).

## Test platform

| Component | Value |
|---|---|
| GPU | NVIDIA GeForce RTX 3070, Ampere, 8 GB (PCI `0x10de:0x2488`), D3D12 feature levels 12_1/12_0/11_1/11_0 |
| Driver | NVIDIA 621.47 (Windows 32.0.16.2147) |
| Display | 1920×1080 @ 60 Hz (not 4K) |
| OS | Windows 11 x64 |
| Game | Kingdom Come: Deliverance 1.9.8 Steam (App ID 379430, buildid 22623230) |
| Clean baseline | `Bin\Win64` contained only `KingdomCome.exe` and `WHGame.dll`; hashes were recorded and stayed unchanged by the app |

## What was verified

All runs were real game launches (main menu, 1000 frames per run, 0 errors) through the published installer builds:

- **alpha.1 installer:** clean install via the published EXE, KCDDLSS 2.0.5 downloaded from the official release and
  SHA-256 verified, 6 files placed, no `FrameGeneration` folder, static `--verify` OK, Diagnostics `RuntimeVerified`.
  Uninstall removed exactly the added files, original game binaries stayed identical; clean reinstall and final
  Quality run passed.
- **alpha.2 installer (application code unchanged in alpha.3):** all installable NVIDIA profiles/modes reached
  Diagnostics **`RuntimeVerified 8/8`**:

| Profile / mode | Render → output (1920×1080 display) | Preset | Result |
|---|---|---|---|
| `nvidia-quality` | 1280×720 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-dlaa` | 1920×1080 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-ultra-quality` | 1594×896 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-balanced` | 1114×626 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-performance` | 960×540 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-ultra-performance` | 640×360 → 1920×1080 | Transformer → K | RuntimeVerified 8/8 |
| `nvidia-custom` Quality | 1280×720 → 1920×1080 | CNN → E | RuntimeVerified 8/8 |
| `nvidia-custom` DLAA | 1920×1080 → 1920×1080 | CNN → F | RuntimeVerified 8/8 |

Runtime evidence in `KCDDLSS.log` included NGX initialization from the NVIDIA driver (`_nvngx.dll`),
`NVSDK_NGX_D3D11_Init_ProjectID: result 0x1`, `CreateFeature … result 0x1`, adapter `0x10de:0x2488`, upscaled frame
counts with zero errors. No `ForceDlssSr`, OptiScaler or AMDNR component was present for NVIDIA profiles.

## Lifecycle checks

- `--repair`: idempotent, configuration re-applied from verified components.
- `--backup`: manual backup created and verified (SHA-256).
- `--uninstall`: removed exactly the files added by the app (6 files on a clean install), 0 restored/skipped, original
  binaries untouched; `--verify` then reported not installed.
- Stale-log protection: after repair/reinstall, an older `KCDDLSS.log` was correctly ignored (`NOT TESTED`) until a new
  game run produced a fresh log.
- Custom profile overrides (CNN presets E/F, sharpness, etc.) were persisted in the install manifest and applied by
  verify/repair/analyze.
- Frame Generation folder absent in every state; Frame Generation OFF in every generated `KCDDLSS.ini`.

## Limits and pending items

- Evidence is from **this RTX 3070 only** and does not generalize to other RTX 20/30/40/50 models.
- Measurements were made in the **main menu** on a 1920×1080 display; no gameplay benchmarks, no 4K/DPI matrix, no
  frame-time analysis are claimed.
- `nvidia-nr-experimental` (DLSS 5 Neural Rendering) remains **UNSUPPORTED** on RTX 30 and is not installable; no NVIDIA
  neural runtime is provided or downloaded by this project.
- Alpha.3 changes only version metadata, docs, CI and tooling; no new hardware run was required for the unchanged
  application logic. New hardware reports from the community are welcome via the Compatibility Report issue template.
- The render size for Ultra Quality/Balanced on non-1080p displays remains a factor-table estimate until confirmed in
  the log.
