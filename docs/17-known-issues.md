# 17. Known Issues and Limitations (alpha.4)

## Product limitations

1. **NVIDIA DLSS 5 Neural Rendering is UNSUPPORTED by this project.** Official support targets GeForce RTX 50; RTX 30/20
   is not supported. Independent community ports for Ampere exist (patched NVIDIA DLL distributed via third-party file
   hosts, DX12/OptiScaler or Magpie hosts) but are not KCDDLSS/DX11 compatible, not verified in KCD, and not
   licence-clean for this installer. No NVIDIA neural runtime is downloaded or bundled; `nvidia-nr-experimental` stays
   non-installable. Research: [NVIDIA-NEURAL-RENDERING-RESEARCH.md](NVIDIA-NEURAL-RENDERING-RESEARCH.md).
2. **AMD RX 9070 installer run is owner-confirmed.** The alpha.3 installer worked on physical Radeon RX 9070 hardware
   (owner report, 2027-01-01) — status HARDWARE VERIFIED; detailed profile/driver logs are not yet archived. The AMD
   backend is also SOFTWARE TESTED: integration tests, real official-archive install/verify/uninstall in software
   (3,260 files), GUI AMD-mock preflight/cancel flows and the earlier reference integration evidence. See
   [HARDWARE-TESTING.md](HARDWARE-TESTING.md) and [19-amd-hardware-testing.md](19-amd-hardware-testing.md). Other Radeon
   models remain experimental and are not guaranteed.
3. **AMD hardware coverage caveat.** Earlier NR timings (~7.2 ms before, ~29.8 ms after, ~4.56 ms foveated) are RX 9070
   main-menu measurements from the separate reference integration, not from this installer. Other Radeon models are
   experimental and not guaranteed.
4. **Mochi 0.1.1 ignores NR Resolution < 100%.** NR 85%/70% keep the network at 1920×1088; no fake Balanced/Performance
   profiles are offered. Foveated NR is the real lighter option. Additional runtimes (lmxxf 0.4.6.2, NeuralHub) are
   researched in [AMD-RUNTIME-COMPARISON.md](AMD-RUNTIME-COMPARISON.md) but not offered without hardware verification
   and an official asset in the pinned AMDNR release.
5. **Mochi internal network resolution 1920×1088** at 1080p render size (8-row alignment padding); KCDDLSS I/O remains
   1920×1080.
6. **No arbitrary custom DLSS render scale.** KCDDLSS 2.0.5 supports DLAA, UltraQuality, Quality, Balanced, Performance,
   UltraPerformance, Auto/Native; `nvidia-custom` combines those with Preset/Sharpness and advanced KCDDLSS keys.
7. **Render sizes other than 1920×1080 are factor-table estimates** until confirmed in logs on that display. Measured at
   1920×1080: Quality 1280×720, Balanced 1114×626, Performance 960×540, UltraPerformance 640×360, UltraQuality 1594×896,
   DLAA 1920×1080.
8. **AMDNR 0.3.5.8.32/Mochi source availability is an open licensing question.** Repository is GPL-3.0; upstream README
   says source publication is scheduled for v0.3.6; the pinned release is binary-only. KCD Neural Edition never
   redistributes them. See [LICENSE-AUDIT.md](LICENSE-AUDIT.md).
9. **The EXE is unsigned.** SmartScreen may warn. Verify `SHA256SUMS.txt`. Signing hooks await a real certificate.
10. **Gameplay performance not benchmarked.** NVIDIA tests are real main-menu runs with KCDDLSS logs; no FPS or
    frame-time claims beyond the status line/log. Long gameplay, VRAM leak and scene-transition testing not measured.
11. **Update check is report/skip only.** It never downloads or installs updates automatically and ships no live feed
    URL; the user configures a feed. Automated component update application is not implemented by design.
12. **No Intel/GTX backend.** Intel GPUs, GeForce GTX 10/16 and older AMD cards are Unsupported.
13. **Game support:** Steam 1.9.8 (buildid 22623230) Supported; GOG/Epic Experimental (upstream); other builds Unknown,
    installation blocked. Kingdom Come: Deliverance II Unsupported (never touched).
14. **Free-space / locked-file / access-denied paths:** covered by code checks/tests (destination-directory failure,
    backup missing, junction refusal, offline, corrupt archive); no automated test creates a nearly full volume or an
    ACL-denied folder on the real drive. Fault injection tests cover apply failure + rollback.
15. **Single display detection** for resolution (primary display via EnumDisplaySettings; DXGI adapter display counts are
    read). Multi-monitor per-display resolution selection is not implemented.
16. **Localization scope:** GUI EN/RU/FR live switching; CLI output and diagnostic details remain English (status enums
    are machine-readable).
17. **Display/DPI matrix physically tested only at 1920×1080 (100%) and resized 1024×640.** 1366×768, 1440p, 4K and
    125–200% DPI were not physically tested (layout is DPI-independent WPF + work-area clamp/ScrollViewer).
18. **GUI automation gaps:** 9 FlaUI tests cover the main GUI scenarios, but custom-profile CRUD buttons and the update
    "Skip" button are exercised by service/unit tests rather than individually clicked. UI tests skip gracefully when
    the cached archives or real 1.9.8 binaries are absent (they use isolated copies, never the real game).
19. **Xbox / Microsoft Store version** is not supported (KCDDLSS upstream excludes it).
20. **AMDNR, Mochi weights and NVIDIA DLL redistribution questions remain open** — see [LICENSE-AUDIT.md](LICENSE-AUDIT.md).

## Fixed in alpha.2 (kept for the record)

Rollback deleting reconfigured files; real AMD archive Mochi required-file + duplicate layered path blockers; disabled
Cancel buttons/UI thread freeze; custom overrides ignored by verify/repair/analysis; restore-backup mixed state; stale
logs accepted as RuntimeVerified; no Neural-weight preflight; incomplete recovery mode; rollback without hash check;
hardcoded UI strings; `check-environment.ps1` parse error; missing NVIDIA test pack; version duplication.

## Earlier fixes kept for the record

- WPF `ProgressValue` binding `Mode=OneWay`; `Hashing.Sha256Hex(string)` ambiguity; sanitizer host-before-user order.
- `InstallCoreAsync` temp/journal cleanup on apply failure; `AmdnrLogParser` Multiline + pre/before mapping; CLI JSON
  payload wrapper and language override.
