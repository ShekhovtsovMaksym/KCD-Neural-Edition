# 01. Architecture

## Goals

One application, one installer, one engine for every supported GPU vendor. KCD Neural Edition separates hardware
detection, compatibility analysis, backend selection, component resolution, transactional installation,
configuration, and runtime verification into layers that are usable from both the WPF GUI and the CLI.

```mermaid
flowchart TD
    A[Hardware Detection<br/>DXGI 1.1 + display APIs] --> C[Compatibility Analysis]
    B[Game Detection<br/>Steam VDF / GOG / Epic / manual] --> C
    C --> D{Graphics Backend Selection}
    D -->|NVIDIA RTX 20+| E[NVIDIA Backend<br/>KCDDLSS 2.0.5 native DLSS/DLAA]
    D -->|AMD RDNA 2+| F[AMD Backend<br/>KCDDLSS + AMDNR 0.3.5.8.32 + Mochi 0.1.1 + FSR 4.1.2]
    D -->|Other| G[No backend: Unsupported]
    E --> H[Component Resolution<br/>manifests/components.json]
    F --> H
    H --> I[Acquisition<br/>official GitHub release / cache / local import / user weights]
    I --> J[Staging with explicit extraction rules + SHA-256]
    J --> K[Conflict Detection by file ownership]
    K --> L[Verified Backup]
    L --> M[Change Plan + Write-Ahead Journal]
    M --> N[Transactional Apply]
    N --> O[Post-install Verification + Install Manifest]
    O --> P[Runtime Verification<br/>KCDDLSS.log + AMDNR logs]
```

## Projects

| Project | Target | Responsibility |
|---|---|---|
| `src/KcdNeuralEdition.Core` | `net10.0` | Pure business logic and models: catalogs (embedded `profiles/catalog.json`, `manifests/components.json`, localization JSON), INI editor, VDF parser, resolution calculator, compatibility analyzer, component resolver, config generator, SHA-256 and path-safety helpers. No GUI or Windows API dependency. |
| `src/KcdNeuralEdition.Diagnostics` | `net10.0` | Log parsers (`KCDDLSS.log`, `OptiScaler.log`, `lmxxf_backend.log`, `dlssnr_mochi010.log`, `amd_bridge.log`), `RunAnalyzer`, privacy sanitizer, sanitized diagnostic ZIP builder. |
| `src/KcdNeuralEdition.Infrastructure` | `net10.0-windows` | Windows integration: DXGI/display detection, Steam/GOG/Epic game detection, component downloader/cache (SharpCompress), conflict detector, backups, transactional `InstallationService`, logger, settings/paths, `KcdNeuralEngine` composition root. |
| `src/KcdNeuralEdition.Cli` | `net10.0-windows` | `CliParser`, `CliRunner` (also hosted inside the GUI EXE), standalone `kcdne.exe` for development. |
| `src/KcdNeuralEdition.App` | `net10.0-windows` WPF | Dark-theme MVVM desktop application. Single-file self-contained `KcdNeuralEdition.exe`. With arguments it runs the CLI instead of opening a window. |
| `tests/...` | xUnit | Unit (85), Integration (25), EndToEnd (5) tests. |

## Key decisions

### D1. Business logic independent from the GUI and from the machine
**Problem:** the installer must run in the GUI, in the CLI, in CI and in tests without an installed game or a GPU.
**Decision:** Core contains no Windows calls; Infrastructure receives seams (`hardwareProvider`, `GameResolverOverride`,
`downloadOverride`, `knownHashes`, `GameProcessGuard.SimulateRunning`) so tests run against temporary game folders and
synthetic verified archives. No user paths or drive letters are hardcoded; data lives in `%LOCALAPPDATA%\KCD-Neural-Edition`
(or `data\` next to the EXE in portable mode) and can be redirected with `KCDNE_DATA_DIR`.

### D2. Embedded catalogs with file copies at the repository root
**Problem:** manifests and profiles must be reviewable in Git and available at runtime without a fragile relative path.
**Decision:** `profiles/catalog.json`, `manifests/components.json` and `resources/localization/*.json` are embedded into
`KcdNeuralEdition.Core` as manifest resources. There is one source of truth; tests validate them on every run.

### D3. Backend isolation
**Problem:** mixing AMDNR/OptiScaler or an `NgxDll` provider with NVIDIA DLSS is the most common way to get a silent
fallback. **Decision:** profiles declare their backend; manifests declare hardware tags; the resolver only ever returns
components for the active backend; `ConfigGenerator` refuses `NgxDll` outside AMD profiles; the installer removes the
other backend completely before installing a new one; `VerifyAsync` fails if a manifest contains files from both
backends; `RunAnalyzer` marks a forced `NgxDll` under an NVIDIA profile as a fallback failure.

### D4. Frame Generation is forbidden by policy
Manifest/profile validation rejects any profile with Frame Generation enabled; the KCDDLSS `FrameGeneration` folder is
not in the extraction rules; `FrameGeneration = 0` and `FrameGen.Enabled = false` are enforced; the analyzer reports
frame generation activity as a failure.

### D5. Single output EXE for GUI and CLI
`KcdNeuralEdition.App` references `KcdNeuralEdition.Cli`. `Program.Main` dispatches to `CliRunner` when arguments are
present and starts WPF otherwise. The published single-file EXE is both the desktop application and
`KcdNeuralEdition.exe --detect` etc. — the same binary users download for the GUI.

### D6. Honest verification ladder
`Installed` (files present) → `Configured` (manifest + config verified statically) → `Runtime Verified` (evidence in
game logs). UI and CLI never report a profile as working just because a DLL exists on disk.

### D7. Per-user data layout

```text
%LOCALAPPDATA%\KCD-Neural-Edition\      (or <EXE dir>\data\ when portable.flag exists)
├── settings.json
├── logs\app.log
├── cache\components\<component-id>\<archive>
├── downloads\                          (optional pre-placed official archives)
├── installs\<installKey>\
│   ├── install-manifest.json           (installed files, hashes, pre-state, backups, components, profile)
│   └── journal.json                    (only while a transaction is in progress)
├── backups\<installKey>\<backupId>\
│   ├── backup-manifest.json            (machine, GPU vendor, game root, file hashes)
│   └── files\...
├── staging\<installKey>\<runId>\        (removed after success/failure)
└── diagnostics\*.zip                   (sanitized exports only)
```

`installKey` is a short SHA-256 of the normalized game root path, so different game installations never share manifests
or backups. Backups are additionally bound to machine name and GPU vendor at restore time.

### D8. Failure model
Every public service returns structured result objects with an explicit `ExitCodes` value; exceptions are caught at the
boundary, logged, and converted into results. Installation errors roll back and return `RolledBack = true`. The CLI
maps results to documented exit codes; the GUI shows the message and refreshes state.
