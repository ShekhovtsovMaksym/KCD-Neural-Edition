# 03. Installer Design

The single implementation lives in `InstallationService` (`src/KcdNeuralEdition.Infrastructure/Install`). GUI wizard,
Dashboard Quick Install, Profiles → Apply, `--install`, `--profile`, `--repair` and the AMD test pack all call it.

## 17-step transaction (mapped to the requirement)

| # | Step | Implementation |
|---|---|---|
| 1 | Game validation | `ResolveGame` → `GameDetector.TryValidate`: `KingdomCome.exe` + `WHGame.dll` in `Bin\Win64` (or `Bin\Win64MasterMasterEpicPGO`), full structure (`Data` + `Engine`/`Localization`), not excluded, not KCD2, recognised build (`Supported`/`Experimental`) |
| 2 | Compatibility | `CompatibilityAnalyzer.Analyze` + `ComponentResolver.Resolve` (GPU vendor/architecture, profile installability, backend isolation, hardware tags) |
| 3 | Running processes | `GameProcessGuard.IsGameRunning()` (`KingdomCome` process) → exit code `Conflict(7)` |
| 4 | Access rights | `GameProcessGuard.CanWriteToDirectory` for `Bin\Win64` and the app staging directory; no admin rights are requested (manifest `asInvoker`) |
| 5 | Free space | game drive ≥ backup bytes + 64 MB; data drive ≥ staged bytes + 256 MB (`GameProcessGuard.GetAvailableFreeSpace`) |
| 6 | Dependencies | `ComponentResolver` (transitive dependencies, e.g. `amdnr-main` before `amdnr-mochi`; weights only for AMD NR profiles) |
| 7 | Download components | `ComponentStore.AcquireAsync`: cache → downloads folder → HTTPS with Range resume, 3 attempts, progress, cancellation; offline mode fails with `ComponentError(8)` when no verified archive exists |
| 8 | Verify archives | size + SHA-256 against the manifest; mismatch deletes the file and returns `ComponentError(8)`; real checksums only (no placeholders) |
| 9 | Prepare staging | `ArchiveExtractor.ExtractSelected`: explicit rules, rejects unsafe entry names in the whole archive before extracting anything, enforces `MaxSingleEntryBytes`, verifies every fixed per-file SHA-256/size, checks `RequiredFiles`, writes into `staging\<installKey>\<runId>` |
| 10 | Conflict detection | `ConflictDetector`: ownership by SHA-256, not by file name (see below) |
| 11 | Create backup | `BackupService.CreateBackup`: copies every pre-existing file that will be overwritten/adopted into `backups\<installKey>\<backupId>\files\`, writes `backup-manifest.json` with machine name, GPU vendor, game root, reason |
| 12 | Verify backup | re-hash every copied file immediately; later re-verified before every overwrite and at restore/verify time |
| 13 | Change plan | `PlannedOperation` list (Add/Overwrite, component, expected SHA-256, pre-state, pre-SHA-256, backup reference, config flag) |
| 14 | Apply changes | write-ahead journal (`journal.json`) → per file copy to `*.kcdne.tmp`, atomic `File.Move(overwrite)`, post-copy SHA-256 check, journal entry updated after each file |
| 15 | Verify result | `VerifyManifestFiles`: every installed file hash, backup hashes, `KCDDLSS.ini` semantic check (managed keys, `FrameGeneration=0`, no `NgxDll` on NVIDIA), AMDNR INI semantic check |
| 16 | Save manifest | `install-manifest.json` written atomically (temp + move) after verification |
| 17 | Finish | journal marked completed and deleted, staging removed, `InstallResult` returned |

## Configuration generation

- **NVIDIA:** if `Bin\Win64\KCDDLSS.ini` exists it is parsed with `IniDocument` and only managed keys are patched —
  comments, user keys, unknown sections and encoding/BOM/newlines survive. Otherwise a fresh KCDDLSS-style INI is
  generated with comments. `NgxDll` is removed when switching from an AMD configuration.
- **AMD:** `KCDDLSS.ini` plus `AMDNR\OptiScaler.ini`. The AMDNR INI is based on the existing game file (or the official
  `OptiScaler.ini` extracted from the archive on first install) and patched for the 50 managed keys of the profile
  (`Section.Key` mapping). `DlssNr.AmdFinalImage=false` and `FrameGen.Enabled=false` are enforced.
- Custom profiles accept overrides only for keys managed by that backend (`--set key=value` / wizard); unknown keys,
  `FrameGeneration != 0`, `NgxDll` on NVIDIA and `FrameGen.Enabled != false` are rejected with exit code `2`.

## Conflict detection

Checked in `Bin\Win64`: `version.dll`, `dxgi.dll`, `d3d11.dll`, `d3d12.dll`, `winmm.dll`, `winhttp.dll`, `dinput8.dll`,
`nvngx.dll`, `OptiScaler.dll`, `KCDDLSS.asi`, `nvngx_dlss.dll`, other `*.asi` plugins, `Mods\` folders (ReShade/ENB/
Special K indicators), `reshade-shaders`, `ReShade.ini`, `enbseries`.

| Situation | Classification | Behaviour |
|---|---|---|
| File is owned by this installation's manifest | own | Updated/removed by normal rules |
| Byte-identical to a known component hash (`KCDDLSS.asi` 2.0.5, `version.dll` UAL 10.0.2, `nvngx_dlss.dll` 310.9.1) | `KnownCompatibleComponent` | Adoption: refused until user confirms (`--adopt-existing` / GUI prompt); then backed up and managed |
| Unknown `version.dll`/`dxgi.dll`/… or unknown `KCDDLSS.asi` version | `UnknownProxyDll` / `UnknownKcddlssVersion` | Blocking; nothing is changed or downloaded |
| Other `*.asi` plugin | `UnknownAsiPlugin` | Non-blocking warning; file never touched |
| Graphics mod folders | `ThirdPartyGraphicsMod` | Non-blocking warning |
| Other backend already installed by this app | handled before planning | Clean uninstall of that backend (verified restore), then install of the new backend |

## Rollback and crash recovery

- Any exception or cancellation during apply → `TryRollbackJournal`: applied entries are reverted in reverse order
  (added files deleted, overwritten files restored from their verified backup), empty created directories removed,
  previous manifest restored or deleted, journal removed if rollback succeeded. Result: `RolledBack=true`,
  `ExitCode=InstallFailed(5)` or `Cancelled(9)`. Temporary `*.kcdne.tmp` files are removed on the failing operation.
- If the process is killed mid-apply, `journal.json` remains. The next install/uninstall/repair (or
  `RecoverJournal`) rolls the interrupted transaction back before doing anything else.
- Re-applying the same profile is idempotent (hash-equal files produce no operations; messages report 0 applied files);
  switching a profile changes only `KCDDLSS.ini` (and `AMDNR\OptiScaler.ini` on AMD).

## Exit codes

`0` success · `1` general error · `2` invalid arguments/custom overrides · `3` game not found · `4` unsupported ·
`5` install failed (rolled back) · `6` verification failed · `7` conflict (files/game running/adoption required) ·
`8` component/offline/weights error · `9` cancelled · `10` not installed · `11` restore failed.

## Idempotency, repeat and update scenarios covered by tests

Clean install, dry-run, duplicate apply, profile switch, custom profile, conflict block, adoption, uninstall with
pre-existing config + user-modified file, repair after tampering, rollback on apply failure, journal recovery, offline
cache, corrupt download, retries, running game, cancellation, paths with spaces/Cyrillic/French characters, backend switch.

## Alpha.2 update

- Rollback copies: every overwritten file owned by a previous installation is copied to a verified backup before apply; journal rollback restores it and checks SHA-256 (fixes alpha.1 deletion bug).
- Layered components (AMDNR base + Mochi overlay) are de-duplicated by destination path in extraction order; overlay content wins.
- Reparse points inside the game folder are refused; reserved Windows names/trailing dots and duplicate archive destinations are rejected.
- Restore backup removes the current integration first, then applies the verified snapshot.
- Pending journals are exposed via GetRecoveryInfo/--status/VerifyAsync (RECOVERY_REQUIRED), recovered on Dashboard start or by --recover; corrupt journals are quarantined.
- Custom profile overrides are stored in InstallManifest (KcddlssOverrides/AmdnrOverrides) and applied by verify/repair/runtime analysis.
- The two real-archive AMD blockers found during alpha.2 testing were fixed (Mochi requiredFiles; duplicate overlay paths).
