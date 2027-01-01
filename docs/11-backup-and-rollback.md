# 11. Backup, Rollback and Recovery

## What is backed up

Before an installation overwrites or adopts any file that existed before and is not already owned by this installation,
`BackupService` copies it into:

```text
%LOCALAPPDATA%\KCD-Neural-Edition\backups\<installKey>\<backupId>\
├── backup-manifest.json
└── files\<relative path inside Bin\Win64>
```

Files that did not exist before are **not** backed up: they are recorded as `PreState = DidNotExist` in the installation
manifest, which is enough to delete them safely later. Original game binaries (`KingdomCome.exe`, `WHGame.dll`) are never
modified by the app and therefore never copied into backups.

`backup-manifest.json` records: `backupId`, `installId`, `gameRoot`, `machineName`, `gpuVendor`, `gpuName`, `createdUtc`,
`reason` (`first-install`, `reconfigure`, `backend-switch`, `manual`), and for every file `relativePath`,
`backupRelativePath`, `sha256`, `sizeBytes`, `existedBefore`.

Every copied file is re-hashed immediately; backup creation fails if the copy does not match. Backups are re-verified:

- before every overwrite of an existing file that has a backup;
- during `--verify` / GUI Diagnostics;
- before any restore or uninstall.

## Install manifest (ownership record)

`installs\<installKey>\install-manifest.json` stores for every managed file:

| Field | Meaning |
|---|---|
| `relativePath` | Path relative to `Bin\Win64` |
| `componentId` | Component or `config:kcddlss` / `config:amdnr` |
| `preState` | `DidNotExist` / `Existed` (adopted pre-existing file) |
| `preSha256` | Hash of the file before the app took ownership (when it existed) |
| `postSha256` | Hash of the installed/configured file |
| `sizeBytes`, `modifiedUtc`, `isConfig` | Metadata |
| `hasBackup`, `backupId`, `backupRelativePath` | Where the original file was saved |

It also stores backend, active profile, components/versions, GPU vendor/model/device, machine name, game root/version,
creation/update timestamps, and `createdDirectories` (directories the installer had to create, e.g. `AMDNR`,
`AMDNR\OptiScaler`).

## Uninstall / "Restore original game"

`InstallationService.UninstallAsync` (CLI `--uninstall`, `--restore`; GUI Backup & Restore → Restore original game):

1. Refuse while `KingdomCome` is running.
2. For each manifest file (deepest paths first):
   - missing on disk → skipped (already absent);
   - current SHA-256 ≠ `postSha256` → **kept** and reported as "modified by user";
   - `preState = DidNotExist` and hash matches → deleted;
   - `preState = Existed` and hash matches → restored from its verified backup (hash must equal `preSha256`); missing or
     corrupted backup leaves the file untouched and reports an error.
3. Removes only directories listed in `createdDirectories` that are empty. A directory containing unknown or user files
   is never removed recursively.
4. On full success the manifest and install state are deleted (backups remain for reference/audit). On errors the manifest
   is kept so the operation can be retried.

The game tests verify: only files added by the app are removed, a pre-existing user `KCDDLSS.ini` is restored byte-for-byte,
user-modified installed files are kept and reported, unrelated `.asi` files survive, and a second uninstall reports
"nothing to uninstall".

## Repair

`--repair` / GUI Repair re-applies the active profile from verified component archives (cache or download) through the
same transactional pipeline: tampered files are detected by `--verify`, restored from the archive, configuration is
re-verified, and an extra backup is created if a destination file has to be overwritten. Integration test
`Repair_RestoresTamperedFiles_AndVerifyDetectsTampering` covers a modified DLL and a missing license file.

## Rollback of a failed transaction

- Before applying, a write-ahead journal (`installs\<installKey>\journal.json`) is written with every operation, its
  staged source, expected hash, previous hash and backup reference, plus the previous manifest.
- Each applied file is recorded in the journal.
- On any failure or cancellation, applied entries are reverted in reverse order: added files deleted, pre-existing files
  restored from their backup, empty created directories removed, previous manifest restored (or removed for a first
  install), temporary files removed. The engine reports `RolledBack = true`.
- If the process is killed, the journal survives. `RecoverJournal` (called automatically at the start of the next
  install/uninstall/repair) performs the same rollback before anything else. If the journal says `completed`, it is just
  removed.

Tests: `ApplyFailure_RollsBackEverything` (destination blocked by a directory → component files already written are
removed, no `.kcdne.tmp` or journal remains, file list identical to before), `InterruptedTransaction_IsRecoveredFromJournal`,
`CancelledInstall_RollsBackAndReportsCancelled`.

## Backend switching

Installing an AMD profile while an NVIDIA integration is present (or vice versa) first performs a complete verified
uninstall of the other backend, then installs the new backend. Manifests and configs from the two backends are never
mixed (`BackendSwitch_RemovesPreviousBackend_NoConfigurationMixing`, plus verify-time `BACKEND_MIX` errors).

## Manual backups

GUI Backup & Restore → Create backup now / `CreateBackupNow` creates a `manual` backup of the current integration files
and configs. `--restore --backup-id <id>` restores the files recorded in a specific backup after integrity checks.

## Cross-computer protection

`BackupService.CanRestoreOnThisMachine` refuses a restore when the backup's `gameRoot`, `machineName` or `gpuVendor`
does not match the current game/machine/vendor. A backup made on the AMD computer can therefore never be restored on the
NVIDIA computer (or vice versa), even if someone copies the backup folder. Test:
`BackupCrossMachineRestore_IsRefused`.

## Alpha.2 update

- Reconfiguring an installed profile now creates a verified rollback copy of the previous file (even when that file was originally added by KCD Neural Edition) so failed/cancelled apply or crash recovery restores the previous valid configuration instead of deleting it.
- Rollback verifies the restored file's SHA-256; a missing/corrupt backup keeps the journal and fails recovery safely (covered by a regression test).
- RestoreBackupAsync removes the current integration first (own files only, verified backups), then restores the selected snapshot with post-copy SHA-256 checks.
- Recovery mode: --recover CLI, automatic recovery on Dashboard start, --status recovery JSON, VerifyAsync RECOVERY_REQUIRED issue.
- Manual snapshot: --backup (CLI) or Backup & Restore page; integrity verified immediately.
