# Changelog

All notable changes to KCD Neural Edition. Format loosely follows Keep a Changelog.

## [0.1.0-alpha.4] — 2027-01-01

Alpha release recording the hardware confirmation of the AMD backend on Radeon RX 9070. Application logic is unchanged
from alpha.3; version bump only. Published as the latest visible GitHub Release (alpha status, not a stable release).

### Changed

- **AMD Radeon RX 9070 — HARDWARE VERIFIED with this installer:** the owner confirmed on 2027-01-01 that the alpha.3
  installer works on physical RX 9070 hardware (owner report; detailed profile/driver logs pending archive). Other
  Radeon models remain EXPERIMENTAL.
- Documentation updated for the live public repository, published GitHub Releases, verified GitHub Actions and the
  RX 9070 result.
- CI fixes carried from the publication pass: `global.json` pins .NET 10 SDK selection; `tools/publish.ps1` quotes
  MSBuild property arguments for PowerShell 7; manual workflows renamed to `release-preparation.yml` and
  `publish-release-manual.yml`.
- Version metadata `0.1.0-alpha.4`; 171 non-GUI tests (Unit 131, Integration 33, EndToEnd 7) and 9 GUI tests pass.

## [0.1.0-alpha.3] — 2027-01-01

Public repository and release-preparation pass over alpha.2. The application code is unchanged from alpha.2; the
version bump reflects the new source revision, reworked public documentation and rebuilt release artifacts.

### Added

- Public GitHub repository structure: issue templates (bug report, feature request, compatibility report, installation
  problem), pull request template, `CODE_OF_CONDUCT.md`, Dependabot configuration, `.gitattributes`.
- Public guides: `docs/DEVELOPMENT-SETUP.md`, `docs/BUILDING-FROM-SOURCE.md`, `docs/HARDWARE-TESTING.md`,
  `docs/AMD-SETUP.md`, `docs/NVIDIA-SETUP.md` and `tools/start-here.ps1` / `tools/start-here.cmd`.
- Separate manual CI workflows: `release-preparation.yml` (release preparation, read-only, uploads artifacts) and
  `publish-release-manual.yml` (explicit, manually confirmed public Release publication, default pre-release for alpha).
- README (EN/RU/FR) rewritten for players with language switcher, honest compatibility matrix, setup, backup,
  troubleshooting and credits sections; original branding assets under `docs/branding/` and fresh screenshots
  without personal paths under `docs/screenshots/`.

### Changed

- `tools/verify-portability.ps1` now also scans documentation and verifies public structure and workflow guards.
- `tools/check-environment.ps1` treats Git, discrete GPU and game installation as optional information; only Windows
  x64 and .NET 10 SDK are required (so it works on GitHub-hosted runners).
- Release workflows no longer run on tag push and never publish automatically; internal AMD/NVIDIA hardware test packs
  are not part of the public Release assets.
- UI smoke test reads the expected version from `Directory.Build.props` instead of a hardcoded string.
- License audit re-checked live on 2027-01-01 (KCDDLSS 2.0.6 and AMDNR `v0.3.5.8-Final` exist upstream; pins unchanged).
- **NVIDIA DLSS runtime from NVIDIA directly:** `nvngx_dlss.dll` 310.9.1 is now a separate component
  (`nvidia-dlss-runtime`) downloaded by the user from NVIDIA's official GitHub release (`NVIDIA/DLSS` v310.9.1,
  `ngx_dlss_demo_windows.zip`) instead of being extracted from the KCDDLSS archive. The KCDDLSS archive is still
  downloaded only for its Unlicense/MIT files (`KCDDLSS.asi`, `version.dll`, licence texts). The resulting DLL is
  byte-identical (same SHA-256) to the one used in the RTX 3070 hardware runs.
- New unit test enforcing that every third-party component is `redistributable: false`, has a license, and that every
  download URL is an official GitHub release URL of the same upstream repository (171 non-GUI tests: 131 unit, 33
  integration, 7 End-to-End).

### Removed from the public tree

- Internal machine-specific reports and AI development notes (storage recovery audit, alpha.1 audit, alpha.2 plan and
  raw test results, reference audits, GUI/performance audits) and old screenshots containing a local user path. They
  are local evidence only and are not part of the public repository or history.

## [0.1.0-alpha.2] — 2026-12-29

Reliability, security and UX pass over alpha.1. Prepared for independent audit; not a public stable release.

### Fixed (audit findings)

- Rollback of a reconfigured install deleted the overwritten file (`KCDDLSS.ini`) instead of restoring the previous
  configuration; a verified rollback copy is now created and SHA-256 checked on restore.
- Real AMD official archives failed: Mochi required a file from the AMDNR base archive, and overlapping layered files
  crashed install planning; both fixed. Real archives (3,260 files) now install, verify and uninstall.
- Cancel buttons were never enabled and archive extraction blocked the UI thread; heavy work moved off UI thread,
  cancel works, close-during-operation asks to cancel, waits for rollback and closes.
- Custom profile overrides were not persisted in the manifest, so verify/repair/diagnostics used defaults; overrides are
  now stored and applied.
- Restore backup left a mixed state; it now removes the current integration first, then restores the verified snapshot.
- Stale `KCDDLSS.log` from before the current install was accepted as runtime evidence; logs older than the manifest
  are ignored with an explanatory `NotTested` result.
- Quick Install/Wizard/Profiles now preflight missing AMD Neural weights (Install FSR Only / Import / Cancel).
- Recovery mode: pending journals reported, rolled back on Dashboard start, `--recover` CLI; corrupt journal quarantined.
- Security: Windows reserved names/trailing dots, duplicate archive destinations, 24 GB expansion cap, junction/reparse
  checks in install/uninstall/restore, HTTPS redirect check, non-retry on HTTP 4xx with manual-import hint, stall timeout,
  complete `.part` recovery.
- Detection exclusions for backups/staging/fixtures/unpacked; KCD2 product-name check; validation via detected metadata.
- Localization: hardcoded UI strings moved to EN/RU/FR; AutomationIds added; accessible combo item names.
- Single version source (`KcdNeuralVersion` in Directory.Build.props) drives AppInfo/EXE metadata/scripts/artifacts.

### Added

- User profiles (create/duplicate/rename/delete/reset/export/import JSON with strict validation, change preview).
- Advanced custom options in the wizard (DLSS/FSR mode, preset, sharpness, neural placement, foveated).
- Opt-in update check (`--check-updates`, `--update-feed`, `--skip-update`, Settings; local/HTTPS feeds, channels,
  hardware compatibility, skip list; report-only, no automatic installs).
- CLI `--backup`, `--recover`, JSON status includes recovery/runtime timestamps.
- New tests: 170 non-GUI (130 unit, 33 integration, 7 E2E) and 9 FlaUI GUI tests (`tools/test-ui.ps1`).
- NVIDIA regression test pack (`packaging/nvidia-test`, `*-nvidia-test.zip`), AMD pack retained.
- Research, license, distribution, dependency and publication documentation.

### Hardware

- RTX 3070 (final alpha.2 installer): Quality, DLAA, Ultra Quality, Balanced, Performance, Ultra Performance,
  Custom CNN Quality (E) and Custom CNN DLAA (F) — each 1000 frames, 0 errors, diagnostics `RuntimeVerified` 8/8;
  uninstall/reinstall/repair/backup/stale-log checks re-run through the CLI.
- AMD RX 9070 physical re-test still pending; real archive software test passed (no GPU claim).
- NVIDIA Neural Rendering on RTX 3070 remains UNSUPPORTED after researching independent Ampere projects.

## [0.1.0-alpha.1] — 2026-12-29

First alpha: unified installer/manager for Kingdom Come: Deliverance with NVIDIA and AMD backends. Prepared for
independent audit; not a public stable release.

### Added — engine and libraries

- `KcdNeuralEdition.Core`: profile catalog (`profiles/catalog.json`, 13 profiles: NVIDIA-01…08, AMD-01…05), component
  manifest (`manifests/components.json` with real SHA-256/size, extraction rules, user-provided artifact), `IniDocument`
  (comment/order/duplicate/encoding-preserving INI editor), `VdfParser`, `ResolutionCalculator`, `HardwareSupport`,
  `ComponentResolver`, `CompatibilityAnalyzer`, `ProfileRecommender`, `ConfigGenerator`, `Hashing`, `PathSafety`,
  `LocalizationService` (EN/RU/FR).
- `KcdNeuralEdition.Diagnostics`: `KcddlssLogParser`, `AmdnrLogParser`, `RunAnalyzer` (Installed → Configured → Runtime
  Verified; fallback detection), `PrivacySanitizer`, `DiagnosticArchiveBuilder`.
- `KcdNeuralEdition.Infrastructure`: DXGI 1.1 GPU/display detection (vendor/device IDs, dedicated VRAM, driver version,
  D3D12 feature levels, multiple adapters), Steam/GOG/Epic/conventional/manual game detection with reference exclusion and
  full-structure validation, `ComponentStore` (cache, HTTPS with resume/retry/cancel, offline, local import),
  `ArchiveExtractor` (safe selective zip/7z extraction with per-file hash checks), `ConflictDetector` (ownership by
  SHA-256), `BackupService` (verified per-install backups, cross-machine/cross-vendor restore refusal),
  `InstallationService` (17-step transaction, journal, rollback, recovery, uninstall, repair, verify, diagnostics,
  export), `KcdNeuralEngine` composition root.
- `KcdNeuralEdition.Cli`: parser and runner for all commands listed in `--help` with documented exit codes.
- `KcdNeuralEdition.App`: WPF MVVM GUI — dark graphite theme with gold accents, original generated icon, PerMonitorV2 DPI,
  resizable 1080p–4K layout; Dashboard, Installation Wizard, Profiles, Components, Diagnostics, Backup & Restore,
  Settings, live technical log; CLI dispatch in the same EXE.

### Added — packaging, tests, docs, CI

- 116 xUnit tests: 85 unit, 25 integration (synthetic verified archives + fixture game folders, no network/game/GPU),
  6 end-to-end CLI (including the AMD RX 9070 mock regression).
- `tools/`: build, test, publish, verify-release, verify-portability, check-environment, generate-icon, capture-window,
  common.
- Release artifacts: single-file self-contained EXE, portable ZIP, AMD regression test pack, SBOM, `SHA256SUMS.txt`,
  `RELEASE-NOTES.md`.
- GitHub Actions: `build.yml`, `tests.yml`, `release-preparation.yml`.
- Documentation: README (EN/RU/FR), THIRD-PARTY-NOTICES, CONTRIBUTING, SECURITY, AGENTS, 00-START-HERE, PROJECT_STATE,
  technical docs `docs/01…23`, license audit, distribution policy, dependencies.

### Verified on real hardware (GeForce RTX 3070, 8 GB, 1920×1080@60)

- Clean install via published EXE: KCDDLSS 2.0.5 downloaded from the official release, SHA-256 verified, 6 files placed,
  static verification OK, no FrameGeneration folder.
- Real game runs: DLSS Quality, DLAA, Ultra Quality, Balanced, Performance, Ultra Performance and CNN presets; runtime
  diagnostics reported *Runtime Verified* for every installable profile.
- Live lifecycle: uninstall removed exactly the added files (original exe + WHGame.dll intact and verified), clean
  reinstall, final real game run 1280×720→1920×1080 Quality/Transformer 1000 frames 0 errors → RuntimeVerified;
  sanitized diagnostic ZIP exported.
- NVIDIA DLSS 5 Neural Rendering research: UNSUPPORTED on RTX 3070 (official support: GeForce RTX 50 only); profile
  `nvidia-nr-experimental` is not installable.

### Not performed / pending

- AMD RX 9070 physical regression test with this installer (status *Awaiting AMD Regression Testing*).
- Automated GUI wizard click-through and automated in-game menu-row toggling (covered later by alpha.2 UI tests).
- Code signing, gameplay benchmarks.
