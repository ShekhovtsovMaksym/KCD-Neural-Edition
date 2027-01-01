# Building From Source

This page covers restoring, building, testing, publishing and verifying KCD Neural Edition from a clean clone.

## Prerequisites

- Windows x64, .NET 10 SDK (see [DEVELOPMENT-SETUP.md](DEVELOPMENT-SETUP.md)).
- PowerShell 5.1+ (built-in).
- No Visual Studio, no admin rights, no game, no GPU and no reference folders for build and non-GUI tests.

## Quick path

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git
cd KCD-Neural-Edition
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
```

Or step by step:

```powershell
powershell -ExecutionPolicy Bypass -File tools\check-environment.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
```

Scripts locate `dotnet` automatically (`DOTNET_ROOT`, `PATH`, `..\tools\dotnet`, `%LOCALAPPDATA%\Microsoft\dotnet`,
`C:\Program Files\dotnet`).

## Scripts

| Script | Purpose |
|---|---|
| `tools\start-here.ps1` | environment check + portability + build + tests + next steps; optional `-Ui`, `-PrepareHardwareTest`, `-Diagnostic` |
| `tools\check-environment.ps1` | read-only environment report (Windows, PowerShell, .NET 10 SDK, optional Git/GPU/game, disk space) |
| `tools\build.ps1` | `dotnet restore` + `dotnet build -c Release` of `KcdNeuralEdition.sln` |
| `tools\test.ps1` | runs Unit + Integration + EndToEnd projects; writes TRX files and `artifacts\test-results\summary.json`; non-zero exit on failure |
| `tools\test-ui.ps1` | runs the 9 FlaUI GUI tests (see below) |
| `tools\publish.ps1` | runs tests (unless `-SkipTests`), publishes the single-file self-contained EXE and assembles all artifacts, SBOM and `SHA256SUMS.txt` |
| `tools\verify-release.ps1` | validates artifacts: presence, SHA-256, ZIP contents/whitelists, no forbidden names/personal paths, SBOM, EXE metadata |
| `tools\verify-portability.ps1` | scans source, tools, packaging, catalogs, workflows, docs and the Git index for personal data/secrets/binaries; checks required public structure and workflow guards |
| `tools\generate-icon.ps1` | regenerates the original application icon from drawing code |
| `tools\capture-window.ps1` | captures a top-level application window to PNG (helper for documentation screenshots) |

## Automated test suites

| Suite | Tests | Requirements |
|---|---|---|
| `KcdNeuralEdition.UnitTests` | 131 | none |
| `KcdNeuralEdition.IntegrationTests` | 33 | none (synthetic verified archives and fixture game folders in `%TEMP%`) |
| `KcdNeuralEdition.EndToEndTests` | 7 | none (runs the built CLI against isolated fixture folders) |
| **Non-GUI total** | **171** | no game, GPU or internet |
| `KcdNeuralEdition.UiTests` (FlaUI) | 9 | Windows desktop session + real game binaries + cached archive (optional, skip gracefully when absent) |

Tests never touch the real game folder or the real `%LOCALAPPDATA%` application data. Data is isolated via
`KCDNE_DATA_DIR`, `KCDNE_STEAM_ROOT`, `KCDNE_GPU_OVERRIDE`, `KCDNE_DISPLAY_OVERRIDE`, `KCDNE_OFFLINE`.

### GUI tests

`tools\test-ui.ps1` drives the real EXE/process through UI Automation. Prerequisites:

1. An interactive Windows desktop session (not a service/headless session).
2. A built or published application EXE (the script picks the versioned artifact from `artifacts\` if present, else
   the Release build output; override with `-ExePath` or `KCDNE_UI_EXE`).
3. The real Kingdom Come: Deliverance 1.9.8 `KingdomCome.exe` and `WHGame.dll` installed on the machine. They are
   copied into an isolated temporary fixture; the real game folder is never modified. Without them the tests return
   early (skipped).
4. Two cached official component archives:
   - `KCDDLSS-2.0.5.7z` at
     `%LOCALAPPDATA%\KCD-Neural-Edition\cache\components\kcddlss-nvidia\KCDDLSS-2.0.5.7z`
     (override with `KCDNE_UI_CACHE_ARCHIVE`);
   - `ngx_dlss_demo_windows-310.9.1.zip` from NVIDIA's official `NVIDIA/DLSS` v310.9.1 release at
     `%LOCALAPPDATA%\KCD-Neural-Edition\cache\components\nvidia-dlss-runtime\ngx_dlss_demo_windows-310.9.1.zip`
     (override with `KCDNE_UI_DLSS_SDK_ARCHIVE`).

   Without both archives the tests return early (skipped). The archives are downloaded from the official upstream
   releases listed in `manifests/components.json` (for example via one dry-run/real install on the same PC).

Never copy the real game binaries, the real archives, fixture folders or UI test output into Git.

## Publish

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1              # tests + publish + packs
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -SkipTests
```

`dotnet publish` parameters for `KcdNeuralEdition.App`: `-c Release -r win-x64 --self-contained true
-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
-p:DebugType=none -p:DebugSymbols=false -p:PublishReadyToRun=false -p:SatelliteResourceLanguages=en` (see the script
for the exact command). The EXE is a console-subsystem binary hosting both CLI and GUI: `KcdNeuralEdition.exe --detect`
works synchronously; with no arguments it hides the console and opens WPF.

Artifacts in `artifacts/` (git-ignored):

| Artifact | Content | Public Release asset? |
|---|---|---|
| `KCD-Neural-Edition-v<version>-win-x64.exe` | Single-file self-contained application (GUI + CLI) | Yes |
| `KCD-Neural-Edition-v<version>-portable.zip` | EXE, `portable.flag`, README×3, CHANGELOG, LICENSE, notices, third-party license texts | Yes |
| `KCD-Neural-Edition-v<version>-sbom.json` | Software bill of materials | Yes |
| `SHA256SUMS.txt` | SHA-256 of all built artifacts | Yes |
| `RELEASE-NOTES.md` | Copy of `packaging/RELEASE-NOTES.md` | Yes |
| `KCD-Neural-Edition-v<version>-amd-test.zip` | Internal AMD hardware regression test pack | No (CI artifact only) |
| `KCD-Neural-Edition-v<version>-nvidia-test.zip` | Internal NVIDIA hardware regression test pack | No (CI artifact only) |

All artifacts are git-ignored. Public artifacts never contain third-party binaries, weights, game files, saves, logs
or reference installations; `verify-release.ps1` enforces this.

## Versioning

The single source of truth is `KcdNeuralVersion` in `Directory.Build.props` (currently `0.1.0-alpha.4`). It drives
`AppInfo.Version`, assembly/EXE metadata, artifact names, SBOM, scripts and tests. To prepare a release:

1. Change `KcdNeuralVersion` only.
2. Update `packaging/RELEASE-NOTES.md` (must mention the new version — `publish.ps1` refuses otherwise),
   `CHANGELOG.md`, READMEs/status docs where the current version is stated.
3. Run `tools\test.ps1`, `tools\publish.ps1`, `tools\verify-release.ps1`, `tools\verify-portability.ps1`.
4. Commit, tag `v<version>`, push the branch and tag.
5. Start the **release-preparation** workflow manually (read-only) to verify on CI; it uploads artifacts only.
6. A maintainer decides whether to publish. Only then start **publish-release** manually with the existing tag and the
   `PUBLISH` confirmation. Alpha/beta/rc versions are normally pre-releases (owner may publish an alpha as Latest for visibility); only EXE, portable ZIP, SBOM,
   `SHA256SUMS.txt` and `RELEASE-NOTES.md` are attached. No workflow publishes automatically on push or tag.

## Clean-clone verification

Before a public release, verify from a fresh clone in a separate directory:

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git clean-check
cd clean-check
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -SkipTests
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
```

Single-file bundles are not guaranteed to be byte-identical between different build paths/machines (compression and
bundle headers can embed path data), so compare behavior and metadata, not only hashes across machines. The published
Release hashes are recorded in `SHA256SUMS.txt`.

## Reproducibility notes

- `Directory.Build.props`: deterministic builds, pinned version, neutral language `en`.
- Package versions are pinned in the project files. Runtime dependency: SharpCompress 1.0.0. Test-only: xunit 2.9.3,
  xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.13.0, FlaUI.Core/UIA3 5.0.0.
- Component archives are pinned by version + SHA-256 in `manifests/components.json`.

## Code signing

The EXE is unsigned; signing is not faked or simulated. To sign later, provide a real certificate through CI secrets
and add a signing step between publish and `verify-release.ps1`. Never commit certificates or passwords.
