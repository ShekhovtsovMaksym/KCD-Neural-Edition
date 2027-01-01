# 05. Game Detection

Implementation: `src/KcdNeuralEdition.Infrastructure/Game/GameDetector.cs`, `VdfParser` in Core.

## Sources (in order)

1. **Steam**
   - Steam root: `HKCU\Software\Valve\Steam\SteamPath`, fallback `HKLM\SOFTWARE\WOW6432Node\Valve\Steam\InstallPath`,
     fallback `%ProgramFiles(x86)%\Steam`.
   - `steamapps\libraryfolders.vdf` parsed with a real KeyValues parser (`VdfParser`): nested objects, escaped quotes and
     backslashes, comments, legacy format where numeric keys hold paths directly. All library folders are checked.
   - For each library, `steamapps\appmanifest_379430.acf` is parsed (`installdir`, `buildid`, `SizeOnDisk`), giving the
     install folder and the exact build id. Fallback folder name: `steamapps\common\KingdomComeDeliverance`.
2. **GOG** — `HKLM\SOFTWARE\WOW6432Node\GOG.com\Games\*` (`gameName`, `path`) plus conventional
   `GOG.com\Kingdom Come Deliverance` and `GOG Games\Kingdom Come Deliverance` directories.
3. **Epic Games Store** — `%ProgramData%\Epic\EpicGamesLauncher\Data\Manifests\*.item` JSON (`DisplayName`,
   `InstallLocation`) for entries containing "Kingdom Come".
4. **Conventional locations** — on every ready fixed drive: `SteamLibrary\steamapps\common\KingdomComeDeliverance`,
   `Steam\steamapps\common\KingdomComeDeliverance`, `Games\Kingdom Come Deliverance`, `GOG Games\Kingdom Come Deliverance`.
5. **Manual selection** — root game folder, `Bin\Win64`, `Bin\Win64MasterMasterEpicPGO`, `KingdomCome.exe`, or a folder
   containing the game as a direct child; drag-and-drop in the GUI uses the same `ResolveManualPath`.

## Validation rules

A candidate is accepted only if **all** hold:
- `Bin\Win64\KingdomCome.exe` **and** `WHGame.dll` exist (or the Epic folder `Bin\Win64MasterMasterEpicPGO`);
- the full game structure is present (`Data` folder plus `Engine`/`Localization`); a bare transferred `Win64` copy is
  rejected with the explicit reason "Folder structure is incomplete … looks like a transferred Bin\Win64";
- the path is not an excluded reference/test directory. Built-in exclusions: any path containing an `AMD-Reference` or
  `NVIDIA-Reference` directory segment; additional excluded roots come from settings and the app data directory.

Candidates that fail are not silently dropped — `GameDetectionResult.Rejected` records path, reason and source, and the
CLI lists incomplete/transferred copies it refused.

## Version and compatibility

| Evidence | Result |
|---|---|
| Steam `buildid 22623230` | version 1.9.8, **Supported** — "Steam build 1.9.8 (buildid 22623230) — KCDDLSS 2.0.5 target, verified by SHA-256 and hardware tests" |
| `WHGame.dll` SHA-256 `cf9f6dc3…81aa` or `KingdomCome.exe` SHA-256 `cde5c7d0…ca73` (both verified on two independent Steam installations) | version 1.9.8; if platform is not Steam → **Experimental** (GOG/Epic are experimental per KCDDLSS upstream) |
| Recognised 1.9.8 binaries but platform unknown | Experimental |
| Any other build (file version parsed from the PE, e.g. 1.9.7.0 on some builds) | **Unknown** — installation is refused with `Unsupported(4)` |
| Path or name matches Kingdom Come: Deliverance II / `KingdomComeDeliverance2` / App ID 1771300 | flagged `IsSecondGame`, **Unsupported**, rejected |
| Nothing found | `--detect` exits `3` |

The detected installation is keyed by a short SHA-256 of the normalized game root (`installKey`); manifests and backups
are stored per install key, so two installations of the game on one PC never share state.

## Tests

`DetectionTests` (VDF parsing incl. legacy/escaped/malformed, ACF parsing, complete Steam build, transferred
`Win64` rejection, KCD2 rejection, reference exclusion, manual path forms, unknown build, non-Steam build).
Integration test `GameDetector_IsUsedForManualResolution_AndReferenceExclusionIsEnforced` verifies an `AMD-Reference`
game-like folder is rejected and an unrecognised build cannot be installed.
