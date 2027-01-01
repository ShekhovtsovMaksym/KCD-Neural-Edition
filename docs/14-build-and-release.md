# 14. Build and Release

## Prerequisites

- Windows x64, .NET **10** SDK (LTS; alpha.3 built with 10.0.405), Git (any recent version).
- No Visual Studio, no admin rights, no game installation required for build or non-GUI tests.

## Scripts

| Script | Purpose |
|---|---|
| `tools/start-here.ps1` (+ `.cmd` wrapper) | one-command environment check, portability check, build, tests and next steps |
| `tools/build.ps1` | `dotnet restore` + `dotnet build -c Release` of `KcdNeuralEdition.sln` |
| `tools/test.ps1` | Unit + Integration + EndToEnd with TRX + `artifacts/test-results/summary.json`; non-zero on failure |
| `tools/test-ui.ps1` | 9 FlaUI GUI tests against the real EXE/process (optional prerequisites) |
| `tools/publish.ps1` | publishes the single-file self-contained EXE and assembles artifacts, SBOM, SHA256SUMS.txt |
| `tools/verify-release.ps1` | checks artifacts, hashes, ZIP contents, SBOM, EXE metadata |
| `tools/verify-portability.ps1` | scans source/docs/workflows/index for personal data/secrets/binaries and checks workflow guards |
| `tools/check-environment.ps1` | read-only environment report; required: Windows x64 + PowerShell 5.1+ + .NET 10 SDK; optional: Git/GPU/game |
| `tools/generate-icon.ps1` | regenerates the original application icon from drawing code |
| `tools/capture-window.ps1` | captures an application window to PNG for documentation screenshots |

Scripts locate `dotnet` via `DOTNET_ROOT`, `PATH`, `..\tools\dotnet\dotnet.exe`, `%LOCALAPPDATA%\Microsoft\dotnet` or
`C:\Program Files\dotnet`.

## Publishing details

```powershell
powershell -ExecutionPolicy Bypass -File tools\publish.ps1          # runs tests first
powershell -ExecutionPolicy Bypass -File tools\publish.ps1 -SkipTests
```

`dotnet publish` parameters for `KcdNeuralEdition.App`: `-c Release -r win-x64 --self-contained true
-p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableCompressionInSingleFile=true
-p:DebugType=none -p:DebugSymbols=false -p:PublishReadyToRun=false -p:SatelliteResourceLanguages=en`.

The EXE is a console-subsystem binary that hosts both CLI and GUI: `KcdNeuralEdition.exe --detect` works synchronously
in cmd/PowerShell/CI; with no arguments it hides the console and opens WPF. No obfuscation or packer is used.

### Artifacts (in `artifacts/`, git-ignored)

| Artifact | Content | Public Release asset |
|---|---|---|
| `KCD-Neural-Edition-v<version>-win-x64.exe` | Single-file self-contained application (GUI + CLI, ~60 MB) | Yes |
| `KCD-Neural-Edition-v<version>-portable.zip` | `KcdNeuralEdition.exe`, `portable.flag`, README×3, CHANGELOG, LICENSE, THIRD-PARTY-NOTICES.md, `licenses/` | Yes |
| `KCD-Neural-Edition-v<version>-sbom.json` | App SBOM: bundled dependencies and external components | Yes |
| `SHA256SUMS.txt` | SHA-256 of every built artifact + release notes | Yes |
| `RELEASE-NOTES.md` | Copy of `packaging/RELEASE-NOTES.md` | Yes |
| `KCD-Neural-Edition-v<version>-amd-test.zip` | Internal AMD hardware regression test pack | No (CI artifact only) |
| `KCD-Neural-Edition-v<version>-nvidia-test.zip` | Internal NVIDIA hardware regression test pack | No (CI artifact only) |

All artifacts are git-ignored. Public artifacts never contain third-party binaries, weights, game files, saves, logs or
reference installations; `verify-release.ps1` enforces this.

## GitHub Actions

| Workflow | Trigger | Permissions | What it does |
|---|---|---|---|
| `build.yml` | push/PR to `main`, manual | `contents: read` | environment check, portability check, restore, Release build with `-warnaserror` |
| `tests.yml` | push/PR to `main`, manual | `contents: read` | restore, `tools/test.ps1` (171 non-GUI tests), uploads TRX and NuGet inventory |
| `release-preparation.yml` | **manual only** (`workflow_dispatch`) | `contents: read` | portability, tests, publish, verify-release; uploads public candidate files and internal test packs as workflow artifacts; never creates a Release |
| `publish-release-manual.yml` | **manual only** with required `tag` and `PUBLISH` confirmation | `contents: write` (publish job only) | checks tag == `v<KcdNeuralVersion>`, verifies portability/tests/publish/verify, then `gh release create` with EXE, portable ZIP, SBOM, SHA256SUMS.txt, RELEASE-NOTES.md; alpha/beta/rc marked `--prerelease` |

- No secrets are stored; the only token is the automatic `GITHUB_TOKEN` scoped to the publish job.
- Pull requests never receive write permissions or release access.
- Hardware and GUI tests are not run on hosted runners (no discrete GPU, no game, no desktop session); they are documented
  in [HARDWARE-TESTING.md](HARDWARE-TESTING.md).
- Public binary Release publication requires the owner's explicit decision; source publication itself is public.

## Version single source

`Directory.Build.props` → `KcdNeuralVersion` (currently `0.1.0-alpha.3`) generates `AppInfo.Version/ReleaseTag`; EXE
metadata, artifact names, SBOM, scripts and tests read it. Do not hardcode versions elsewhere.

## Code signing (future)

The EXE is unsigned. Signing is not faked or simulated. To enable it later, provide a real certificate through CI secrets
and add a `signtool sign /fd SHA256 /tr <timestamp-url> /td SHA256` step between publish and `verify-release.ps1`; never
commit certificates or passwords.

## Reproducibility

- `Directory.Build.props`: deterministic builds, pinned version, neutral language `en`.
- Package versions are pinned in the project files (`SharpCompress 1.0.0`, xunit 2.9.3, xunit.runner.visualstudio
  3.1.5, Microsoft.NET.Test.Sdk 18.13.0, FlaUI 5.0.0).
- Component archives are pinned by version + SHA-256 in `manifests/components.json`.
- Single-file bundles may embed build-path metadata; behavior and metadata are verified, not cross-machine byte equality.
