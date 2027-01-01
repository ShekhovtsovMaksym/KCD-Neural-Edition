# KCD Neural Edition v0.1.0-alpha.4 — Release Notes

**Status: alpha.** This is an alpha build for testing and community feedback, not a stable release. It is published as
the latest visible GitHub Release so users can find it easily; the alpha status remains. The application EXE is
**unsigned**; Windows SmartScreen may warn on first launch.

KCD Neural Edition is a free, open-source (MIT) Windows desktop installer and manager that adds modern upscaling and
(where supported) neural rendering to **Kingdom Come: Deliverance** (2018, DX11) with one application for NVIDIA GeForce
RTX and AMD Radeon. Frame Generation is always OFF.

Alpha.4 records the owner's hardware confirmation of the AMD backend on a physical **Radeon RX 9070** and republishes
the alpha with that status. Application logic is unchanged from alpha.3 (which itself moved the NVIDIA DLSS runtime
download directly to NVIDIA's official release).

## Assets in this Release

| File | Description |
|---|---|
| `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe` | Self-contained single-file WPF application with built-in CLI (no .NET runtime installation needed) |
| `KCD-Neural-Edition-v0.1.0-alpha.4-portable.zip` | Same EXE in portable mode (`portable.flag`: data kept next to the EXE), README (EN/RU/FR), CHANGELOG, LICENSE, notices, third-party license texts |
| `KCD-Neural-Edition-v0.1.0-alpha.4-sbom.json` | Software bill of materials for this release |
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
  Through the alpha.2 installer (application logic unchanged): DLSS Quality, DLAA, Ultra Quality, Balanced, Performance,
  Ultra Performance, Custom CNN Quality and Custom CNN DLAA all reached Diagnostics `RuntimeVerified 8/8`. This applies
  to the RTX 3070 only; other RTX models are EXPECTED COMPATIBLE — NOT TESTED.
- **AMD Radeon RX 9070 16 GB — HARDWARE VERIFIED with this installer** (owner hardware test, 2027-01-01: the alpha.3
  installer works on physical RX 9070 hardware). The original modification and neural rendering were also verified
  earlier in the private reference integration (main menu only), and the installer backend is SOFTWARE TESTED with the
  real official archives (3,260 files install/verify/uninstall). Detailed profile/driver logs of the owner's RX 9070 run
  are not yet archived in the repository. Other Radeon models (RX 6000/7000, other RX 9000) remain EXPERIMENTAL.
- **NVIDIA DLSS 5 Neural Rendering** is UNSUPPORTED by this project on all GPUs: no NVIDIA neural runtime, mirror, stub
  or extracted weights are distributed. Community RTX 40/RTX 50 mods rely on leaked/patched proprietary NVIDIA binaries
  and are not integrated. GTX 10/16, Intel GPUs and older cards are UNSUPPORTED.

See the README compatibility matrix and `docs/18-nvidia-hardware-testing.md` / `docs/19-amd-hardware-testing.md` for
details and limits (no gameplay benchmarks; no guaranteed FPS gains).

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
- Hardware status: HARDWARE VERIFIED on Radeon RX 9070 with this installer (owner hardware test 2027-01-01).

## Optional Neural Rendering requirements (AMD)

- AMD neural-rendering profiles require **user-provided** Mochi 0.1.1 model weights (four `.bin` files). They are not
  included or downloaded by the app. Use Import Neural Model (`--import-weights <folder>`) or choose Install FSR Only.
- The app checks SHA-256 of all four files, stores them locally, excludes them from diagnostics and never uploads them.
- Frame Generation is OFF in every profile.

## Installation

1. Verify the downloaded EXE against `SHA256SUMS.txt` (for example
   `Get-FileHash .\KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe -Algorithm SHA256`).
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

## What changed since alpha.3

- AMD Radeon RX 9070 status upgraded to **HARDWARE VERIFIED with this installer** following the owner's successful
  hardware test of alpha.3 on 2027-01-01 (documented as an owner report; detailed logs pending archive).
- Documentation updated for the public repository, published Releases, GitHub Actions verification and the RX 9070
  result.
- CI maintenance: `global.json` pins .NET 10 SDK selection; `tools/publish.ps1` quotes MSBuild property arguments for
  PowerShell 7; manual release workflows renamed to `release-preparation.yml` and `publish-release-manual.yml`.
- Version bump only; no application logic changes since alpha.3. 171 non-GUI tests pass.

## Known issues

- The EXE is unsigned; SmartScreen can warn. Verify `SHA256SUMS.txt`.
- Other Radeon models (RX 6000/7000, other RX 9000) remain EXPERIMENTAL and untested by this project; RX 9070
  verification does not generalize to them.
- CLI output is English; the GUI is localized in English, Russian and French.
- The update check only reports/skips; it never downloads or applies updates automatically (by design).
- Mochi 0.1.1 does not reduce network size for NR Resolution below 100%; foveated NR is the lighter option.
- Gameplay benchmarks are not claimed; NVIDIA hardware evidence is from the main menu as documented.
- No Intel or GeForce GTX backend; NVIDIA DLSS 5 Neural Rendering is not supported.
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
Get-FileHash .\KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe -Algorithm SHA256
Get-Content .\SHA256SUMS.txt
```

Both values must match. The source revision is the tagged commit `v0.1.0-alpha.4`.
