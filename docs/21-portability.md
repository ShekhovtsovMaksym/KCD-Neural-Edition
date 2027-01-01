# 21. Portability between Computers

The project can be continued from any Windows PC by any developer or AI agent without this conversation or local
reference folders. Requirements and how they are met:

| Requirement | Implementation / evidence |
|---|---|
| Clone to any directory / move to another disk | No absolute paths in source, scripts, manifests, catalogs or docs. `AppPaths` uses `%LOCALAPPDATA%\KCD-Neural-Edition`, env `KCDNE_DATA_DIR` or portable `data\` next to the EXE; the repo root is derived from `$PSScriptRoot` / assembly location |
| Run under another Windows user | All writable state is under that user's `%LOCALAPPDATA%`; no registry writes, no machine-wide install, no services |
| Build on another computer | `tools/start-here.ps1` and `tools/build.ps1` locate .NET via `DOTNET_ROOT`/`PATH`/local fallbacks; no Visual Studio or admin needed; [DEVELOPMENT-SETUP.md](DEVELOPMENT-SETUP.md) describes a clean setup |
| Continue development by another AI agent | `AGENTS.md`, `00-START-HERE.md`, `NEXT-AGENT-START-HERE.md`, `PROJECT_STATE.md`, `docs/01…23`, test suite as executable specification |
| No private reference folders needed | Nothing in source, build or tests depends on local reference installations. AMD values are embedded in `profiles/catalog.json` / `manifests/components.json`; tests use synthetic fixtures. Historical evidence is not required to build or test |
| Run automated tests without an installed game | 171 non-GUI tests run on temp folders; no game/GPU/internet needed |
| Hardware tests when the game is installed | Manual procedure in [HARDWARE-TESTING.md](HARDWARE-TESTING.md); NVIDIA and AMD regression test packs built by `tools/publish.ps1` |
| No personal directories as required paths | `tools/verify-portability.ps1` scans source, tools, packaging, manifests, profiles, resources, workflows and all docs for user paths, machine identifiers and secrets; fails on any hit |
| No game binaries, mods, weights or reference data in Git | `.gitignore`, binary scan in `verify-portability.ps1`, release scan in `verify-release.ps1` (including nested ZIP entries) |
| Component versions/checksums independent of the machine | `manifests/components.json` pins official HTTPS URLs, sizes and SHA-256 |
| Backups cannot cross machines by mistake | `BackupService.CanRestoreOnThisMachine` (game root + machine + GPU vendor) |

## Moving to another computer

1. Clone the public repository:
   `git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git`
2. Install the .NET 10 SDK (see [DEVELOPMENT-SETUP.md](DEVELOPMENT-SETUP.md)); run
   `powershell -ExecutionPolicy Bypass -File tools\start-here.ps1`.
3. All 171 non-GUI tests must pass without any game, GPU or private folder. GUI tests need the real game binaries for
   an isolated fixture copy and cached official KCDDLSS and NVIDIA DLSS SDK archives (see [BUILDING-FROM-SOURCE.md](BUILDING-FROM-SOURCE.md)).
4. Build/publish with `tools\publish.ps1`; on a target PC with the game installed run `tools\check-environment.ps1` and
   `KcdNeuralEdition.exe --detect`.
5. Optional private evidence (raw hardware logs, baseline game copies, downloaded component archives) is never stored
   in Git. Copy it separately if you need the old logs, or simply reproduce tests with `docs/HARDWARE-TESTING.md`.

## Portability checks

- `tools/verify-portability.ps1` → PASS (no personal paths/secrets, no binaries in repo, required public structure,
  manifests free of absolute paths, workflow guards, Git index audit).
- Tests with game/config paths containing spaces, Cyrillic and French characters and a different drive root (temp drive).
- `tools/check-environment.ps1` on a clean Windows PC and on GitHub-hosted Windows runners.
