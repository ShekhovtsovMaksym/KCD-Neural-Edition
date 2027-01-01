# KCD Neural Edition v0.1.0-alpha.3 — Release Notes

**Status: alpha pre-release.** This is not a stable release. The release is provided for testing and community feedback.
The application EXE is **unsigned**; Windows SmartScreen may warn on first launch.

KCD Neural Edition is a free, open-source (MIT) Windows desktop installer and manager that adds modern upscaling and
(where supported) neural rendering to **Kingdom Come: Deliverance** (2018, DX11) with one application for NVIDIA GeForce
RTX and AMD Radeon. Frame Generation is always OFF.

Alpha.3 is the public-repository release over alpha.2: documentation, branding, screenshots, CI and repository
templates were finalized for public development, and the NVIDIA DLSS runtime is now downloaded directly from NVIDIA's
official `NVIDIA/DLSS` release instead of being extracted from the KCDDLSS archive (the resulting `nvngx_dlss.dll` is
byte-identical to the hardware-tested file).

## Assets in this Release

| File | Description |
|---|---|
| `KCD-Neural-Edition-v0.1.0-alpha.3-win-x64.exe` | Self-contained single-file WPF application with built-in CLI (no .NET runtime installation needed) |
| `KCD-Neural-Edition-v0.1.0-alpha.3-portable.zip` | Same EXE in portable mode (`portable.flag`: data kept next to the EXE), README (EN/RU/FR), CHANGELOG, LICENSE, notices, third-party license texts |
| `KCD-Neural-Edition-v0.1.0-alpha.3-sbom.json` | Software bill of materials for this release |
| `SHA256SUMS.txt` | SHA-256 checksums of the release artifacts |
| `RELEASE-NOTES.md` | This document |

Internal AMD/NVIDIA hardware regression test packs are built locally/in CI for hardware testing but are **not** attached
to the public Release. No third-party binaries, neural network weights, game files, saves or reference installations are
included in any artifact. Components are downloaded from their official upstream GitHub releases after explicit user
action and verified by SHA-256; user-provided model weights are imported locally and never uploaded.

## Supported operating systems and game versions

- Windows 10 x64 (1903 or newer) or Windows 11 x64. No administrator rights required. No .NET install required.
- Kingdom Come: Deliverance (2018), version **1.9.8, Steam (App ID 379430, buildid 22623230)** — Supported.
- GOG and Epic Games Store 1.9.8-compatible builds — detected as experimental. Other builds are blocked. Kingdom Come:
  Deliverance II is rejected.

## Hardware testing status in this release

- **NVIDIA GeForce RTX 3070 8 GB — HARDWARE VERIFIED** (main menu, 1920×1080 display, 1000 frames per run, 0 errors).
  Through the alpha.2 installer (application code unchanged in alpha.3): DLSS Quality, DLAA, Ultra Quality, Balanced,
  Performance, Ultra Performance, Custom CNN Quality and Custom CNN DLAA all reached Diagnostics `RuntimeVerified 8/8`.
  This result applies to the RTX 3070 only; other RTX models are EXPECTED COMPATIBLE — NOT TESTED.
- **AMD Radeon RX 9070 16 GB — HARDWARE VERIFIED only in the earlier private reference integration** (main menu only)
  for the original modification and neural rendering. **This installer's AMD backend is SOFTWARE TESTED**: the real
  official archives install, verify and uninstall 3,260 files; AMD GPU-override checks pass. A physical RX 9070
  regression test of this installer has **not** been performed yet — treat AMD installer support as awaiting hardware
  verification. Radeon RX 6000/7000 are EXPERIMENTAL.
- **NVIDIA DLSS 5 Neural Rendering** is UNSUPPORTED by this project on all GPUs: no NVIDIA neural runtime, mirror, stub
  or extracted weights are distributed. GTX 10/16, Intel GPUs and older cards are UNSUPPORTED.

See the README compatibility matrix and `docs/18-nvidia-hardware-testing.md` / `docs/19-amd-hardware-testing.md` for
details and limits (main-menu measurements, not gameplay benchmarks; no guaranteed FPS gains).

## NVIDIA functionality

- Native DLSS Super Resolution and DLAA via KCDDLSS 2.0.5 (The Unlicense/MIT parts: `KCDDLSS.asi`, `version.dll`
  = Ultimate ASI Loader 10.0.2, licence texts) and NVIDIA DLSS 310.9.1 (`nvngx_dlss.dll` downloaded directly by the
  user from NVIDIA's official `NVIDIA/DLSS` v310.9.1 GitHub release). NGX is loaded from the installed NVIDIA driver.
  The `nvngx_dlss.dll` copy inside the KCDDLSS archive is not extracted.
- Installed files: `KCDDLSS.asi`, `nvngx_dlss.dll`, `version.dll`, generated `KCDDLSS.ini`, license texts.
- No OptiScaler, AMDNR or Frame Generation is installed for NVIDIA profiles. `FrameGeneration` is never extracted.
- In-game: Options → Advanced Graphics (DLSS/Upscaling, Sharpening, DLSS Model Transformer/CNN); `r_DLSSInfo 1` in the
  console shows live status.

## AMD functionality

- AMDNR 0.3.5.8.32 + AMDNR Mochi 0.1.1 component + FSR 4.1.2 through the DX11→DX12 bridge, plus KCDDLSS 2.0.5 core files
  (only `KCDDLSS.asi`, `version.dll`, loader license extracted from the OptiScaler archive; OptiScaler from that archive
  is not installed). FSR 3 is not offered.
- Profiles: `amd-fsr-only` (FSR 4.1.2, no weights), `amd-quality` (Mochi Before Upscaling, needs weights),
  `amd-foveated` (Foveated Before Upscaling, needs weights), `amd-after-upscaling` (After Upscaling, needs weights),
  `amd-custom`.

## Optional Neural Rendering requirements

- AMD neural-rendering profiles require **user-provided** Mochi 0.1.1 model weights (four `.bin` files). They are not
  included or downloaded by the app. Use Import Neural Model (`--import-weights <folder>`) or choose Install FSR Only.
- The app checks SHA-256 of all four files, stores them locally, excludes them from diagnostics and never uploads them.
- Frame Generation is OFF in every profile.

## Installation

1. Verify the downloaded EXE against `SHA256SUMS.txt` (for example `Get-FileHash .\KCD-Neural-Edition-v0.1.0-alpha.3-win-x64.exe -Algorithm SHA256`).
2. Run the EXE. Accept the SmartScreen prompt only after verifying the checksum (the EXE is unsigned).
3. Confirm the detected game, GPU and recommended profile on the Dashboard, press **Quick Install** or open **Install**
   for the full wizard, and confirm.
4. Launch the game, check Options → Advanced Graphics, then open **Diagnostics** in the app to reach Runtime Verified.
5. CLI users: the same EXE accepts commands such as `--detect`, `--status`, `--diagnose`, `--install`, `--verify`,
   `--repair`, `--restore`, `--uninstall`, `--help`.

## Uninstallation

Use the GUI (**Backup & Restore → Restore original game**, or Dashboard → Uninstall) or
`KCD-Neural-Edition.exe --uninstall` / `--restore` (optionally `--backup-id <id>`). Only files added by the app and
still unchanged are removed; pre-existing files are restored from verified backups; user-modified and unknown files are
kept and reported.

## What changed since alpha.2

- Public GitHub repository structure: issue templates, PR template, code of conduct, Dependabot, `.gitattributes`.
- New public guides (development setup, building from source, hardware testing, AMD/NVIDIA setup) and
  `tools/start-here.ps1` / `tools/start-here.cmd`.
- CI workflows split into build, tests, manual read-only release preparation and an explicit, confirmation-gated
  publication workflow (pre-release for alpha). No automatic publication on push/tags.
- Reworked README in English, Russian and French; original banner/social preview; fresh screenshots without personal paths.
- No third-party binaries or model weights are bundled. The NVIDIA DLSS runtime (`nvngx_dlss.dll` 310.9.1) is
  downloaded by the user straight from NVIDIA's official GitHub release (`NVIDIA/DLSS` v310.9.1); KCDDLSS 2.0.5
  supplies only its Unlicense/MIT files (`KCDDLSS.asi`, `version.dll`, licence texts). AMD components are downloaded
  from their official upstream AMDNR releases. Nothing inside downloaded archives is executed.
- Internal machine-specific reports and old screenshots were removed from the public tree; local source history was
  preserved outside the public repository.
- `tools/verify-portability.ps1` extended to documentation and workflow guards; `tools/check-environment.ps1` marks
  Git/GPU/game as optional.
- 171 non-GUI tests pass (includes a unit test enforcing non-redistributable components and official repository
  download URLs only).

## Known issues

- The EXE is unsigned; SmartScreen can warn. Verify `SHA256SUMS.txt`.
- AMD installer backend has not been re-tested on physical AMD hardware in alpha.2/alpha.3.
- CLI output is English; the GUI is localized in English, Russian and French.
- The update check only reports/skips; it never downloads or applies updates automatically (by design).
- Mochi 0.1.1 does not reduce network size for NR Resolution below 100%; foveated NR is the lighter option.
- Gameplay benchmarks are not claimed; NVIDIA hardware evidence is from the main menu as documented.
- No Intel or GeForce GTX backend.
- Full list: `docs/17-known-issues.md`.

## Third-party credits and licenses

KCD Neural Edition is MIT-licensed. It is not affiliated with or endorsed by Warhorse Studios, Deep Silver, NVIDIA, AMD,
Intel or the authors of KCDDLSS (mrtaxerman, The Unlicense), AMDNR (3zwr1 and contributors, GPL-3.0 repository with
additional notices), OptiScaler (GPL-3.0), Ultimate ASI Loader (ThirteenAG, MIT), Mochi (mochizuki0323 / AMDNR),
NVIDIA DLSS/NGX/Streamline (NVIDIA RTX SDKs License / MIT parts), AMD FidelityFX/FSR (FidelityFX license), Intel XeSS
(Intel XeSS SDK license), SharpCompress (MIT) or .NET (MIT). No third-party binaries or weights are bundled. See
`THIRD-PARTY-NOTICES.md`, `docs/LICENSE-AUDIT.md`, `docs/DISTRIBUTION-POLICY.md` and `docs/DEPENDENCIES.md` for details
and open licensing questions.

## SHA-256 verification

`SHA256SUMS.txt` lists the SHA-256 checksum of every Release asset. On Windows PowerShell:

```powershell
Get-FileHash .\KCD-Neural-Edition-v0.1.0-alpha.3-win-x64.exe -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Both values must match. The source revision is the tagged commit `v0.1.0-alpha.3`.
