# 19. AMD Hardware Testing Status

This page records honestly what is and is not verified for the AMD Radeon backend. Raw logs, screenshots and reference
installation evidence stay in a private local evidence folder and are not part of the repository.

## Status at a glance

| Item | Status |
|---|---|
| Earlier private reference integration on Radeon RX 9070 16 GB (RDNA 4): original AMDNR + Mochi 0.1.1 + FSR 4.1.2 configuration, main menu only | **HARDWARE VERIFIED** in that reference project (not with this installer) |
| This installer (alpha.2/alpha.3) on physical AMD hardware | **NOT YET TESTED** — READY FOR HARDWARE TESTING |
| This installer AMD backend in software tests with real official archives + AMD GPU override | **SOFTWARE TESTED** |
| Radeon RX 6000 / RX 7000 / other RX 9000 models | **EXPERIMENTAL** — not tested by this project |

## What the earlier reference integration showed (RX 9070, main menu only)

The original graphics modification and its neural rendering were verified earlier on a Radeon RX 9070 16 GB (4K display,
main menu, not a gameplay benchmark):

- FSR 4.1.2 through the DX11→DX12 bridge worked with AMDNR + Mochi;
- Neural Rendering Before Upscaling (Mochi 0.1.1, model A, 100%, network padded to 1920×1088 at 1080p input) worked
  with ~7.2 ms average GPU time in the main menu;
- Foveated Before Upscaling (work area 1536×832 at 1080p render size, ~38.4% fewer NR pixels) worked with ~4.56 ms;
- After Upscaling at 3840×2160 worked with ~29.8 ms (network at output resolution);
- NR Resolution 85%/70% did not reduce network size (still ~7.16 ms) and are therefore not offered;
- The AMDNR overlay (`Insert`) and live neural toggle (`Home`) worked.

These are historical facts from a separate reference project. They are **not** results of this installer and are not
presented as gameplay benchmarks. Mochi weights come from the user's own NVIDIA DLL; AMDNR 0.3.5.8.32 is binary-only
upstream at the time of writing.

## What was tested with this installer (software, no physical AMD GPU)

- **Real official archives:** the pinned `KCDDLSS-2.0.5-OptiScaler.7z`, `AMDNR-v0.3.5.8.32.zip` and
  `AMDNR-Mochi-0.1.1-component.zip` were downloaded, SHA-256 verified and installed with the real installer code under
  an isolated fixture game folder with an AMD GPU override. `amd-fsr-only` applied **3,260 files**, `--verify` passed,
  generated `KCDDLSS.ini`/`OptiScaler.ini` managed keys matched the expected reference profile values and
  `--uninstall` removed all 3,260 files.
- **Profile catalog and INI generation:** unit/integration tests assert that all AMD profiles carry the expected managed
  keys, backend isolation (no `nvngx` files, no `NgxDll` in NVIDIA profiles), `FrameGeneration` disabled and
  `OptiDllPath = AMDNR\OptiScaler`, `Dx11Upscaler = ffx_12`, `NrBackend = mochizuki`, placement `pre`/`post` and foveated
  flags.
- **AMD RX 9070 mock via CLI/E2E:** with `KCDNE_GPU_OVERRIDE` describing an RX 9070 (PCI `1002:7550`, 16 GB) and a
  3840×2160 display, `--detect` selects the AMD backend and recommends `amd-quality`; NVIDIA profiles report
  `Unsupported`; `amd-fsr-only` resolves `kcddlss-amd, amdnr-main, amdnr-mochi`; neural profiles additionally require
  `mochi-model-weights`; the scenario is covered by an automated End-to-End test. No hardware claims derive from mock
  runs.
- **GUI flows:** AMD mock preflight/cancel/import dialogs are covered by FlaUI tests with substituted GPU information.

## What still needs a physical AMD run

On a real Radeon RX 9070 (or other RDNA 2+ card) PC, run the alpha.3 application / AMD hardware test pack following
[HARDWARE-TESTING.md](HARDWARE-TESTING.md) and [AMD-SETUP.md](AMD-SETUP.md):

1. `--detect` detects the real AMD GPU/display and recommends the expected profile.
2. `amd-fsr-only`: install, `--verify`, launch the game, confirm FSR 4.1.2 runtime evidence in Diagnostics, uninstall.
3. One neural profile with user-provided weights (for example `amd-quality`): import weights, install, launch, confirm
   Mochi runtime evidence, uninstall/restore.
4. Record app version, GPU, driver, display, game platform, profile, results and sanitized diagnostics; update this
   document, `PROJECT_STATE.md`, README compatibility matrices and `docs/17-known-issues.md` in one change.

Until that run passes, the README and release notes state: AMD backend **SOFTWARE TESTED**, physical regression with this
installer **pending**. Do not upgrade the label without evidence.
