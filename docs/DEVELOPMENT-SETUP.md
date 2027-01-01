# Development Setup

Everything needed to build and test KCD Neural Edition on a clean Windows PC. For players see the [README](../README.md).

## Requirements

| Tool | Version | Needed for | Notes |
|---|---|---|---|
| Windows | 10 x64 1903+ / Windows 11 x64 | everything | WPF, DXGI and the app itself are Windows-only |
| .NET SDK | **10.0 LTS** (10.0.405 used for alpha.3) | build, test, publish | <https://dotnet.microsoft.com/download/dotnet/10.0> — Visual Studio is not needed |
| Git | recent | clone, commits, pull requests | optional for building/testing an already-copied folder |
| PowerShell | 5.1 (built-in) or 7 | `tools/*.ps1` | scripts are Windows PowerShell 5.1 compatible and ASCII-only |
| Internet | — | first `dotnet restore` (NuGet packages), component downloads for real installs | automated tests themselves need no internet |

No administrator rights, game installation, discrete GPU or third-party reference folders are required to build the
project and run the 170 non-GUI tests. GUI (FlaUI) tests have extra prerequisites — see
[BUILDING-FROM-SOURCE.md](BUILDING-FROM-SOURCE.md#gui-tests).

## Install the .NET 10 SDK

Pick one of these:

```powershell
# Option A - winget (per-user or machine)
winget install --id Microsoft.DotNet.SDK.10 --accept-package-agreements --accept-source-agreements

# Option B - official install script into a local folder (no admin rights)
powershell -ExecutionPolicy Bypass -File dotnet-install.ps1 -Channel LTS -InstallDir D:\tools\dotnet
$env:DOTNET_ROOT = 'D:\tools\dotnet'
$env:PATH = "D:\tools\dotnet;$env:PATH"
```

`tools/common.ps1` (used by all scripts) looks for `dotnet` in this order: `DOTNET_ROOT`, `PATH`, a `tools\dotnet`
folder next to the repository, `%LOCALAPPDATA%\Microsoft\dotnet`, `C:\Program Files\dotnet`. Setting `DOTNET_ROOT` for
the current PowerShell session is enough when the SDK lives outside `PATH`.

## Get the source and verify the setup

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git
cd KCD-Neural-Edition

powershell -ExecutionPolicy Bypass -File tools\check-environment.ps1
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
```

`tools\start-here.ps1` checks PowerShell, the .NET SDK and Git, optionally prints GPU/game information, runs
`tools\verify-portability.ps1`, builds the solution and runs the automated tests. Useful switches:

| Command | What it does |
|---|---|
| `tools\start-here.cmd` | CMD wrapper for the same script |
| `tools\start-here.ps1 -SkipTests` | environment + build only |
| `tools\start-here.ps1 -Ui` | also launches the WPF application from the Release build |
| `tools\start-here.ps1 -PrepareHardwareTest` | publishes artifacts and verifies them (hardware test packs) |
| `tools\start-here.ps1 -Diagnostic` | runs `--diagnose --output artifacts\start-here-diagnostic.zip` if the built CLI exists |

## Repository layout

```text
KcdNeuralEdition.sln, Directory.Build.props, .editorconfig, .gitattributes, .gitignore
src/KcdNeuralEdition.Core            pure business logic, models, catalogs, INI, config generator, localization
src/KcdNeuralEdition.Diagnostics     log parsing, run analyzer, privacy sanitizer, diagnostic archive
src/KcdNeuralEdition.Infrastructure  DXGI/game detection, downloads, archives, installer engine, backups, hosting
src/KcdNeuralEdition.Cli             CLI parser/runner (hosted by the App EXE too)
src/KcdNeuralEdition.App             WPF MVVM GUI, themes, views, view models, resources
tests/KcdNeuralEdition.UnitTests        130 tests
tests/KcdNeuralEdition.IntegrationTests 33 tests
tests/KcdNeuralEdition.EndToEndTests    7 tests
tests/KcdNeuralEdition.UiTests          9 FlaUI GUI tests (optional prerequisites)
manifests/components.json            pinned components (URLs, SHA-256, extraction rules, licenses)
profiles/catalog.json                 built-in profiles NVIDIA-01..08, AMD-01..05
resources/localization/{en,ru,fr}.json
resources/icons/                     original generated icon
tools/                               build/test/publish/verify/start-here scripts
packaging/                           release notes and AMD/NVIDIA hardware test pack scripts
docs/                                public documentation, screenshots, branding
licenses/third-party/                external license texts
```

## Conventions

- C# 14 / .NET 10, nullable enabled, file-scoped namespaces, camelCase JSON, enum strings in JSON.
- Business logic never contains UI strings or Russian text (enforced by a unit test); GUI strings come from
  `resources/localization/*.json` via `{loc:Loc key}` or `LocalizationService`.
- New profiles/components are data changes in the JSON catalogs, validated by unit tests.
- Scripts: Windows PowerShell 5.1 compatible (no `??`, no ternary), ASCII only, `$ErrorActionPreference = 'Stop'`.
- Tests must not depend on the game, a GPU, the network, local reference folders or real user profile data; use
  `TestEnvironment` and the `KCDNE_*` test seams.
- Never commit personal paths, machine names, user profile paths, real logs, backups, reference installations,
  third-party binaries/archives, neural weights or secrets. `tools\verify-portability.ps1` checks source, scripts,
  catalogs, docs and the Git index.

## Hardware evidence is not part of the repository

Raw hardware evidence (per-run game logs, screenshots from a real game, installed component archives, baseline copies,
machine-specific reports) stays outside Git for privacy and licensing reasons. `docs/HARDWARE-TESTING.md` explains how
to reproduce hardware tests on an NVIDIA RTX PC or an AMD Radeon PC and how to report results without publishing private
data. Never commit private evidence into a branch to move it between computers — use the release artifacts and test
packs, or keep it in a local folder outside the repository.

## Troubleshooting

| Symptom | Fix |
|---|---|
| `dotnet: command not found` or script cannot find `dotnet` | Install .NET 10 SDK or set `DOTNET_ROOT`; run `tools\check-environment.ps1` |
| `dotnet restore` fails | Check internet/proxy; packages are SharpCompress 1.0.0, xunit 2.9.3, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.13.0, FlaUI.Core/UIA3 5.0.0 |
| GUI strings look wrong after editing JSON | JSON must stay UTF-8; tests `AllCultures_HaveIdenticalKeySets` and `AllLocalizationKeysUsedInXamlAndViewModels_ExistInResources` catch mistakes |
| `KCDNE_GPU_OVERRIDE` left set in an interactive shell | `Remove-Item Env:KCDNE_GPU_OVERRIDE` |
| PowerShell execution policy blocks scripts | Use `powershell -ExecutionPolicy Bypass -File tools\<script>.ps1` |
| Portability check fails on a doc | Remove local absolute paths/usernames; see `tools/verify-portability.ps1` patterns |
