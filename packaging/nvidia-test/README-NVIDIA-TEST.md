# KCD Neural Edition — NVIDIA test pack (GeForce RTX)

This pack verifies the installer on a Windows x64 computer with an NVIDIA GeForce RTX card
(Windows x64, RTX 20/30/40/50, Kingdom Come: Deliverance 1.9.8 Steam/GOG/EPIC, DirectX 11).
The target scenario is native DLSS Super Resolution / DLAA through KCDDLSS 2.0.5.
Frame Generation is never installed or enabled.

## Contents

| File | Purpose |
|---|---|
| `KCD-Neural-Edition.exe` | The complete application (GUI + CLI, self-contained, no .NET installation needed) |
| `START-NVIDIA-TEST.cmd` | Read-only checks: hardware/GPU, game detection, profile compatibility, existing mods, verified backup, dry-run plan, static verification. `apply <profile> [run]` installs a profile |
| `COLLECT-RESULTS.cmd` | Collects status, verification, sanitized diagnostics ZIP and backups into `nvidia-test-results-*.zip` |
| `RESTORE.cmd` | Uninstalls the integration and restores pre-existing files from verified backups |
| `licenses\` | Third-party license texts |

## Recommended procedure

1. Close the game. Extract this ZIP into an empty folder (not inside the game folder).
2. Run `START-NVIDIA-TEST.cmd` (double-click). It makes **no changes**. It writes JSON results to `results\`:
   - `--detect`: game (Steam 1.9.8, Supported), GPU vendor/device IDs, VRAM, driver, display, recommended profile;
   - `--list-profiles`: NVIDIA profiles Supported/Experimental for this GPU, AMD profiles Unsupported (backend isolation);
   - `--backup`: creates a verified backup snapshot of current game files;
   - `--install --profile nvidia-quality --dry-run --adopt-existing`: prints the plan, components and conflicts without touching files;
   - `--verify`: current static state.
3. Optional live test. Install a profile and start the game:
   ```bat
   START-NVIDIA-TEST.cmd apply nvidia-quality run
   ```
   or another profile: `nvidia-dlaa`, `nvidia-ultra-quality`, `nvidia-balanced`, `nvidia-performance`,
   `nvidia-ultra-performance`. The installer downloads the official KCDDLSS 2.0.5 archive from its GitHub release,
   verifies SHA-256, extracts only the explicit files (no FrameGeneration folder), creates a verified backup of any
   pre-existing file and applies atomically. Any failure or cancellation rolls back.
4. In the game go to the main menu, wait until the status line (if ShowInfo is enabled) / log confirms upscaling,
   then close the game. Run `COLLECT-RESULTS.cmd`. It runs `--status`, `--verify`, `--diagnose` (sanitized ZIP) and
   `--list-backups`, then packs `results\*` into `nvidia-test-results-*.zip`.
5. To return to the original state run `RESTORE.cmd` and confirm with `y`. Only files added and unchanged since
   installation are removed; modified or unrelated user files are kept and reported.

## Manual commands

```powershell
.\KCD-Neural-Edition.exe --detect --json
.\KCD-Neural-Edition.exe --status --json
.\KCD-Neural-Edition.exe --list-profiles --json
.\KCD-Neural-Edition.exe --backup
.\KCD-Neural-Edition.exe --install --profile nvidia-quality --dry-run --adopt-existing
.\KCD-Neural-Edition.exe --install --profile nvidia-dlaa --adopt-existing
.\KCD-Neural-Edition.exe --diagnose --output results\diagnostics.zip
.\KCD-Neural-Edition.exe --verify
.\KCD-Neural-Edition.exe --restore
```

## Notes

- Tested on GeForce RTX 3070 8 GB, driver 621.47, 1920x1080: Quality, DLAA, Ultra Quality, Balanced, Performance,
  Ultra Performance and CNN presets; the 2160p/4K-optimized recommendation is chosen automatically only for 4K displays.
- NVIDIA DLSS 5 Neural Rendering officially requires GeForce RTX 50; it is not available on RTX 20/30 and is never
  stubbed. Frame Generation stays OFF.
- If another graphics mod already uses `dxgi.dll`, `d3d11.dll` and other proxy DLL names, the installer refuses with a
  conflict report and changes nothing.
- The diagnostic archive is sanitized (user name, host name and personal paths are replaced). Review it before sharing.
- Do not run `KingdomCome.exe` from any copied reference/backup folder; it is not a local game installation.
