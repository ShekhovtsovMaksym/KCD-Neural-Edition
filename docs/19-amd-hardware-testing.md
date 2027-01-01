# 19. AMD Hardware Testing Status

This page records what is verified for the AMD Radeon backend. Raw logs, screenshots and reference installation evidence
stay in a private local evidence folder and are not part of the repository.

## Status at a glance

| Item | Status |
|---|---|
| **This installer on physical Radeon RX 9070 16 GB (RDNA 4)** | **HARDWARE VERIFIED** — owner hardware test report, 2027-01-01: the alpha.3 installer works on the second PC with Radeon RX 9070. Detailed profile/driver logs of that run have not been archived in the repository yet. |
| Earlier private reference integration on RX 9070 (original AMDNR + Mochi 0.1.1 + FSR 4.1.2 configuration, main menu only) | **HARDWARE VERIFIED** (separate reference project) |
| This installer AMD backend in software tests with real official archives + AMD GPU override | **SOFTWARE TESTED** |
| Radeon RX 6000 / RX 7000 / other RX 9000 models | **EXPERIMENTAL** — not tested by this project |

## Owner hardware test (2027-01-01)

On 2027-01-01 the project owner reported a successful run of the alpha.3 installer on the second test PC with a Radeon
RX 9070: "everything works well". This is recorded as **HARDWARE VERIFIED** for the Radeon RX 9070 with this installer.

- What is confirmed: the alpha.3 application and AMD backend work on physical RX 9070 hardware.
- What is not yet recorded in the repository: exact driver version, display resolution, which profile(s) were run
  (`amd-fsr-only`, `amd-quality`, `amd-foveated`, `amd-after-upscaling`), whether user-provided Mochi weights were
  imported, and sanitized diagnostics. When available, add them here and in `PROJECT_STATE.md` without personal data.
- RX 9070 results do not generalize to other Radeon models (RX 6000/7000/other RX 9000 stay EXPERIMENTAL).

## Earlier reference integration observations (RX 9070, main menu only)

The original graphics modification and its neural rendering were verified earlier on a Radeon RX 9070 16 GB (4K display,
main menu, not a gameplay benchmark):

- FSR 4.1.2 through the DX11→DX12 bridge worked with AMDNR + Mochi;
- Neural Rendering Before Upscaling (Mochi 0.1.1, model A, 100%, network padded to 1920×1088 at 1080p input) worked
  with ~7.2 ms average GPU time in the main menu;
- Foveated Before Upscaling (work area 1536×832 at 1080p render size, ~38.4% fewer NR pixels) worked with ~4.56 ms;
- After Upscaling at 3840×2160 worked with ~29.8 ms (network at output size);
- NR Resolution 85%/70% did not reduce network size (still ~7.16 ms) and are therefore not offered;
- The AMDNR overlay (`Insert`) and live neural toggle (`Home`) worked.

These are historical facts from a separate reference project (not gameplay benchmarks). Mochi weights come from the
user's own NVIDIA DLL; AMDNR 0.3.5.8.32 is binary-only upstream at the time of writing.

## Software tests with this installer (no physical AMD GPU required)

- **Real official archives:** the pinned `KCDDLSS-2.0.5-OptiScaler.7z`, `AMDNR-v0.3.5.8.32.zip` and
  `AMDNR-Mochi-0.1.1-component.zip` were downloaded, SHA-256 verified and installed with the real installer code under
  an isolated fixture game folder with an AMD GPU override. `amd-fsr-only` applied **3,260 files**, `--verify` passed,
  generated `KCDDLSS.ini`/`OptiScaler.ini` managed keys matched the expected profile values and `--uninstall` removed all
  3,260 files.
- **Profile catalog and INI generation:** unit/integration tests assert that all AMD profiles carry the expected managed
  keys, backend isolation (no `nvngx` files, no `NgxDll` in NVIDIA profiles), `FrameGeneration` disabled and
  `OptiDllPath = AMDNR\OptiScaler`, `Dx11Upscaler = ffx_12`, `NrBackend = mochizuki`, placement `pre`/`post` and foveated
  flags.
- **AMD RX 9070 mock via CLI/E2E:** with `KCDNE_GPU_OVERRIDE` describing an RX 9070 (PCI `1002:7550`, 16 GB) and a
  3840×2160 display, `--detect` selects the AMD backend and recommends `amd-quality`; NVIDIA profiles report
  `Unsupported`; `amd-fsr-only` resolves `kcddlss-amd, amdnr-main, amdnr-mochi`; neural profiles additionally require
  `mochi-model-weights`; the scenario is covered by an automated End-to-End test.
- **GUI flows:** AMD preflight/cancel/import dialogs are covered by FlaUI tests with substituted GPU information.

## What would strengthen the evidence

Run the alpha.4 application / AMD hardware test pack on the RX 9070 PC following [HARDWARE-TESTING.md](HARDWARE-TESTING.md)
and [AMD-SETUP.md](AMD-SETUP.md), then record: driver version, display, profile(s), Diagnostics result (`Runtime
Verified` / log evidence), and uninstall/restore result. Submit sanitized details via the Compatibility Report issue
template. Do not attach weights, DLLs, game files or personal paths.
