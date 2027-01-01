## Summary

<!-- What does this pull request change and why? -->

## Type of change

- [ ] Bug fix
- [ ] Feature / improvement
- [ ] Documentation / localization
- [ ] Build, tooling or CI

## Checklist

- [ ] `powershell -ExecutionPolicy Bypass -File tools\test.ps1` passes locally.
- [ ] `powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1` passes locally.
- [ ] No game files, third-party binaries/archives, neural weights, personal paths, logs or secrets are included.
- [ ] No GPL/LGPL code was copied into this MIT repository.
- [ ] Frame Generation remains disabled; NVIDIA profiles never set `NgxDll`; backend isolation is preserved.
- [ ] New profiles/components were added as data in `profiles/catalog.json` / `manifests/components.json` with tests.
- [ ] Documentation (`README*`, `docs/`, `CHANGELOG.md`, `PROJECT_STATE.md`) updated for user-visible changes.
- [ ] I did not claim hardware support or performance without measurable evidence.

## Testing performed

<!-- Which OS, .NET SDK, tests or hardware were used? Do not include personal paths. -->

## Related issues

<!-- Closes #... / Relates to #... -->
