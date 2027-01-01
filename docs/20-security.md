# 20. Security

## Threat model and design rules

| Risk | Mitigation |
|---|---|
| Replacing or deleting someone else's mod files (`version.dll`, `dxgi.dll`, `KCDDLSS.asi`, …) | Ownership by SHA-256 against the install manifest and known component hashes. Unknown files block installation; known compatible ones require explicit adoption and are backed up. Uninstall never deletes a file whose hash changed after installation |
| Zip-slip / path traversal / absolute paths in archives | Every entry of the archive is validated before extraction (`PathSafety.NormalizeArchiveEntry`); destinations via `PathSafety.CombineUnderRoot`; per-entry size cap 3 GB; an archive containing any unsafe entry is rejected entirely |
| Arbitrary code execution from downloads | Archives are only extracted with explicit manifest rules; nothing inside them is executed. `.bat`/`.ps1`/`.sh` files inside the official KCDDLSS/AMDNR archives are not extracted. The weight extractor `dlssnr_extract_model.exe` included in the AMDNR component is never run by the app |
| Tampered or wrong downloads | Pinned version + real SHA-256 + size from the manifest; verified after download and per extracted file; cached archives re-verified on reuse; corrupt downloads deleted; no placeholder checksums |
| Silent unsafe installs | Compile-time/load-time validation of component and profile catalogs: https URLs, valid SHA-256, dependencies exist, FrameGeneration disabled, backend isolation; unit tests for invalid manifests |
| Interrupted transaction leaving inconsistent state | Write-ahead journal, atomic temp-file + move, rollback on failure/cancel, automatic journal recovery on next run, post-install verification before the manifest is committed |
| Restoring the wrong backup on the wrong PC | Backups record game root, machine name and GPU vendor; restore is refused on mismatch. Backup hashes are re-verified before use |
| Privilege escalation | No administrator rights requested (`asInvoker`), no services, no scheduled tasks, no background processes, no registry writes required for operation (only reads for detection), no driver changes, no antivirus/Defender changes, no firewall changes, no execution policy changes |
| Personal data leakage via diagnostics | Whitelisted ZIP content, `PrivacySanitizer` for paths/user/host/tokens/e-mail/IP in plain and JSON-escaped forms, no weights/binaries/saves, export only on explicit action, never uploaded; no telemetry/network calls except explicit HTTPS downloads from pinned official URLs |
| Secrets in repository or artifacts | No secrets used; `.gitignore` for `.env`/keys/certs; `verify-portability.ps1` and `verify-release.ps1` scan for tokens/personal paths; GitHub workflows use only the automatic `GITHUB_TOKEN` with minimal `permissions` |
| Supply chain | Only two runtime NuGet dependencies (SharpCompress, .NET runtime) plus test packages; versions pinned; GitHub Actions use first-party actions; release pipeline verifies artifact contents before publishing |
| Path hijacking / working directory tricks | Absolute, normalized paths; downloads go to per-component cache folders; extraction only under the app staging directory; `File.Move` to explicit destinations |

## What the app does not do

- Does not modify `KingdomCome.exe`, `WHGame.dll` or other original game files; it only adds files in `Bin\Win64`
  (NVIDIA) or `Bin\Win64\AMDNR` + `KCDDLSS.ini`/`OptiScaler.ini` (AMD) and records everything for removal.
- Does not touch game saves, user documents or other games.
- Does not create persistent background processes, Windows services, or scheduled tasks.
- Does not disable antivirus/Defender, add exclusions, or bypass SmartScreen.
- Does not decompile, patch or modify any closed-source component (NVIDIA DLSS/NGX, AMD FidelityFX, game binaries).
- Does not download from unofficial mirrors or extract weights from NVIDIA DLLs automatically.
- Does not collect or transmit telemetry, analytics, identifiers or crash reports.

## Reporting a vulnerability

See `SECURITY.md`: report privately to the repository maintainers (GitHub Security Advisory once the repository is
published); do not attach game binaries, weights, personal logs or backup archives.

## Release integrity

Users verify the downloaded EXE against `SHA256SUMS.txt`. `tools/verify-release.ps1` is run locally and in CI before a
release is created; it fails on forbidden files, path escapes inside ZIPs, personal path patterns or token-like strings.
Code signing is not yet applied (no certificate); see `docs/14-build-and-release.md`.
