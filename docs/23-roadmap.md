# 23. Roadmap

## v0.1.0-alpha.1 (this stage) — READY FOR INDEPENDENT AUDIT / READY FOR AMD REGRESSION TESTING

- Unified installer/manager (WPF GUI + CLI) for NVIDIA GeForce RTX (native DLSS/DLAA via KCDDLSS 2.0.5) and AMD Radeon
  (AMDNR 0.3.5.8.32 + Mochi 0.1.1 + FSR 4.1.2).
- Transactional engine with verified backups, journal, rollback, repair, uninstall, conflict detection and adoption.
- Diagnostics from game logs with honest verification ladder; sanitized diagnostic export; EN/RU/FR; 116 automated tests.
- NVIDIA DLSS verified on RTX 3070; DLSS 5 Neural Rendering research documented as unsupported on RTX 30.
- Release artifacts, SBOM, AMD regression test pack, CI workflows, local Git repository.

## Before stable 0.2.0

1. **AMD RX 9070 regression test** — owner-confirmed on 2027-01-01: the alpha.3 installer works on physical RX 9070
   (HARDWARE VERIFIED; archive detailed profile/driver logs in `docs/19-amd-hardware-testing.md` when available).
2. **Independent audit** of code, licensing (`docs/LICENSE-AUDIT.md` open questions) and distribution.
3. **Community hardware reports**: RTX 20/40/50, RX 7000/6000; update compatibility labels and measured resolutions.
4. **Gameplay benchmarks** (optional, clearly labeled) instead of main-menu observations only.
5. **In-game menu automation** for verifying Advanced Graphics row changes end-to-end; manual steps documented in the meantime.
6. **Code signing** of the release EXE with a real certificate.
7. **UI polish**: drag-and-drop game folder onto the Settings page (currently path picker/manual), keyboard shortcuts
   navigation, per-profile live resolution preview when the display changes.

## Ideas beyond 0.2.0

- **Intel XeSS backend** (KCDDLSS OptiScaler package or native XeSS) if a licence-compliant, hardware-tested path is found.
- **NVIDIA DLSS 5 Neural Rendering** if NVIDIA extends official support beyond RTX 50 (RTX 40 is "planned, no date"
  as of December 2026) and a licence-compliant integration route for DX11 games appears; the architecture already reserves
  `nvidia-dlssnr` / `nvidia-nr-experimental`.
- **Additional KCDDLSS presets** (letter presets E–O) as an advanced NVIDIA option if upstream exposes them in `KCDDLSS.ini`.
- **Update notifications** (offline-safe, no telemetry: user-triggered check of official GitHub releases only).
- **Additional languages** (German, Spanish, Polish, etc.) using the existing JSON localization pipeline.
- **More games** are out of scope for the "KCD" product identity; the engine is game-specific by design (KCDDLSS,
  AMDNR, game build stamps).
