# AGENTS.md — working agreement for developers and AI agents

Read this first, then `00-START-HERE.md`, `PROJECT_STATE.md`, `NEXT-AGENT-START-HERE.md` and the relevant `docs/`
pages. The repository is self-describing; previous chat history is not required.

## Project purpose

KCD Neural Edition is a free, MIT-licensed Windows installer/manager (WPF GUI + CLI, .NET 10) for **Kingdom Come:
Deliverance (2018, Steam 1.9.8, DX11)**:

- **NVIDIA GeForce RTX 20+**: native DLSS Super Resolution / DLAA via KCDDLSS 2.0.5 (hardware verified on RTX 3070).
- **AMD Radeon RDNA 2+**: AMDNR 0.3.5.8.32 + Mochi 0.1.1 + FSR 4.1.2 (hardware verified on Radeon RX 9070 with the
  alpha.3 installer by owner test 2027-01-01, detailed logs pending archive; software tested with real archives).
- Frame Generation is **always OFF**. No third-party binaries or model weights are bundled.

## Repository layout

```text
Directory.Build.props                 single version source: KcdNeuralVersion (also generates AppInfo.Version)
src/KcdNeuralEdition.Core             pure logic, models, catalogs, INI, config generator, localization, user profiles
src/KcdNeuralEdition.Diagnostics      log parsers, RunAnalyzer (stale-log aware), sanitizer, diagnostic ZIP
src/KcdNeuralEdition.Infrastructure   DXGI/game detection, downloads, archives, installer/backup/recovery, update check
src/KcdNeuralEdition.Cli              CLI parser/runner (also hosted by the App EXE)
src/KcdNeuralEdition.App              WPF MVVM GUI, EN/RU/FR resources, automation ids
tests/Unit (130) | Integration (33) | EndToEnd (7) | UiTests (9, FlaUI; tests/KcdNeuralEdition.UiTests)
manifests/components.json             components (versions, official URLs, SHA-256, extraction rules)
profiles/catalog.json                 profiles (NVIDIA-01..08, AMD-01..05)
resources/localization/{en,ru,fr}.json
tools/*.ps1                           start-here/build/test/test-ui/publish/verify-release/verify-portability/environment/icon/capture
packaging/                            release notes, AMD/NVIDIA hardware test packs
docs/                                 public technical docs, guides, audits, research, screenshots, branding
.github/                              workflows (build, tests, release preparation, explicit publish), templates, dependabot
```

## Non-negotiable rules

1. **Data over code**: new profiles/components are edits to JSON catalogs, validated at load and by tests.
2. **Backend isolation**: NVIDIA profiles never set `NgxDll`/AMDNR; AMD profiles use `AMDNR\OptiScaler.dll` and never
   ship `nvngx` files. Switching backends removes the previous backend first.
3. **Frame Generation OFF**: rejected by validators/config generator/analyzer; `FrameGeneration` folder never extracted.
4. **No UI strings in business logic**; GUI strings live in `resources/localization/*.json`; key sets must match across
   EN/RU/FR (tests enforce). Do not hardcode version numbers: use `AppInfo.Version` or `KcdNeuralVersion`.
5. **Never overwrite unknown files**; conflicts by SHA-256 ownership; known components need adoption; backups verified;
   rollback copies are created before overwriting own installed files; reparse points (junctions/symlinks) are refused.
6. **Transactions only**: journal → apply → verify → manifest; rollback on error/cancel; `RecoverJournal` / `--recover` /
   Dashboard recovery. Restore snapshot first removes the integration, then applies the verified backup.
7. **Honest verification**: Installed → Configured → Runtime Verified. Only fresh game logs written after the current
   manifest `UpdatedUtc` count; stale logs are ignored. Custom overrides are stored in `InstallManifest` and applied by
   verify/repair/analysis.
8. **No shadow updates**: component downloads only from pinned official HTTPS URLs with SHA-256; 4xx are not retried and
   point to local import; update check is opt-in (user feed, no live URL shipped), report/skip only, never auto-installs.
9. **Licensing isolation**: no third-party binaries/models/game files/GPL code in the repo or artifacts; see
   `docs/LICENSE-AUDIT.md` and `docs/DISTRIBUTION-POLICY.md`.
10. **PowerShell scripts**: Windows PowerShell 5.1 compatible, ASCII only, `$ErrorActionPreference='Stop'`; use
    `tools/common.ps1` `Invoke-Dotnet`. WPF pitfall: bind read-only properties with `Mode=OneWay`.
11. **Public repository hygiene**: never commit personal paths, machine names, local logs, screenshots with a user
    profile path, backups, reference installations, neural weights or game files. `tools/verify-portability.ps1`
    enforces this; keep it passing. Hardware evidence that cannot be shared stays outside Git.

## Build and test

```powershell
tools\start-here.ps1      # environment check + portability + build + tests + next steps
tools\build.ps1
tools\test.ps1            # 171 non-GUI tests (no game/GPU/internet), TRX + artifacts/test-results/summary.json
tools\test-ui.ps1         # 9 FlaUI tests; needs desktop, built/published EXE, real 1.9.8 game binaries (fixture copy),
                          # cached KCDDLSS-2.0.5.7z + NVIDIA DLSS SDK ngx_dlss_demo_windows-310.9.1.zip (KCDNE_UI_CACHE_ARCHIVE / KCDNE_UI_DLSS_SDK_ARCHIVE override)
tools\publish.ps1         # tests + single-file EXE + portable + AMD pack + NVIDIA pack + SBOM + SHA256SUMS
tools\verify-release.ps1  # forbidden contents, checksums, SBOM, EXE ProductVersion == KcdNeuralVersion
tools\verify-portability.ps1
tools\check-environment.ps1
```

- Tests never touch the real game or real `%LOCALAPPDATA%` data. UI tests use `KCDNE_DATA_DIR` / `KCDNE_STEAM_ROOT` /
  `KCDNE_GPU_OVERRIDE` seams and an isolated fixture Steam library; they skip prerequisites gracefully on machines
  without the archive/game binaries.
- New NuGet packages require strong reason and license check. Current runtime: SharpCompress 1.0.0. Test-only: xunit,
  runner, Test.Sdk, FlaUI.Core/UIA3 5.0.0.
- Release artifacts are git-ignored; never commit `artifacts/`, `bin/`, `obj/`.

## Workflows

- `build.yml`, `tests.yml`: push/PR to `main` — build with warnings as errors + portability check, and all 171 non-GUI
  tests. Hardware/GUI tests are never run on GitHub-hosted runners.
- `release-preparation.yml`: **manual only** (`workflow_dispatch`), read-only permissions; builds, tests, publishes and verifies
  artifacts, uploads public candidates and internal test packs as workflow artifacts. It never creates a Release.
- `publish-release-manual.yml`: **manual only** with explicit `PUBLISH` confirmation; publishes only EXE, portable ZIP, SBOM,
  SHA256SUMS.txt and RELEASE-NOTES.md (pre-release flag for alpha/beta/rc unless the owner explicitly publishes an alpha as Latest for visibility). Test packs are not attached publicly.
- Do not add tag/push triggers that publish a Release automatically. Do not publish a public binary Release without the
  owner's explicit decision.

## Hardware evidence that is not in Git

Local reference installations and raw hardware evidence (old game copies, downloaded component archives, per-run logs
and screenshots, machine-specific audit reports) are **not** part of the public repository. Do not commit them.
`docs/HARDWARE-TESTING.md` explains how to reproduce tests on an RTX 3070-class NVIDIA PC or an RX 9070-class AMD PC
using the isolated fixture approach and the hardware test packs. Public status claims must match `PROJECT_STATE.md`
and the compatibility matrix in the READMEs.

## Forbidden to publish / commit

Game executables/DLLs/resources/saves, reference folders, backups, user logs, personal absolute paths, machine names,
secrets, neural weights (`*.bin`), `nvngx_dlss*.dll`, `nvngx_dlssnr.dll`, KCDDLSS/AMDNR/OptiScaler/FidelityFX/XeSS
binaries or archives. `.gitignore`, `verify-portability.ps1`, `verify-release.ps1` enforce this.

## Current snapshot

- Version `0.1.0-alpha.4`; 171 non-GUI + 9 GUI tests pass locally; alpha.4 artifacts built and verified locally; public
  repository published, GitHub Actions green, Release `v0.1.0-alpha.4` published as Latest (alpha status).
- Hardware status is recorded honestly in `PROJECT_STATE.md` and `docs/HARDWARE-TESTING.md`. Update these documents
  when new hardware evidence is collected; never promote a status without evidence.
