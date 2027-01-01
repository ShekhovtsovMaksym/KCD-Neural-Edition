# 12. Diagnostics

## Status ladder

| Status | Meaning |
|---|---|
| `Not Tested` | No game log yet (or log has no usable evidence) |
| `Installed` | Files present according to manifest; no static or runtime confirmation |
| `Configured` | Manifest + `--verify` confirm all file hashes, backups, `KCDDLSS.ini` (and AMDNR INI) values |
| `Runtime Verified` | Game logs confirm upscaler initialisation, active backend, mode/preset/resolutions, Neural Rendering state as expected, Frame Generation OFF, 0 errors |
| `Partially Working` | Upscaler started but one or more profile expectations are not met (wrong mode/model, wrong placement, unexpected NR, resolution mismatch, ...) |
| `Failed` | Fallback detected (e.g. forced `NgxDll` under an NVIDIA profile, NVIDIA driver NGX under an AMD profile), `CreateFeature` failure, or errors |

The GUI and CLI never promote to `Runtime Verified` because a DLL exists on disk.

## Parsed sources

- `Bin\Win64\KCDDLSS.log` (read with `FileShare.ReadWrite|Delete`, safe while the game is running).
- AMD only: `AMDNR\OptiScaler.log`, `lmxxf_backend.log`, `dlssnr_mochi010.log`, `amd_bridge.log`, `amdnr_crash.log`,
  `AMDNR\OptiScaler.ini`.

### KCDDLSS log data (`KcddlssLogParser`)

Plugin version, `config:` line (configured Mode index and Preset), `NGX core from the driver` vs
`NGX provider from KCDDLSS.ini NgxDll`, NGX exports, adapter (name, vendor, device, VRAM), `NVSDK_NGX_D3D11_Init_ProjectID`
result, applied mode + native/render sizes (`exec(ini): mode …`), preset kind/letter (`render preset Transformer … preset K`),
`CreateFeature … result`, frames upscaled/errors, first evaluated frame, motion blur after upscaler, menu patch, frame
generation activity, fallback/error lines.

### AMDNR log data (`AmdnrLogParser`)

`[AMDNR-DIAG]` version line, `FSR upscaler in use: '4.1.2'`, FFX load path (AMDNR folder vs legacy `OptiScaler`), last
`[AMDNR-PIPELINE-SNAP]` (`rt`, `place`, `in`, `out`, `fg`, `fov`), `[NR-FIRST-OUTPUT]`, `[AMDNR-FOVEATED]`,
`[MOCHI009-CABI] loaded version`, `Direct D3D12 ACO passthrough active at …`, `network CC_SILVER_AARDWOLD … for
1920x1088`, timing lines (last `GPU avg … ms`), `NR switched …` from `amd_bridge.log`, crash log presence.

## Runtime verification criteria (`RunAnalyzer`)

**NVIDIA:** driver NGX (no NgxDll), `Init_ProjectID result 0x1`, vendor `0x10de`, `CreateFeature result 0x1`, mode equals
profile `Mode`, preset equals profile `Preset` and the RTX 20/30 letter mapping (Transformer → K; CNN → E for
Performance/Balanced/Quality, F for UltraPerformance/UltraQuality/DLAA), render/output equal measured/expected values for
the display, no NGX frame generation activity, 0 errors (or first frame copied), else explicit failed criteria.

**AMD:** `NgxDll …AMDNR\OptiScaler.dll`, `CreateFeature result 0x1`, FSR 4.1.2 and loaded from `AMDNR\OptiScaler`, NR OFF
or ON according to the profile (when ON: Mochi 0.1.1 C-ABI loaded, pipeline `rt=mochi009`, timing available, placement
`pre`→`before` / `post`→`post|after`, foveated flag matches), pipeline `fg=none`.

A forced AMD provider under an NVIDIA profile or the NVIDIA driver NGX under an AMD profile sets `FallbackDetected` and
state `Failed` with the concrete reason lines.

## Diagnostic checks (GUI Diagnostics, `--diagnose`)

| Check | Content |
|---|---|
| Installation verification | `VerifyAsync`: every manifest file hash, backup hashes, KCDDLSS/AMDNR managed settings, `FrameGeneration=0`, no `NgxDll` on NVIDIA, backend isolation, original `WHGame.dll`/`KingdomCome.exe` hashes, blocking conflicts |
| Dependency check | required files of every resolved component exist (e.g. AMDNR core libs, Mochi runtime) |
| Configuration check | semantic comparison with the active profile |
| Conflict scan | proxy DLLs, unknown `KCDDLSS.asi`, other ASI plugins, graphics mods |
| Last run analysis | status ladder result, active backend, fallback state, met/failed criteria |
| Upscaler fallback | dedicated check when fallback detected |

`--diagnose` JSON includes the full `DiagnosticReport`; `--export-diagnostics` (or `--diagnose --output x.zip`) writes the
sanitized archive and prints its path.

## Diagnostic archive (`diagnostics-*.zip`)

Built from a strict whitelist by `DiagnosticArchiveBuilder`:

- `summary.json` (checks, run state, criteria, logs present)
- `manifest/install-manifest.json` (sanitized)
- `system-info.json` (OS, CPU, RAM, GPUs, display, game version — sanitized)
- `diagnostic-report.json`
- `logs/KCDDLSS.log`, `logs/KCDDLSS.ini`, `logs/AMDNR__*.log`/`.ini` when present
- optional `images/*.png` only if explicitly supplied by the caller (not used automatically)

Never included: neural network weights (`*.bin`), `nvngx_dlssnr.dll`, game binaries, mod DLLs, saves, tokens, secrets,
cache archives.

## Privacy sanitizer (`PrivacySanitizer`)

Applied to every text entry and the summary:
- game root → `<GAME_ROOT>`, user profile → `<USER_PROFILE>`, app data → `<APPDATA>`, extra paths → `<PATH>`
  (including JSON-escaped forms with doubled backslashes and forward-slash forms);
- User profile paths under a drive letter (for example `X:\Users\<USER>`) are replaced in both plain and JSON-escaped forms;
- user name → `<USER>`, computer name → `<HOST>` (host first, because host names often contain the user name);
  `env: machine "…" "…"` lines → `env: machine "<HOST>" "<MODEL>"`;
- UNC share host → `<HOST>`; `api_key/token/secret/password/authorization/bearer = …` → `<REDACTED>`; e-mails → `<EMAIL>`;
  IPv4 addresses → `<IP>`.

Diagnostic archives are created only on explicit request and never uploaded automatically; there is no telemetry.
Unit and integration tests verify sanitization and that no DLL/ASI/EXE/weights or personal strings appear in the ZIP.

## Alpha.2 update — stale logs and timestamps

- A KCDDLSS.log whose last write time is more than 2 seconds older than the active install manifest's updatedUtc is ignored: state becomes NotTested with a message explaining that the game must be launched again after the current install/repair. (2 s tolerance covers file-system timestamp granularity.)
- RunAnalysis now records LogLastWriteUtc, InstallUpdatedUtc and StaleLogDetected; --status JSON and diagnostic summaries include them.
- Verified on real hardware: after --repair the old RuntimeVerified log became NOT TESTED; after one fresh game run diagnostics returned RuntimeVerified 8/8.
- Partial lines are ignored naturally (regexes require complete lines); only the last KCDDLSS session header block is analyzed.
- Today the log is read from the live Bin\\Win64\\KCDDLSS.log; log rotation (KCDDLSS.prev.log) is not used as a substitute for a fresh run.
