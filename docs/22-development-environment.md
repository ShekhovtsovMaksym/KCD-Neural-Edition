# 22. Development Environment on a Clean Windows Computer

> Concise reference. Step-by-step guide: [DEVELOPMENT-SETUP.md](DEVELOPMENT-SETUP.md). Build/test/publish commands:
> [BUILDING-FROM-SOURCE.md](BUILDING-FROM-SOURCE.md).

## Requirements

| Tool | Version | Required for | Notes |
|---|---|---|---|
| Windows | 10 x64 1903+ / Windows 11 x64 | everything | WPF, DXGI and the app itself are Windows-only |
| .NET SDK | **10.0 LTS** (built with 10.0.405) | build, test, publish | <https://dotnet.microsoft.com/download/dotnet/10.0> — no Visual Studio needed |
| Git | recent (2.40+) | clone, commits, pull requests | optional for building/testing |
| PowerShell | 5.1 (built-in) or 7 | `tools/*.ps1` | scripts are 5.1-compatible, ASCII-only |
| Internet | — | first `dotnet restore`, component downloads for real installs | automated tests need no internet |
| GPU / game | — | only for hardware tests and GUI tests | non-GUI tests run without them |

No admin rights are needed if the .NET SDK is installed per-user or extracted to a folder (`dotnet-install.ps1 -Channel LTS
-InstallDir <folder>` and `DOTNET_ROOT=<folder>`). Scripts find `dotnet` automatically in `DOTNET_ROOT`, `PATH`,
`..\tools\dotnet`, `%LOCALAPPDATA%\Microsoft\dotnet` or `C:\Program Files\dotnet`.

## Bootstrap from zero (PowerShell)

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git
cd KCD-Neural-Edition
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1      # environment + build + tests
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
```

## Running the app from source

```powershell
dotnet run --project src\KcdNeuralEdition.App -- --detect
dotnet run --project src\KcdNeuralEdition.App              # GUI
dotnet run --project src\KcdNeuralEdition.Cli -- --list-profiles
```

## Conventions

- C# 14 / .NET 10, nullable enabled, file-scoped namespaces, camelCase JSON, enum strings in JSON.
- Business logic never contains UI strings or Russian text (enforced by a unit test); GUI strings come from
  `resources/localization/*.json` via `{loc:Loc key}` or `LocalizationService`.
- New profiles/components are data changes in the JSON catalogs, validated by unit tests.
- Scripts: Windows PowerShell 5.1 compatible (no `??`, no ternary), ASCII only, `$ErrorActionPreference = 'Stop'`.
- Tests must not depend on local reference folders, the game, a GPU or the network; use `TestEnvironment` and `KCDNE_*`.

## Troubleshooting the dev environment

| Symptom | Fix |
|---|---|
| `dotnet: command not found` | Install .NET 10 SDK or set `DOTNET_ROOT`; run `tools\check-environment.ps1` |
| Scripts cannot find dotnet | same; `tools\common.ps1` also looks for `..\tools\dotnet\dotnet.exe` |
| NuGet restore fails | check internet/proxy; packages are SharpCompress 1.0.0, xunit 2.9.3, xunit.runner.visualstudio 3.1.5, Microsoft.NET.Test.Sdk 18.13.0, FlaUI.Core/UIA3 5.0.0 |
| GUI strings look wrong after editing JSON | JSON must stay UTF-8; localization key tests catch mistakes |
| `KCDNE_GPU_OVERRIDE` left set | `Remove-Item Env:KCDNE_GPU_OVERRIDE` |
| GUI tests silently pass/skip | They return early when real 1.9.8 binaries or the cached KCDDLSS archive are missing; see [BUILDING-FROM-SOURCE.md](BUILDING-FROM-SOURCE.md#gui-tests) |
