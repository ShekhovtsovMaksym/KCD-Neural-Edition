# KCD Neural Edition

**English** | [Русский](README.ru.md) | [Français](README.fr.md)

![KCD Neural Edition banner](docs/branding/banner.png)

[![Platform: Windows x64](https://img.shields.io/badge/platform-Windows%20x64-0078D6?logo=windows&logoColor=white)](#system-requirements)
[![.NET 10](https://img.shields.io/badge/.NET-10-512BD4?logo=dotnet&logoColor=white)](#building-from-source)
[![License: MIT](https://img.shields.io/badge/license-MIT-yellow.svg)](LICENSE)
[![Status: alpha](https://img.shields.io/badge/status-0.1.0--alpha.4-orange.svg)](CHANGELOG.md)
[![Latest release](https://img.shields.io/github/v/release/ShekhovtsovMaksym/KCD-Neural-Edition?include_prereleases&label=release)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/releases)
[![Build](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/build.yml)
[![Tests](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml/badge.svg?branch=main)](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/actions/workflows/tests.yml)

KCD Neural Edition is a free, open-source Windows installer and graphics manager for **Kingdom Come: Deliverance
(2018)**. It helps you install and manage community upscaling modifications in one application: native NVIDIA DLSS
Super Resolution and DLAA for GeForce RTX, and AMDNR with FSR 4 (plus optional neural rendering) for Radeon.

> **Alpha status (`0.1.0-alpha.4`).** This is an alpha release for testing and community feedback, not a stable release.
> NVIDIA DLSS/DLAA is hardware-verified on a GeForce RTX 3070. The AMD installer backend is hardware-verified on a
> Radeon RX 9070 (owner hardware test of the alpha.3 installer, 2027-01-01) and covered by software tests with the real
> official archives. Read the [compatibility matrix](#compatibility-matrix) before installing.

[Download](../../releases) · [Installation](#installation) · [Compatibility](#compatibility-matrix) · [Troubleshooting](#troubleshooting) · [Build from source](#building-from-source)

![KCD Neural Edition dashboard](docs/screenshots/dashboard.png)

## Overview

Kingdom Come: Deliverance runs on CryEngine and DirectX 11 and has no built-in DLSS or FSR. Community projects such
as [KCDDLSS](https://github.com/qahtni/kcd1-dlss), [AMDNR](https://github.com/3zwr1/AMD-NR---OptiScaler) and
[OptiScaler](https://github.com/optiscaler/OptiScaler) make modern upscaling possible, but setting them up by hand
means editing INI files, matching versions and checking checksums.

KCD Neural Edition does that work for you:

1. Detects your game installation and your graphics card (DXGI vendor/device IDs, not just a GPU name).
2. Selects the matching backend and a recommended profile.
3. Downloads only the official components from their upstream GitHub releases when you ask it to, verifies SHA-256
   and size, and extracts only the documented files.
4. Backs up anything it is about to replace and applies the configuration as a transaction with a write-ahead journal.
   Any error or cancellation rolls the game folder back.
5. Verifies the result and can analyze the game logs afterwards to confirm that upscaling actually ran.
6. Can undo every change from the app.

**What this project is not:** it is not a DLSS/FSR/neural-rendering author. It does not bundle third-party binaries,
neural network weights or game files, and it is not affiliated with Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel
or the authors of the community components. All credits belong to them — see [Credits](#credits).

## Features

- **One app for NVIDIA and AMD** — the backend is chosen automatically from the GPU vendor/device ID.
- **NVIDIA backend:** native DLSS Super Resolution and DLAA through KCDDLSS 2.0.5; the NGX core and DLSS
  runtime (`nvngx_dlss.dll`) are obtained from NVIDIA's driver and NVIDIA's official GitHub release. No OptiScaler or AMDNR is installed for NVIDIA profiles.
- **AMD backend:** AMDNR 0.3.5.8.32 as the provider, FSR 4.1.2 through the DX11→DX12 bridge, and Mochi 0.1.1 neural
  rendering (Before Upscaling, After Upscaling, Foveated) when you provide your own model weights.
- **Frame Generation is always OFF** — it is not installed, not extracted and rejected by manifest validation.
- **Profiles** with compatibility, relative quality/load, limitations and expected resolutions; user profiles can be
  created, duplicated, exported and imported with strict validation.
- **Verified downloads** with pinned versions, SHA-256, resume/retry/cancel, offline cache, local archive import and a
  manual neural-model import wizard (SHA-256 checked, never uploaded).
- **Transactional installation** with staging, conflict detection, verified backup, journal, rollback and crash
  recovery.
- **Reversible** — uninstall removes only files added and unchanged since installation and restores pre-existing files
  from verified backups.
- **Honest diagnostics** — *Installed → Configured → Runtime Verified*; a DLL on disk is never reported as working.
  Stale logs written before the current installation are ignored.
- **Modern dark WPF GUI** in English, Russian and French, plus a scriptable CLI with JSON output in the same EXE.
- **Optional update check** — only if you configure a feed; it reports and never installs anything automatically.

## Screenshots

| Dashboard | Installation Wizard |
|---|---|
| ![Dashboard](docs/screenshots/dashboard.png) | ![Installation wizard](docs/screenshots/install-wizard.png) |

| Custom installation options | Graphics profiles |
|---|---|
| ![Custom installation](docs/screenshots/custom-install.png) | ![Profiles](docs/screenshots/profiles.png) |

| Components | Diagnostics |
|---|---|
| ![Components](docs/screenshots/components.png) | ![Diagnostics](docs/screenshots/diagnostics.png) |

| Backup & Restore | Settings |
|---|---|
| ![Backup and restore](docs/screenshots/backup-restore.png) | ![Settings](docs/screenshots/settings.png) |

Localized dashboards: [Русский](docs/screenshots/dashboard-ru.png) · [Français](docs/screenshots/dashboard-fr.png).
The screenshots were taken with an isolated demonstration game folder and data directory; no personal paths are shown.

## Quick Start

1. Download `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe` from the [Releases](../../releases) page.
2. Run it. The EXE is self-contained: **.NET does not need to be installed**. Windows SmartScreen may warn because the
   alpha build is unsigned — verify the SHA-256 against `SHA256SUMS.txt` before running.
3. The Dashboard shows the detected game, GPU, display and recommended profile.
4. Press **Quick Install** and confirm. If AMD Neural Rendering weights are missing, the app asks first:
   *Install FSR Only*, *Import Neural Model...* or *Cancel*.
5. Launch the game, open **Options → Advanced Graphics** (or the AMDNR overlay with `Insert`) and check that upscaling is
   active. Then open **Diagnostics** in the app to confirm the runtime state from the game logs.

## System Requirements

- Windows 10 x64 (1903 or newer) or Windows 11 x64.
- A supported graphics card (see below). The app does not require administrator rights.
- Kingdom Come: Deliverance (2018), version 1.9.8. Other versions are blocked by default to avoid damage.
- Internet access for component downloads (the app verifies every archive by SHA-256). An offline cache and local
  archive import are supported.
- No .NET runtime installation is needed for the published EXE.

## Compatibility Matrix

Status labels:

- **HARDWARE VERIFIED** — tested on physical hardware of this exact model; the evidence and its limits are documented.
- **SOFTWARE TESTED** — automated tests, including real official archives, passed without claims about physical GPU runs.
- **EXPERIMENTAL** — implemented and expected to work, but not verified by this project.
- **EXPECTED COMPATIBLE** — the upstream component supports this hardware class; this project has not tested it.
- **NOT TESTED** — no evidence yet.
- **UNSUPPORTED** — not offered by this installer.

### Graphics cards

| Device | DLSS Super Resolution | DLAA | FSR 4 | Neural Rendering (Mochi) |
|---|---|---|---|---|
| NVIDIA GeForce RTX 3070 (8 GB) | **HARDWARE VERIFIED** (installer-managed, main menu, 1000 frames per run) | **HARDWARE VERIFIED** | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 30 series (other models) | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 20 series | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 40 series | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED |
| NVIDIA GeForce RTX 50 series | EXPECTED COMPATIBLE — NOT TESTED | EXPECTED COMPATIBLE — NOT TESTED | UNSUPPORTED | UNSUPPORTED (DLSS 5 NR is not offered) |
| GeForce GTX 10 / 16 series | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |
| AMD Radeon RX 9070 (16 GB, RDNA 4) | UNSUPPORTED | UNSUPPORTED | **HARDWARE VERIFIED** with this installer (owner hardware test 2027-01-01) and in the earlier reference integration (main menu only) | **HARDWARE VERIFIED** with this installer (owner hardware test 2027-01-01, own weights required) and in the earlier reference integration (main menu only) |
| AMD Radeon RX 9000 series (other models) | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (own weights required) |
| AMD Radeon RX 7000 series | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (own weights required) |
| AMD Radeon RX 6000 series | UNSUPPORTED | UNSUPPORTED | EXPERIMENTAL | EXPERIMENTAL (own weights required) |
| Intel Arc / integrated GPUs / older cards | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED | UNSUPPORTED |

Important limits of this evidence:

- The RTX 3070 result is for that card only and does not prove support on every RTX model. Hardware runs used a
  1920×1080 display and the main menu (no gameplay FPS benchmarks are claimed).
- For Radeon RX 9070, the owner confirmed on 2027-01-01 that the alpha.3 installer works on physical RX 9070 hardware
  (hardware-verified status). The original graphics modification and neural rendering were also verified earlier in a
  separate reference integration (main menu only, 4K display), and the installer backend passed software tests with
  the real official archives (3,260 files installed, verified and removed). Detailed profile/driver logs of the
  owner's RX 9070 run have not been archived in the repository yet.
- AMD RX 6000/7000 support is experimental and was not tested by this project.
- NVIDIA DLSS 5 Neural Rendering is not provided by this project on any GPU. On RTX 30 it is unsupported; the
  `nvidia-nr-experimental` profile is listed as unsupported/non-installable.

### Technologies via supported GPUs

| Technology | Where it applies | Status |
|---|---|---|
| DLSS Super Resolution | NVIDIA RTX 20+ | HARDWARE VERIFIED on RTX 3070; EXPECTED COMPATIBLE on other RTX 20/30/40/50 models |
| DLAA | NVIDIA RTX 20+ | HARDWARE VERIFIED on RTX 3070; EXPECTED COMPATIBLE on other RTX 20/30/40/50 models |
| FSR 3 | Not offered by this installer | UNSUPPORTED |
| FSR 4 (4.1.2 via DX11→DX12 bridge) | AMD RDNA 2+ profiles | HARDWARE VERIFIED on RX 9070 with this installer (owner test 2027-01-01) and in the earlier reference integration; EXPERIMENTAL on RX 6000/7000 |
| Neural Rendering (Mochi 0.1.1) | AMD RDNA 2+ profiles with user-provided weights | HARDWARE VERIFIED on RX 9070 with this installer (owner test 2027-01-01) and in the earlier reference integration; EXPERIMENTAL on RX 6000/7000 |
| Before Upscaling | Neural Rendering placement (`amd-quality`, `amd-foveated`) | Same status as Neural Rendering |
| After Upscaling | Neural Rendering placement (`amd-after-upscaling`) | Same status as Neural Rendering |
| Foveated Neural Rendering | `amd-foveated` profile | Same status as Neural Rendering |

### Supported game versions

| Platform | Version | Status |
|---|---|---|
| Steam (App ID 379430) | 1.9.8, buildid 22623230 | **Supported** |
| GOG | 1.9.8-compatible | Experimental (detected) |
| Epic Games Store | 1.9.8-compatible (`Bin\Win64MasterMasterEpicPGO`) | Experimental (detected) |
| Steam / any | Other builds | Unknown — installation is blocked |
| Steam | Kingdom Come: Deliverance II (App ID 1771300) | Unsupported — never touched |

## Installation

The **Installation Wizard** (sidebar → Install) walks through: Welcome → Game Detection → Hardware Detection →
Recommended Configuration → Components → Neural Model Import (AMD neural profiles only) → License Information →
Summary → Download & Installation → Finish. Nothing in the game folder changes before you press Install.

Before writing, the engine checks the game, hardware compatibility, running game processes, write access and free disk
space; resolves dependencies; downloads (or uses cache/offline/local import); stages files with explicit extraction
rules; detects conflicts; creates verified backups; journals and applies changes; verifies the result and writes an
install manifest. Any error or cancellation rolls back everything already applied.

The same functionality is available from the command line built into the same EXE:

```text
KcdNeuralEdition.exe --detect
KcdNeuralEdition.exe --status
KcdNeuralEdition.exe --diagnose
KcdNeuralEdition.exe --verify
KcdNeuralEdition.exe --list-profiles
KcdNeuralEdition.exe --install
KcdNeuralEdition.exe --install --profile nvidia-dlaa --dry-run
KcdNeuralEdition.exe --profile amd-quality --user-weights "D:\weights"
KcdNeuralEdition.exe --repair
KcdNeuralEdition.exe --backup
KcdNeuralEdition.exe --recover
KcdNeuralEdition.exe --restore
KcdNeuralEdition.exe --uninstall
KcdNeuralEdition.exe --offline --game-path "D:\Games\KingdomComeDeliverance" --json
KcdNeuralEdition.exe --help
```

## Recommended Profiles

| PC | Display | Recommended profile | Render → Output | Notes |
|---|---|---|---|---|
| RTX 3070 / other RTX 20–40 | 1920×1080 | `nvidia-quality` (NVIDIA-03) | 1280×720 → 1920×1080 | Transformer preset K on RTX 20/30; Frame Generation OFF |
| RTX 20–40 | 1440p / ultrawide | `nvidia-quality` | NGX optimal sizes (estimates until confirmed in the log) | Try Balanced/Performance if you need more performance |
| RTX 40/50 | 4K | `nvidia-performance` (recommended at ≥ 4K) or `nvidia-quality` | 1920×1080 → 3840×2160 | DLAA only if you have headroom |
| RTX 30/40 | any | `nvidia-dlaa` (NVIDIA-01) | native → native | Best image quality, highest load |
| Radeon RX 9070 | 4K | `amd-quality` (AMD-02) | 1920×1080 → 3840×2160, NR 100% Before Upscaling | Requires user-provided Mochi weights |
| Radeon RX 9070 | 1440p / lighter | `amd-foveated` (AMD-03) | NR work 1536×832 at 1080p render size | Less neural-rendering work than full-frame NR |
| Radeon RDNA 2+ | any | `amd-fsr-only` (AMD-01) | FSR 4.1.2 only | No model weights required |

The app never changes your Windows resolution and never lowers your in-game graphics settings. `KCDDLSS.ini` values
such as `Mode` are written by the installer; you do not need to edit them by hand.

## NVIDIA DLSS and DLAA

- Components downloaded from official sources and verified: **KCDDLSS 2.0.5** (The Unlicense; also supplies
  **Ultimate ASI Loader 10.0.2** as `version.dll` and the NVIDIA license text) and **NVIDIA DLSS 310.9.1**
  (`nvngx_dlss.dll`), downloaded **directly from NVIDIA's official GitHub release** `NVIDIA/DLSS` v310.9.1
  (`ngx_dlss_demo_windows.zip`). The `nvngx_dlss.dll` copy inside the KCDDLSS archive is not extracted, and the
  `FrameGeneration` folder is never extracted.
- Installed files: `KCDDLSS.asi`, `nvngx_dlss.dll`, `version.dll`, generated `KCDDLSS.ini` and license texts.
- The NGX core is loaded from the installed NVIDIA driver (`_nvngx.dll`). Runtime diagnostics expect log lines such as
  `NVSDK_NGX_D3D11_Init_ProjectID: result 0x1` and `CreateFeature … result 0x1`.
- In-game rows in **Options → Advanced Graphics**: DLSS/Upscaling, Sharpening and DLSS Model (Transformer/CNN). The
  console command `r_DLSSInfo 1` (console key is left of `1`) shows the live status line.

Technical details: [docs/08-nvidia-integration.md](docs/08-nvidia-integration.md) and [docs/NVIDIA-SETUP.md](docs/NVIDIA-SETUP.md).

## AMD FSR

- Components: **KCDDLSS 2.0.5** core files from the `KCDDLSS-2.0.5-OptiScaler.7z` package (only `KCDDLSS.asi`,
  `version.dll` and the loader license are extracted; OptiScaler from that archive is not installed), **AMDNR
  0.3.5.8.32** and the **AMDNR Mochi 0.1.1** component — all downloaded on request from their official GitHub releases
  and SHA-256 verified.
- Runtime layout: `KCDDLSS.asi` loads `AMDNR\OptiScaler.dll`; AMDNR loads FSR 4.1.2 from its own folder; the DX11→DX12
  bridge is provided by AMDNR. Upstream profiles use FSR 4.1.2 (`Dx11Upscaler = ffx_12`). FSR 3 is not offered.
- In-game: `Insert` opens the AMDNR overlay; `Home` toggles neural rendering live when it is enabled.
- The AMD backend is hardware-verified on Radeon RX 9070 (owner hardware test of the alpha.3 installer, 2027-01-01)
  and integration-tested with real official archives — see [docs/19-amd-hardware-testing.md](docs/19-amd-hardware-testing.md).

Technical details: [docs/07-amd-integration.md](docs/07-amd-integration.md) and [docs/AMD-SETUP.md](docs/AMD-SETUP.md).

## Neural Rendering

"Neural Rendering" means two different things in this project:

1. **AMDNR + Mochi 0.1.1 on AMD Radeon** — implemented and offered through the `amd-quality`, `amd-after-upscaling` and
   `amd-foveated` profiles. It needs **your own** Mochi model weights (see below). In the earlier RX 9070 reference
   integration (main menu measurements, not gameplay benchmarks): Before Upscaling worked at 1920×1080 input with
   ~7.2 ms GPU time, After Upscaling at 3840×2160 with ~29.8 ms, Foveated with ~4.6 ms. Mochi 0.1.1 does not shrink its
   network for NR Resolution below 100%, so 85%/70% profiles are not offered.
2. **NVIDIA DLSS 5 Neural Rendering on GeForce RTX** — **not supported or distributed by this project.** It targets
   RTX 50-class hardware, requires NVIDIA components this project does not host, and is explicitly unsupported on
   RTX 30. No NVIDIA runtime, mirror, stub or extracted weights are provided.

### Before vs After Upscaling

- **Before Upscaling (`amd-quality`, `amd-foveated`)** runs the neural network on the lower-resolution render image
  before FSR upscales it. This is the lighter and recommended default.
- **After Upscaling (`amd-after-upscaling`)** runs the network at output resolution after upscaling. It is heavier
  (network work at 3840×2160 in the earlier reference measurement).

### Foveated Neural Rendering

The `amd-foveated` profile runs Before Upscaling neural rendering on a smaller work area (for example 1536×832 at a
1080p render size) — about 38% fewer neural-rendering pixels in the earlier reference measurement. It is intended for
lighter/1440p setups or when full-frame neural rendering is too expensive.

### Neural Model Import

The AMD neural-rendering profiles need four `.bin` weight files that are **not** included in the app anymore than in
this repository. If you already have them, use **Import Neural Model...** in the wizard or
`--import-weights <folder>`. The app checks the SHA-256 of all four files and copies them locally; it never uploads
them and excludes them from diagnostics. If you do not have the files, choose **Install FSR Only** (or the
`amd-fsr-only` profile). See [docs/09-neural-rendering.md](docs/09-neural-rendering.md).

## Backup and Restore

- Before replacing any existing file, the installer creates a verified backup (SHA-256 checked).
- **Backup & Restore** in the GUI (or `--backup`, `--restore`, `--list-backups`) lets you create a manual snapshot of
  the managed game files and restore the original game state.
- Backups are tied to a game path, machine and GPU vendor; restoring an NVIDIA backup on an AMD machine (or another PC)
  is refused by design.
- If a transaction is interrupted (crash, power loss, killed process), the journal is detected on the next start and
  rolled back automatically; `--recover` does the same explicitly.

## Uninstallation

- GUI: **Backup & Restore → Restore original game** (or Dashboard → Uninstall).
- CLI: `KcdNeuralEdition.exe --uninstall` or `--restore` (optionally `--backup-id <id>`).

Only files recorded in the installation manifest and still matching their installed SHA-256 are removed. Files that
existed before installation are restored from verified backups. Files you edited after installation, other mods, saves
and unknown files are kept and reported. Original game executables are never modified.

## Troubleshooting

| Symptom | What to check |
|---|---|
| "Game installation not found" | Pass the game folder explicitly: `--game-path` or Settings → Game selection. A bare copied `Bin\Win64` folder is rejected on purpose. |
| "Conflicting files were found" | An unknown `version.dll`, `dxgi.dll`, `KCDDLSS.asi` etc. is present. The app never overwrites unknown files. Run `--install --dry-run` for details. |
| "Adoption required" | Known KCDDLSS/Ultimate ASI Loader files from an earlier manual install exist. Confirm adoption in the GUI or add `--adopt-existing`; a backup is created first. |
| Game starts but nothing is upscaled | Run `KcdNeuralEdition.exe --diagnose`; check `KCDDLSS.log` for `CreateFeature … result 0x1`, and select a DLSS/Upscaling mode in Options → Advanced Graphics. |
| AMD profile asks for weights | Import the four `.bin` files (SHA-256 checked) or use `amd-fsr-only`. |
| Diagnostics says "Installed (configured, not runtime-verified)" | Normal after installation. Launch the game once, then run Diagnostics again. You can also see "Not tested" if the existing log predates the current install. |
| SmartScreen warning on first launch | Expected for an unsigned alpha. Verify `SHA256SUMS.txt` from the release. |
| Want to see everything that changed | Run `--verify`; open the installation manifest from Settings → Application data. |

## Known Issues

- NVIDIA DLSS 5 Neural Rendering is unavailable on GeForce RTX 30 and is not offered by this project on any GPU.
- AMD installer backend is hardware-verified on Radeon RX 9070 (owner test, 2027-01-01); other Radeon models remain
  experimental. Use the hardware test guidance in [docs/HARDWARE-TESTING.md](docs/HARDWARE-TESTING.md) for new reports.
- Arbitrary custom DLSS render scale is not supported by KCDDLSS 2.0.5.
- Render sizes for resolutions other than 1920×1080 are factor-table estimates until confirmed in the log.
- The EXE is not code-signed yet; Windows SmartScreen may warn.
- Full list: [docs/17-known-issues.md](docs/17-known-issues.md).

## FAQ

**Is this legal / does it modify game files?** The app never modifies `KingdomCome.exe`, `WHGame.dll` or other original
game files. It adds mod files next to them and restores everything on uninstall. Third-party components are downloaded
from their official GitHub releases only when you ask; model weights must be provided by you. See
[docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md) and [docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md).

**Does it enable Frame Generation?** No. Frame Generation is disabled by policy in every profile and validated by tests.

**Will it work with Kingdom Come: Deliverance II?** No. The second game is detected and rejected.

**Does the app send any data anywhere?** No telemetry, no ads, no registration, no server. Diagnostic ZIPs are created
only when you click Export, are sanitized (user/host names and personal paths replaced), and are never uploaded.

**Does it guarantee more FPS?** No. Upscaling trades render resolution for performance; results depend on your GPU,
CPU, resolution and settings. No gameplay benchmark numbers are claimed.

**My question is not here.** Open an issue with a diagnostic report (`KcdNeuralEdition.exe --diagnose --output report.zip`).

## Building From Source

Requirements: Windows x64, .NET 10 SDK and optionally Git. No Visual Studio, admin rights or game installation are
required for building and for the 171 automated non-GUI tests. GUI (FlaUI) tests additionally need a desktop session,
the real 1.9.8 game binaries for an isolated fixture copy and a cached official `KCDDLSS-2.0.5.7z` and NVIDIA DLSS SDK `ngx_dlss_demo_windows-310.9.1.zip` archives.

```powershell
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1      # environment, build, tests, next steps
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1            # 171 non-GUI tests
powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1         # 9 GUI tests (when prerequisites exist)
powershell -ExecutionPolicy Bypass -File tools\publish.ps1         # EXE, portable ZIP, test packs, SBOM, SHA256SUMS
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
```

See [docs/BUILDING-FROM-SOURCE.md](docs/BUILDING-FROM-SOURCE.md), [docs/DEVELOPMENT-SETUP.md](docs/DEVELOPMENT-SETUP.md)
and [AGENTS.md](AGENTS.md) (rules for developers and AI agents continuing the project).

## Contributing

Contributions are welcome — bug reports, compatibility reports, documentation, translations and code. Read
[CONTRIBUTING.md](CONTRIBUTING.md), [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md), [SECURITY.md](SECURITY.md) and [AGENTS.md](AGENTS.md)
first. Never attach game files, third-party binaries, neural network weights, saves, logs with personal paths or
backup archives to issues or pull requests. Run `tools\test.ps1` and `tools\verify-portability.ps1` before submitting.

## Roadmap

See [docs/23-roadmap.md](docs/23-roadmap.md). Highlights: community hardware reports for RTX 20/40/50 and RDNA 2/3,
optional code signing, further localization, improved custom render-scale research. Additional runtimes are added only
after licence review and hardware verification.

## Credits

KCD Neural Edition exists thanks to these community projects and companies (no endorsement is implied):

- **KCDDLSS** by mrtaxerman ([qahtni/kcd1-dlss](https://github.com/qahtni/kcd1-dlss)) — The Unlicense.
- **AMDNR** by 3zwr1 and contributors ([3zwr1/AMD-NR---OptiScaler](https://github.com/3zwr1/AMD-NR---OptiScaler)) — GPL-3.0
  repository with additional notices inside the package. Not redistributed by this project.
- **OptiScaler** by the OptiScaler team ([optiscaler/OptiScaler](https://github.com/optiscaler/OptiScaler)) — GPL-3.0.
  Used inside AMDNR; not installed separately by this app.
- **Ultimate ASI Loader** by ThirteenAG — MIT.
- **Mochi neural rendering runtime** by mochizuki0323 and the AMDNR project.
- **NVIDIA DLSS / NGX / Streamline** — NVIDIA Corporation, NVIDIA RTX SDKs License / MIT parts.
- **AMD FidelityFX SDK / FSR** — Advanced Micro Devices, Inc., FidelityFX license.
- **Intel XeSS** — Intel Corporation, Intel XeSS SDK license (shipped inside AMDNR, not used on the NVIDIA path).
- **SharpCompress** by Adam Hathcock and contributors — MIT. **.NET** — .NET Foundation and contributors — MIT.
- **Kingdom Come: Deliverance** © Warhorse Studios / Deep Silver.

## Third-Party Licenses

- This repository's own source code and documentation: **MIT** — see [LICENSE](LICENSE).
- [THIRD-PARTY-NOTICES.md](THIRD-PARTY-NOTICES.md),
  [docs/LICENSE-AUDIT.md](docs/LICENSE-AUDIT.md), [docs/DISTRIBUTION-POLICY.md](docs/DISTRIBUTION-POLICY.md),
  [docs/DEPENDENCIES.md](docs/DEPENDENCIES.md).
- License texts copied for convenience: `licenses/third-party/`.
- No third-party binaries, archives, model weights or game files are stored in this repository or bundled in the
  application EXE. Open licensing questions are recorded honestly in the license audit.

## Disclaimer

KCD Neural Edition is an independent, non-commercial open-source project. It is not affiliated with, sponsored or
endorsed by Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel, Nexus Mods or the authors of KCDDLSS, AMDNR, OptiScaler,
Mochi, Ultimate ASI Loader or any other third-party component. All trademarks belong to their owners. The software is
provided "as is", without warranty of any kind. Use at your own risk and keep backups (the app creates them for you).
