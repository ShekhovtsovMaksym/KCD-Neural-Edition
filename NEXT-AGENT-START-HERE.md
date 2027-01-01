# NEXT-AGENT-START-HERE — minimal hand-over

You are continuing **KCD Neural Edition** at **0.1.0-alpha.4** in the public GitHub repository
`ShekhovtsovMaksym/KCD-Neural-Edition` (default branch `main`, public; Release `v0.1.0-alpha.4` published as Latest).

## Read first (in this order)

1. `AGENTS.md` — non-negotiable rules (backend isolation, Frame Generation OFF, transactions only, honest verification,
   public repository hygiene, PowerShell/ASCII rules, workflow rules).
2. `PROJECT_STATE.md` — current stage, honest hardware status, architecture decisions, policy, next actions.
3. `docs/DEVELOPMENT-SETUP.md` and `docs/BUILDING-FROM-SOURCE.md` — environment, build, tests, publish.
4. `docs/HARDWARE-TESTING.md`, `docs/NVIDIA-SETUP.md`, `docs/AMD-SETUP.md` — how to reproduce hardware tests.
5. Relevant topic docs under `docs/`; `docs/LICENSE-AUDIT.md` and `docs/DISTRIBUTION-POLICY.md` before touching
   components, manifests or release artifacts.

## Quick start on any Windows PC

```powershell
git clone https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition.git
cd KCD-Neural-Edition
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
```

- Requires Windows x64 and .NET 10 SDK (the script finds `dotnet` via `DOTNET_ROOT`, `PATH` or common locations).
- 171 non-GUI tests need no GPU, no game and no internet; GUI tests (`tools\test-ui.ps1`, 9 FlaUI tests) need a desktop
  session, the real 1.9.8 game binaries for an isolated fixture copy and a cached official `KCDDLSS-2.0.5.7z` and NVIDIA DLSS SDK `ngx_dlss_demo_windows-310.9.1.zip`.
- Version: change only `KcdNeuralVersion` in `Directory.Build.props` (AppInfo/EXE/artifacts follow).
- Publish/verify: `tools\publish.ps1`, then `tools\verify-release.ps1`.

## Current state in one paragraph

171 non-GUI + 9 GUI tests pass when prerequisites exist. RTX 3070: all DLSS modes, DLAA and custom CNN presets were
`RuntimeVerified 8/8` through the alpha.2 installer. AMD: integration and real-archive software tests passed (3,260
files install/verify/uninstall), and the owner confirmed on 2027-01-01 that the alpha.3 installer works on a physical
Radeon RX 9070 (HARDWARE VERIFIED; detailed logs pending archive). NVIDIA DLSS 5 Neural Rendering is UNSUPPORTED and
not offered. Frame Generation is always OFF. Release publication is manual and confirmation-gated
(`publish-release-manual.yml`); public Releases are published by the owner's decision.

## Rules for continuing

- Never commit game files, third-party binaries/archives, neural weights, local logs, backups, personal paths, machine
  names, reference installations or secrets. `tools\verify-portability.ps1` must stay green.
- Do not add push/tag triggers that publish a Release automatically. Do not bypass `verify-release.ps1`.
- If hardware or a feature was not physically verified, label it honestly (`SOFTWARE TESTED`, `EXPERIMENTAL`,
  `EXPECTED COMPATIBLE`, `NOT TESTED`, `UNSUPPORTED`). Do not generalize one GPU model's result to a whole family.
- Open legal questions in `docs/LICENSE-AUDIT.md` stay open until there is evidence; do not declare them resolved.
- When reporting compatibility results, strip personal paths/host names and attach only sanitized diagnostics.
