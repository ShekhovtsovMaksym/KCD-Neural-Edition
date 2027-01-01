# 13. Testing

One command runs everything: `powershell -ExecutionPolicy Bypass -File tools\test.ps1` (Release). It builds the solution
and runs three xUnit projects, writes TRX files and `artifacts/test-results/summary.json`, prints a pass/fail summary and
exits non-zero on any failure. Tests never need an installed game, a GPU, the internet or any reference folder.

## Result of the last run (alpha.3, local)

| Suite | Tests | Passed | Failed |
|---|---|---|---|
| `KcdNeuralEdition.UnitTests` | 131 | 131 | 0 |
| `KcdNeuralEdition.IntegrationTests` | 33 | 33 | 0 |
| `KcdNeuralEdition.EndToEndTests` | 7 | 7 | 0 |
| **Non-GUI total** | **171** | **171** | **0** |
| `KcdNeuralEdition.UiTests` (FlaUI, when prerequisites exist) | 9 | 9 | 0 |

The same suites run on GitHub Actions `windows-latest` (`tests.yml`). The 9 GUI tests are never run on hosted runners.

## Coverage matrix (requirement → tests)

| Required area | Where |
|---|---|
| Game detection, Steam VDF parsing, paths with spaces/Cyrillic/French, different drive letters | `DetectionTests`; `InstallationFlowTests.PathsWithSpacesCyrillicAndFrenchCharacters_Work` (theory ×3) |
| GPU detection, selection, multiple GPU scenarios, integrated graphics, vendor/device ID mapping | `HardwareAndProfilesTests.MultipleGpuSelection_PrefersDiscreteAdapter`, `GpuOverrideParsing_SupportsSeveralAdapters`, `Capabilities_AreDerivedFromVendorIdAndGeneration`, `ProfileCompatibility_Matrix`; real DXGI exercised by `--detect` on hardware |
| Version parsing | `FriendlyDriverVersion_ConvertsNvidiaScheme`, `Vdf_ParsesAppManifest`, `ManifestAndConfigTests.ResolutionCalculator…` |
| Dependency resolution | `ComponentResolver_ResolvesDependenciesAndBackendIsolation` |
| Profile compatibility, AMD/NVIDIA selection, configuration isolation | `ProfileCompatibility_Matrix`, `Recommender_ChoosesByGpuAndDisplay`, `CompatibilityAnalyzer_BlocksMismatchesAndKeepsBackendsIsolated`, `ComponentResolver…`, `BackendSwitch_RemovesPreviousBackend_NoConfigurationMixing`, `VerifyAsync` backend checks |
| INI parsing/modification, comments, duplicate keys, encoding | `IniDocumentTests` (8 tests: comments/order, duplicates, append section/key, remove, UTF-8 BOM/UTF-16/CRLF, Latin-1 fallback, case-insensitivity) |
| Manifest validation, real SHA-256 | `EmbeddedComponentManifest_IsValidAndHasRealChecksums`, `ComponentManifest_RejectsInvalidDefinitions` (4 invalid cases), `ProfileCatalog_RejectsPolicyViolations`, `Hashing_*` |
| SHA-256 verification, archive extraction, zip-slip | `ArchiveExtractorTests` (6 tests: selective extraction + hashes, prefix mapping, wrong hash, missing entry/required file, unsafe names rejected, plan-only) |
| Installation planning, dry-run, idempotency, profile switching, custom settings | `DryRun_MakesNoChanges`, `NvidiaInstall_CleanGame_…`, `ReapplySameProfile_IsIdempotent`, `SwitchProfile_UpdatesOnlyConfig_AndPreservesBackups` |
| Transaction rollback, interrupted install, crash journal, cancellation | `ApplyFailure_RollsBackEverything`, `InterruptedTransaction_IsRecoveredFromJournal`, `CancelledInstall_RollsBackAndReportsCancelled` |
| Backup integrity, restore, cross-machine protection | `AdoptExistingKnownComponents_…`, `Uninstall_RemovesOnlyOwnFiles_…`, `BackupCrossMachineRestore_IsRefused` |
| Uninstall, repair | `Uninstall_RemovesOnlyOwnFiles_RestoresPreExistingConfig_KeepsUserModifiedFiles`, `Repair_RestoresTamperedFiles_AndVerifyDetectsTampering` |
| Conflict detection | `ExistingUnknownProxyDll_BlocksInstall_WithoutChanges`, `ExistingUnknownKcddlssOrVersionBlocks_ButOtherAsiPluginIsNonBlocking` |
| Diagnostics parsing, run analyzer, fallback detection | `DiagnosticsTests` (NVIDIA Quality/UQ/DLAA/CNN logs, forced NgxDll fallback, AMDNR quality/foveated/after/fsr-only, no log) |
| Privacy sanitization | `PrivacySanitizer_RemovesPersonalData`, `DiagnosticArchiveBuilder_SanitizesTextAndRejectsUnexpectedBinaries`, `DiagnosticsAndExport_AfterSyntheticLog_AreRuntimeVerifiedAndSanitized` (scans every ZIP entry for leaks) |
| Localization | `AllCultures_HaveIdenticalKeySets`, `CultureNormalization_FallsBackToEnglish`, `AllLocalizationKeysUsedInXamlAndViewModels_ExistInResources`, `BusinessLogicProjects_DoNotContainUserFacingRussianStrings` |
| CLI | `CliParser_*`, `HelpText_*`, EndToEnd `Cli_*` (help/version, JSON schema, exit codes for invalid args/import errors, hardware JSON with GPU override, language switching, AMD RX 9070 mock selecting the AMD backend while isolating NVIDIA profiles) |
| AMD config identity with reference | `AMDProfiles_CarryAllReferenceManagedSettings`, `AmdnrSettings_MapDottedKeysToSections`, `AmdBackend_FsrOnly_And_NeuralQuality_WithUserWeights_MatchReferenceConfig` |
| Portability (no personal paths, no binaries in repo, no forbidden git files) | `tools/verify-portability.ps1` |

## Negative scenarios required by the specification

| Scenario | How it is covered |
|---|---|
| No internet | `OfflineMode_FailsWithoutCache_AndSucceedsWithVerifiedCache`; `DownloadFailure` retries |
| Missing component | download failure returns `ComponentError(8)`; missing required archive entry throws |
| Corrupt archive | `CorruptDownload_IsRejected_AndTemporaryFailureRetries` (wrong content → integrity error, cache empty) |
| Checksum mismatch | `ExtractSelected_WrongHash_ThrowsAndDeletesFile`, `CorruptDownload…`, `ComponentStore_LocalImport_ValidatesHash` |
| Missing neural model / wrong model version | `AmdBackend_…`: without weights → clear error and previous FSR-only install untouched; wrong bytes in all 4 files → `ComponentError(8)` naming SHA-256 mismatch; partial folder covered by the same staging function (missing list) |
| Insufficient free space | code path `GetAvailableFreeSpace` checks; simulated implicitly on drives with < 64 MB (not run destructively; no dedicated unit test — noted in `17-known-issues.md`) |
| Locked file | `ApplyFailure_RollsBackEverything` (directory at destination path) triggers failure + rollback; locked-file IOException follows the same path |
| Game running | `GameRunning_BlocksInstallAndUninstall` (`GameProcessGuard.SimulateRunning`) |
| Unknown game version | `GameDetector_UnknownBuildIsNotSupported`, `GameDetector_IsUsedForManualResolution_…` (exit `Unsupported`) |
| Conflicting mod | `ExistingUnknownProxyDll_BlocksInstall_WithoutChanges`, `ExistingUnknownKcddlssOrVersionBlocks_…` |
| Interrupted installation | `InterruptedTransaction_IsRecoveredFromJournal`, `CancelledInstall_RollsBackAndReportsCancelled` |
| Re-running the installer | `ReapplySameProfile_IsIdempotent` |
| Cancel installation | `CancelledInstall_RollsBackAndReportsCancelled` |
| Paths with spaces / Cyrillic / French / other drive | `PathsWithSpacesCyrillicAndFrenchCharacters_Work` (3 paths); fixture directories live under the temp drive (not the repo drive) |
| Non-existent first-computer paths | all paths are derived from `%TEMP%` and `%LOCALAPPDATA%`; `verify-portability.ps1` forbids old drive paths |
| Reference folder mistaken for a game | `GameDetector_ExcludesReferenceDirectories`, `GameDetector_IsUsedForManualResolution_AndReferenceExclusionIsEnforced` |

No dangerous scenario is executed against the single real game installation. Hardware tests are run deliberately and
documented in [18-nvidia-hardware-testing.md](18-nvidia-hardware-testing.md).

## Test seams (production code, no test-only bypasses of safety)

- `InstallationService.GameResolverOverride` (fixture game roots), `HardwareSnapshot` override in `InstallOptions`,
  `ComponentStore` download-override delegate, `ConflictDetector` known-hash map, `GameProcessGuard.SimulateRunning`,
  `KCDNE_GPU_OVERRIDE` / `KCDNE_DISPLAY_OVERRIDE` / `KCDNE_DATA_DIR` environment variables.
- They only substitute machine facts (GPU, game path, archive source); transaction logic, hashing, rollback and
  verification are the real implementation.

## Hardware test harness (outside the public repository)

Hardware verification uses the real game on a real GPU and is run manually; see
[HARDWARE-TESTING.md](HARDWARE-TESTING.md). Local helper scripts, raw logs and screenshots are private evidence and are
not part of the repository.

## Alpha.2 / alpha.3 update

| Suite | Count | Notes |
|---|---|---|
| Unit | 131 | +45 alpha.2 regressions + 1 alpha.3 license-policy test (all components non-redistributable, official-repository download URLs only) |
| Integration | 33 | +8 (stale logs, recovery, rollback safety, restore snapshot, custom overrides, user profile install, junction refusal) |
| EndToEnd | 7 | +1 CLI update check/skip |
| **Non-GUI total** | **171** | 0 failed, 0 skipped |
| GUI (FlaUI/UIA3) | 9 | `tools/test-ui.ps1`; real published/built EXE process; isolated fixture game/archive; skip gracefully without prerequisites |

UI tests run in an isolated `KCDNE_DATA_DIR` with an isolated fixture Steam library (copies of real 1.9.8 exe/dll +
synthetic Data/Engine) and cached official KCDDLSS and NVIDIA DLSS SDK archives; they skip gracefully if prerequisites are absent. Test seams:
`KCDNE_GPU_OVERRIDE`, `KCDNE_DISPLAY_OVERRIDE`, `KCDNE_DATA_DIR`, `KCDNE_STEAM_ROOT`, `KCDNE_OFFLINE`, `KCDNE_UI_EXE`,
`KCDNE_UI_CACHE_ARCHIVE`, `KCDNE_UI_DLSS_SDK_ARCHIVE`.
