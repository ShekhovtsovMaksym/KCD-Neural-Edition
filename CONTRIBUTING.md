# Contributing to KCD Neural Edition

Thank you for considering a contribution. This project is an installer/manager — it never ships third-party binaries,
model weights, game files, saves or reference installations. Please keep that rule in every contribution.

## Ways to contribute

- **Bug reports**: open an issue using the Bug Report template with the output of `KcdNeuralEdition.exe --diagnose`
  and, if helpful, a sanitized diagnostic archive (`--diagnose --output report.zip`). Never attach game files, weights,
  user logs with personal paths or backups.
- **Compatibility reports**: use the Compatibility Report template (GPU model, driver version, display resolution,
  profile used, and the Diagnostics result).
- **Hardware testing**: NVIDIA RTX 20/40/50 and AMD RDNA 2/3/4 reports are welcome. See `docs/HARDWARE-TESTING.md`.
  AMD RX 9070 regression testing of this installer is still pending; follow `docs/AMD-SETUP.md`.
- **Code**: follow `AGENTS.md` (architecture, rules) and the conventions in `docs/22-development-environment.md`.
- **Translations**: add/fix `resources/localization/{en,ru,fr}.json`; key sets must stay identical (unit test enforces).
- **Documentation**: clear English is the primary public language; keep Russian/French READMEs in sync.

## Development workflow

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git
cd KCD-Neural-Edition
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
```

1. Fork / branch from `main`; one logical change per commit; conventional, descriptive commit messages.
2. Business logic belongs in `Core`/`Infrastructure`/`Diagnostics`; GUI and CLI stay thin. No UI strings or Russian text
   in business-logic projects.
3. Never hardcode machine paths, drive letters, user folders, personal names or reference folders. Use `AppPaths`,
   `KCDNE_DATA_DIR` and the test seams described in `docs/13-testing.md`.
4. Any new third-party component/profile must be **data** in `manifests/components.json` / `profiles/catalog.json` with
   real https URL, size, SHA-256, license, dependencies and extraction rules, plus tests. Frame Generation must remain
   disabled; backend isolation must be preserved; NVIDIA profiles must never set `NgxDll`. Components with unclear
   redistribution rights must stay download-only or user-provided.
5. Do not add binary files (`*.exe, *.dll, *.asi, *.7z, *.zip, *.bin, *.log, *.pdb`) to the repository.
   `verify-portability.ps1` fails if you do.
6. Do not paste code from GPL/LGPL projects (OptiScaler, AMDNR components) into this MIT codebase.
7. Do not add trigger-based Release publication to workflows. `release-preparation.yml` stays manual and read-only;
   `publish-release-manual.yml` stays manual with explicit `PUBLISH` confirmation.
8. Update documentation (`docs/`, `CHANGELOG.md`, `PROJECT_STATE.md`) in the same change when behaviour changes.

## Commit checklist

- [ ] `tools/test.ps1` passes (all suites).
- [ ] `tools/verify-portability.ps1` passes.
- [ ] No personal data, absolute local paths, machine names, screenshots with user profile paths, logs or secrets in diff.
- [ ] No performance or hardware-compatibility claims without reproducible evidence and an honest label.
- [ ] `CHANGELOG.md` updated for user-visible changes.

## Code of conduct

See [CODE_OF_CONDUCT.md](CODE_OF_CONDUCT.md). Be respectful, constructive and honest about results. Do not overstate
compatibility or performance. Harassment or piracy (sharing game files, weights or proprietary DLLs) is not acceptable.
