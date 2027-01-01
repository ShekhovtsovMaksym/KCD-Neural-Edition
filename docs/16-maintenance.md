# 16. Maintenance and Updates

## Updating a third-party component

KCD Neural Edition never installs "the latest" third-party version automatically. To adopt a new release:

1. Download the official archive from the upstream GitHub release (never a mirror) and verify its published digest.
2. Compute SHA-256 and size; inspect the archive structure (new or renamed entries, changed files, new FrameGeneration
   or telemetry files that must stay excluded).
3. Update `manifests/components.json`: version, URL, `archiveName`, `sizeBytes`, `sha256`, `files[]` rules (with per-file
   hashes where fixed), `requiredFiles`, notes and `verificationStatus` (reset to `AwaitingHardwareTesting` until a
   hardware/integration test run confirms it).
4. Update `profiles/catalog.json` only if the new component changes configuration keys or defaults; keep FrameGeneration
   disabled and backend isolation intact.
5. Run `tools/test.ps1` (manifest validation, config generation, integration flows). For KCDDLSS, check its `CHANGELOG.md`
   and `HOW-IT-WORKS.md` for changed Mode/Preset semantics or new log lines, and adjust `KcddlssLogParser`/`RunAnalyzer`
   only with log evidence from a real run.
6. Hardware test on a real NVIDIA PC following [HARDWARE-TESTING.md](HARDWARE-TESTING.md), collect sanitized results.
   AMD changes require the RX 9070 test procedure in the same document.
7. Update docs (`DEPENDENCIES.md`, `LICENSE-AUDIT.md`, `RELEASE-NOTES.md`, `CHANGELOG.md`) and bump the app version for a
   new release.

## Updating KCDDLSS (NVIDIA)

Check upstream first: https://github.com/qahtni/kcd1-dlss/releases. The app pins **2.0.5** (standard 7z). If a newer
version exists: compare release notes (version 2.0.5 fixed motion-blur/FG/water issues; the NVIDIA download is for RTX
20+, the OptiScaler download is not used for NVIDIA). Replace the archive hash/size and per-file hashes in the manifest
(they are listed for every deployed file). Old cached archives can be removed from the cache via Settings or by deleting
`cache\components\kcddlss-nvidia`.

## Updating AMDNR / Mochi

AMDNR 0.3.5.8.32 has no public source code (upstream promises source for v0.3.6). Newer alpha releases exist
(e.g. 0.3.5.8.31 → 0.3.5.8.32; later alphas listed on GitHub) but each must be evaluated as in the generic procedure. In
particular check:
- `[Libraries] OptiDllPath` still supported/needed;
- `DlssNr` keys unchanged (the 50 managed keys in `profiles/catalog.json`);
- ACO shader folders / runtime DLL names and versions (Mochi component archive layout);
- license files inside `Licenses/` and the state of AMDNR source availability (see `LICENSE-AUDIT.md`).

The Mochi weights are pinned to the 0.1.1 SHA-256 set. If a new Mochi version changes the model format, add a new
user-provided artifact definition with new hashes; never silently accept other files.

## Updating KCDDLSS log parser

`KcddlssLogParser` tests contain representative log excerpts. When KCDDLSS changes a line format, add a fixture excerpt
from a real run, update the regex, and keep the analyzer's criteria strict (no "verified" without evidence).

## Rotating/cleaning data

- `%LOCALAPPDATA%\KCD-Neural-Edition\cache` can be cleared any time (Settings → Clear cache or delete the folder).
- `backups\<installKey>\...` can be pruned manually once you no longer need old restore points; the app never deletes
  backups automatically. Do not delete a backup referenced by an active `install-manifest.json` (verify uninstall first).
- `logs\app.log` grows slowly; it contains technical lines only (no secrets). Diagnostics archives are saved only where
  the user chooses.
- Uninstalling removes the installation manifest and staging; backups and cache remain for audit/offline reuse.

## Release checklist

1. `tools/test.ps1` green; `tools/verify-portability.ps1` green.
2. Update `CHANGELOG.md`, `PROJECT_STATE.md`, `packaging/RELEASE-NOTES.md` and `KcdNeuralVersion` in
   `Directory.Build.props` (the single version source; AppInfo, EXE metadata, artifact names and SBOM follow).
3. `tools/publish.ps1`; `tools/verify-release.ps1` PASS.
4. Commit, tag `v<version>`, push the branch and tag. Push/tag does **not** publish a Release.
5. Run the `release-preparation` workflow manually (read-only) to verify artifacts on CI.
6. Only after the owner's explicit decision and all checks are green, a maintainer runs `publish-release` manually with
   the tag and `PUBLISH` confirmation. Alpha/beta/rc versions are normally marked pre-release (owner may publish an alpha as Latest for visibility). Verify hashes after publication.
7. Keep raw hardware evidence, logs, backups and reference installations outside Git; they are not deliverables.

## Known maintenance risks

- Upstream URL or asset changes (GitHub release deleted): the pinned SHA-256 will fail safely; import the archived
  official file locally (`--import-archive`) or update the manifest.
- KCDDLSS game build targeting: Steam updating the game beyond buildid 22623230 makes detection return `Unknown` and
  blocks installation until a new stamp/hash is verified and added to `KnownGameBuilds`.
- Windows driver updates: re-run `--detect` and Diagnostics; DLSS minimum driver is 470+ per NGX capability output,
  DLSS 5 NR requires RTX 50 and 621.24+ irrespective of this app.
