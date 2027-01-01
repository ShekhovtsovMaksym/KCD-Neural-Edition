# KCD Neural Edition — START HERE

**Version 0.1.0-alpha.4** · Windows x64 · .NET 10 LTS · WPF + CLI · MIT
Status: **public alpha — repository and Release `v0.1.0-alpha.4` are published on GitHub (Latest, alpha status); GitHub
Actions build/tests/release-preparation are green.**

KCD Neural Edition is a free, open-source installer and manager that adds modern upscaling (and, on AMD, neural
rendering) to **Kingdom Come: Deliverance** (2018, Steam 1.9.8, DX11):

- **NVIDIA GeForce RTX 20+** → native NVIDIA DLSS Super Resolution / DLAA via **KCDDLSS 2.0.5** (hardware verified on
  RTX 3070).
- **AMD Radeon RDNA 2+** → **AMDNR 0.3.5.8.32 + Mochi 0.1.1 + FSR 4.1.2** (hardware-verified on Radeon RX 9070 with
  the alpha.3 installer, owner test 2027-01-01; software tested with real archives).
- **Frame Generation is always OFF.** No third-party binaries, model weights or game files are bundled.

## For players

1. Download the latest EXE from [Releases](https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition/releases).
2. Start it, confirm the detected game / GPU / display and recommended profile on the Dashboard, press **Quick Install**
   and confirm. If AMD Neural weights are missing the app offers **Install FSR Only / Import Neural Model... / Cancel**
   before any download.
3. Launch the game, check Options → Advanced Graphics, then run **Diagnostics** to reach *Runtime Verified*.
4. Everything is reversible: Backup & Restore → *Restore original game*.

User guide: [README.md](README.md) (also [README.ru.md](README.ru.md), [README.fr.md](README.fr.md)).

## For developers and AI agents

Read in this order: `AGENTS.md` → `PROJECT_STATE.md` → `NEXT-AGENT-START-HERE.md` → relevant `docs/` pages.

```powershell
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1      # environment + portability + build + tests
powershell -ExecutionPolicy Bypass -File tools\build.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1            # 171 non-GUI tests, no game/GPU/internet needed
powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1         # 9 FlaUI GUI tests (when prerequisites exist)
powershell -ExecutionPolicy Bypass -File tools\publish.ps1         # EXE + portable + test packs + SBOM + SHA256SUMS
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
```

Version single source: `Directory.Build.props` → `KcdNeuralVersion` (generates `AppInfo.Version`, EXE metadata, artifact
names, SBOM, docs checks). Do not hardcode versions in code/scripts.

## Documentation map

| Document | Content |
|---|---|
| `PROJECT_STATE.md` | Current state, hardware statuses, architecture decisions, next actions |
| `NEXT-AGENT-START-HERE.md` | Minimal hand-over for the next developer / AI agent |
| `CHANGELOG.md` | Release history (alpha.1 → alpha.3) |
| `AGENTS.md` | Working agreement and non-negotiable rules |
| `docs/DEVELOPMENT-SETUP.md` | Environment setup on a clean Windows PC |
| `docs/BUILDING-FROM-SOURCE.md` | Restore, build, test, publish, verify |
| `docs/HARDWARE-TESTING.md` | How hardware tests are performed and reported honestly |
| `docs/AMD-SETUP.md`, `docs/NVIDIA-SETUP.md` | Backend-specific setup and verification |
| `docs/01-architecture.md` … `docs/23-roadmap.md` | Architecture, installer, components, detection, AMD/NVIDIA, profiles, backup, diagnostics, testing, release, security, portability, roadmap |
| `docs/LICENSE-AUDIT.md`, `docs/DISTRIBUTION-POLICY.md`, `docs/DEPENDENCIES.md` | Licensing, distribution, dependencies |
| `docs/18-nvidia-hardware-testing.md`, `docs/19-amd-hardware-testing.md` | Public hardware-testing summaries |
| `docs/15-github-publication.md`, `docs/PUBLICATION-CHECKLIST.md` | Repository/release publication process and checklist |
| `docs/screenshots/`, `docs/branding/` | Screenshots of the real application and original branding |

## Bottom line

- Application logic is unchanged from alpha.3; alpha.4 records the owner's hardware confirmation of AMD RX 9070 and
  publishes the alpha as the latest visible GitHub Release (not a stable release).
- 171 non-GUI tests cover the engine; 9 FlaUI GUI tests cover the real application process when the required fixture
  archives/game binaries are available.
- Radeon RX 9070 is HARDWARE VERIFIED with this installer (owner report 2027-01-01; detailed logs pending archive);
  other Radeon models remain EXPERIMENTAL. DLSS 5 Neural Rendering remains unsupported.
- Public binary Release publication is always a manual, confirmation-gated workflow action; the release workflow never
  publishes automatically.
