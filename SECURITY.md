# Security Policy

## Scope

KCD Neural Edition is a local Windows installer/manager. It does not run a background service, does not open network
ports, does not collect telemetry, and does not execute downloaded code. This document describes the safeguards in
0.1.0-alpha.4 and how to report a problem privately.

## Reporting a vulnerability

Please report vulnerabilities privately through
[GitHub Security Advisories](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/security/advisories/new) for this
repository. Do not post exploit details publicly before a fix. Include the app version (`--version`), steps, affected
files and, if possible, a sanitized diagnostic archive exported from the app (never attach game binaries, weights or
personal data).

## Security controls implemented (alpha.3)

| Area | Control |
|---|---|
| Path traversal / zip-slip | Archive entry names normalized; absolute paths, drive letters, `..`, invalid characters rejected; destinations combined under the staging/game root and checked again. |
| Windows device names | `CON`, `PRN`, `AUX`, `NUL`, `COM1..9`, `LPT1..9` (with or without extension), trailing dots/spaces and control characters rejected in archive entries. |
| Junction / symlink escape | Installation, uninstall, rollback and backup restore refuse to write/delete through a pre-existing reparse point inside the game folder (`PathSafety.FindReparsePointUnderRoot`). |
| Archive bombs / ambiguity | Per-entry limit 3 GB, total expansion ceiling 24 GB, duplicate destination paths rejected, only explicit manifest rules are extracted. FrameGeneration folder never extracted. |
| Integrity | Component archive size + SHA-256 mandatory; each extracted file hash checked; post-copy hash verification; install manifest hashes; backup SHA-256 before restore; rollback verifies restored file hash. |
| Downloads | HTTPS URLs pinned in the compiled manifest; redirects must remain HTTPS; certificate validation is never disabled; connect timeout 20 s; stall detection 90 s; max 8 redirects; 404/410/401/403 not retried; resume with size/hash verification; complete `.part` verified before reuse. |
| Manifest trust | Manifests/profiles/localization are embedded in the build from the reviewed repository (not fetched remotely at runtime). Release artifacts are checked by `verify-release.ps1`; no live update feed URL is shipped. |
| Update check | Opt-in only (user supplies feed); HTTPS only for URLs or local JSON; max 1 MB; report/skip only, never downloads or executes updates. |
| Untrusted files | Unknown proxy DLLs/KCDDLSS versions block install (nothing overwritten); known components require adoption with verified backup; user-modified files are kept on uninstall and reported. |
| Game process / paths | Install/uninstall/recover refuse while the game is running; game root validated by structure/hash/metadata; backup/staging/fixture/unpacked folders, the app data folder and any local reference/test folders (for example `AMD-Reference`, `NVIDIA-Reference`) are excluded; system folder paths rejected for the game. |
| Input validation | User profile import limited to 64 KB, schema-checked, only managed keys and validated ranges accepted; no commands, paths or executables can be supplied; custom settings limited to managed keys and ranges. |
| JSON / limits | Catalog/profile/localization JSON is embedded and validated at load; profile imports bounded; archive sizes bounded; log parsing is line/regex based without code execution. |
| Diagnostics privacy | Export uses a strict whitelist (summary, logs, configs, manifest, system info); user/host names, game path, user profile path and app-data path replaced with placeholders; secrets/emails/IP patterns redacted; binaries/weights/saves excluded. |
| Privileges | No administrator rights are requested; no Windows services, scheduled tasks, drivers or AV exclusions; no Defender changes; no obfuscation/packers. |
| Process execution | Only the user-requested “Launch Game” starts `KingdomCome.exe`; no downloaded executable (including `dlssnr_extract_model.exe`) is ever run. |
| Logging | Application log stays in the per-user data folder; never uploaded. Crash text goes to `%TEMP%\kcdne-startup-crash.txt` only on startup failure. |
| Secrets | None in repository or artifacts; `verify-portability.ps1` / `verify-release.ps1` scan for tokens, personal paths and binaries. |
| Build supply chain | Official NuGet packages only: SharpCompress (MIT, runtime), xunit/Test.Sdk/FlaUI (tests only). `dotnet list package --include-transitive` recorded in CI. Workflows use minimal permissions; Release publication is manual and confirmation-gated. |

## Known residual risks / non-goals

- The EXE is not code-signed in alpha; Windows SmartScreen can warn. Verify `SHA256SUMS.txt` before running.
- Third-party components (KCDDLSS, AMDNR, OptiScaler etc.) are downloaded from their official GitHub releases and
  executed by the game — their own security posture is outside this project; license/provenance notes are in
  `docs/LICENSE-AUDIT.md`.
- The installer only protects its own operations; it cannot prevent another program or user from modifying files
  after installation (repair detects and fixes changed installed files when the user requests it).
- Mochi weights are supplied by the user; the app verifies the pinned SHA-256 and refuses anything else.
- No warranty; see `LICENSE`.
