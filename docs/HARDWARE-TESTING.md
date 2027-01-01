# Hardware Testing

This page explains how hardware verification is done for KCD Neural Edition, what is verified today, and how to test
your own RTX or Radeon PC without publishing private data.

## Principles

- **Hardware tests are never run on GitHub-hosted runners.** CI runners have no discrete gaming GPU and no game. CI runs
  build, portability checks and the 171 non-GUI tests only.
- **Labels are earned.** A feature is *HARDWARE VERIFIED* only after a real run on that GPU model with evidence in the
  game logs. Software tests, mock GPUs and upstream compatibility statements are labelled *SOFTWARE TESTED*,
  *EXPERIMENTAL* or *EXPECTED COMPATIBLE*.
- **No overgeneralization.** A result on RTX 3070 does not prove other RTX 30 models; an RX 9070 result does not prove
  RX 7800 XT or RX 6600.
- **Main menu is not gameplay.** Current NVIDIA evidence and the earlier AMD reference measurements are from the main
  menu. No FPS gains or gameplay benchmarks are claimed.
- **Evidence stays local.** Do not commit game logs, screenshots of the game, installed DLLs/archives, fixture copies,
  real game executables or machine-specific reports. Report only sanitized summaries and sanitized diagnostic ZIPs.

## Current status

| Platform | What was physically tested | Result |
|---|---|---|
| NVIDIA GeForce RTX 3070 8 GB, driver 621.47, 1920×1080 | KCDDLSS 2.0.5 via the alpha.1 and alpha.2 installers; all DLSS modes, DLAA, Transformer and CNN presets | **HARDWARE VERIFIED** — RuntimeVerified 8/8, 1000 frames, 0 errors (main menu). See [18-nvidia-hardware-testing.md](18-nvidia-hardware-testing.md) |
| AMD Radeon RX 9070 16 GB (earlier private reference integration) | Original AMDNR + Mochi 0.1.1 + FSR 4.1.2 configuration, main menu, 4K display | **HARDWARE VERIFIED** in that reference integration only (main menu): FSR 4.1.2, NR Before/After/Foveated |
| AMD Radeon RX 9070 (this installer, alpha.3) | Owner hardware test on physical RX 9070 (alpha.3 installer works) + software test with real official archives + AMD GPU override (3,260 files install/verify/uninstall) | **HARDWARE VERIFIED** (owner report 2027-01-01; detailed logs pending archive) + **SOFTWARE TESTED** |
| Other RTX 20/30/40/50 models, Radeon RX 6000/7000 | — | NOT TESTED / EXPERIMENTAL |

Detailed public summaries: [18-nvidia-hardware-testing.md](18-nvidia-hardware-testing.md),
[19-amd-hardware-testing.md](19-amd-hardware-testing.md). Setup guides: [NVIDIA-SETUP.md](NVIDIA-SETUP.md),
[AMD-SETUP.md](AMD-SETUP.md).

## What you need

- A PC with the target GPU, current/known-good graphics driver, Windows 10/11 x64.
- Kingdom Come: Deliverance 1.9.8 (Steam supported; GOG/Epic experimental). **Prefer a clean copy of the game folder or
  a full verified backup** before testing, because test installs add files under `Bin\Win64`. The app creates backups,
  but a baseline copy is safer.
- The alpha.4 application EXE (published release or locally built `artifacts\KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe`).
- For AMD neural rendering: four user-provided Mochi `.bin` files (`--import-weights` checks SHA-256).
- Internet for the first component download, or pre-seed the cache/use `--offline` with local archive import.

## NVIDIA GPU test procedure

1. **Record the baseline.** Note GPU model, driver version, Windows build, display resolution. Optionally hash
   `KingdomCome.exe` and `WHGame.dll` before testing.
2. **Detect and plan.**
   ```powershell
   .\KCD-Neural-Edition.exe --detect --json
   .\KCD-Neural-Edition.exe --list-profiles --json
   .\KCD-Neural-Edition.exe --install --profile nvidia-quality --dry-run --json
   ```
   Expected: `nvidia-quality` is recommended for 1080p, no conflicting files, no changes written in dry-run.
3. **Install** via GUI Quick Install or `--install --profile nvidia-quality`. Confirm that only `KCDDLSS.asi`,
   `nvngx_dlss.dll`, `version.dll`, `KCDDLSS.ini` and the two license texts were added and that no `FrameGeneration`
   folder exists.
4. **Static verification:** `--verify` and `--status` must report the installed files verified and state *Configured*,
   runtime *Not tested* (until the game runs).
5. **Run the game** (main menu is enough for runtime verification). In Options → Advanced Graphics select the DLSS mode
   matching the profile (or DLAA). For quick checks the console command `r_DLSSInfo 1` shows the active mode, render and
   output resolution, model and frame count.
6. **Diagnose:** run `--diagnose` or open Diagnostics in the GUI. *Runtime Verified* requires the fresh `KCDDLSS.log`
   (written after this installation) to show NGX initialization and feature creation with result `0x1`, adapter
   `0x10de:...`, frames upscaled and zero errors. An old log is ignored as stale.
7. **Test other modes if time permits:** switch profile (`--profile nvidia-dlaa`, `nvidia-balanced`, etc.), run the
   game again, re-run diagnostics. Verify there is no mixed NVIDIA/AMD configuration.
8. **Lifecycle:** run `--repair` (idempotent), `--backup`, `--uninstall` (or GUI Restore original game); confirm
   `--verify` reports clean/not installed, then optionally reinstall. Confirm `KingdomCome.exe` and `WHGame.dll` hashes
   did not change.
9. **Export sanitized diagnostics** (`--diagnose --output report.zip`) and keep raw logs/screenshots in a private folder
   outside the repository.

Use the **Compatibility Report** issue template to report the result publicly: app version, GPU, driver, display, game
platform, profile, result and sanitized observations (no paths, no DLLs, no logs with personal data).

## AMD GPU test procedure

Same principles, with the AMD backend:

1. Ensure the GPU is detected as AMD RDNA 2+ and the recommended profile matches the display. Do **not** use an NVIDIA
   card with a fake GPU override for hardware claims — overrides are software tests only.
2. Start with `amd-fsr-only` (no weights) to verify the backend: `--install --profile amd-fsr-only`, `--verify`, run the
   game, open the AMDNR overlay (`Insert`) and confirm FSR 4.1.2 is active in the game log, then `--diagnose`.
3. For neural rendering profiles (`amd-quality`, `amd-foveated`, `amd-after-upscaling`), import your own weights with
   `--import-weights <folder>` or GUI *Import Neural Model...*, install the profile, run the game, toggle with `Home`
   if needed, and confirm the Neural Rendering log evidence in Diagnostics.
4. Test `--uninstall`/Restore and confirm all 3,260+ added files are removed, pre-existing configs restored and original
   game executables untouched.
5. Record measurements honestly: scene (main menu vs gameplay), resolution, profile, and relative observations. Do not
   claim FPS gains without a reproducible methodology.

AMD verification status is tracked in [19-amd-hardware-testing.md](19-amd-hardware-testing.md). The RX 9070 installer
run is owner-confirmed (2027-01-01, alpha.3 installer works). When more hardware evidence is recorded, update that file,
`PROJECT_STATE.md`, the compatibility matrices in the READMEs and `docs/17-known-issues.md` in the same pull request.

## Hardware test packs

`tools\publish.ps1` builds two internal regression packs from `packaging/amd-test/` and `packaging/nvidia-test/`:
`KCD-Neural-Edition-v<version>-amd-test.zip` and `-nvidia-test.zip`. They contain the application EXE, `START-*.cmd`,
`COLLECT-RESULTS.cmd`, `RESTORE.cmd`, a README and licenses. They are available as CI workflow artifacts
(`hardware-test-packs`) and locally after `tools\publish.ps1`, but are **not attached to public GitHub Releases**.
The scripts write results to a local `results\` folder next to the pack. Remove personal data before sharing results.

## Reporting template

```text
Application version:
GPU (model, VRAM):
Driver version:
Windows version:
Display (resolution @ Hz):
Game platform/version:
Profile(s) tested:
Installation method (GUI Quick Install / wizard / CLI):
Dry-run conflicts:
Install result:
Game run result (mode/preset visible, Runtime Verified or not):
Lifecycle (repair/backup/uninstall):
Known issues observed:
Sanitized diagnostic ZIP attached: yes/no
```

Never attach: game executables/DLLs, component archives, neural weights, saves, raw installation logs with personal
paths, backups.
