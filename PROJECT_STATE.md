# PROJECT_STATE — KCD Neural Edition

> Single source of truth for continuing without chat history.
> Version: `0.1.0-alpha.4` (single source: `KcdNeuralVersion` in `Directory.Build.props`).
> Public repository: <https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition> (PUBLIC, default branch `main`).
> Status: public source published; GitHub Actions `build`, `tests` and manual `release-preparation` are green; public
> Release `v0.1.0-alpha.4` is published as **Latest** (alpha status, not a stable release). Previous `v0.1.0-alpha.3`
> pre-release remains available.

## 1. Current stage - alpha.4

- alpha.4 publishes the owner's hardware confirmation that the alpha.3 installer works on a physical **Radeon RX 9070**
  (2027-01-01). AMD RX 9070 status is now **HARDWARE VERIFIED** on this installer (owner report; detailed profile/driver
  logs pending archive). Other Radeon models remain EXPERIMENTAL.
- Version bump only; application logic and manifests are unchanged from alpha.3: `nvngx_dlss.dll` 310.9.1 is downloaded
  directly from NVIDIA's official `NVIDIA/DLSS` v310.9.1 GitHub release (`nvidia-dlss-runtime`); KCDDLSS supplies only
  its Unlicense/MIT files (`KCDDLSS.asi`, `version.dll`, licence texts).
- 171 non-GUI tests pass (Unit 131, Integration 33, EndToEnd 7), including the policy test that every third-party
  component is `redistributable: false` and every download URL points to the official upstream GitHub repository; 9 FlaUI
  GUI tests pass when their prerequisites exist (desktop session, real 1.9.8 game binaries for an isolated fixture copy,
  cached official `KCDDLSS-2.0.5.7z` and `ngx_dlss_demo_windows-310.9.1.zip`).
- Release artifacts for alpha.4 are built locally from the public source with `tools/publish.ps1` and verified with
  `tools/verify-release.ps1`: `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe`, `-portable.zip`, `-sbom.json`,
  `SHA256SUMS.txt`, `RELEASE-NOTES.md`; internal test packs `-amd-test.zip` / `-nvidia-test.zip` are built too but are
  not public release assets.
- Exact artifact hashes are recorded in `artifacts/SHA256SUMS.txt` locally and in the Release asset digests.

## 2. Hardware status (honest labels)

| Hardware | Technology | Status | Evidence |
|---|---|---|---|
| NVIDIA GeForce RTX 3070 8 GB | DLSS Super Resolution, DLAA (Transformer/CNN presets, all modes) | **HARDWARE VERIFIED** | Real-game main-menu runs through the alpha.1/alpha.2 installers, 1000 frames per run, 0 errors, Diagnostics `RuntimeVerified 8/8`; 1920×1080 display; no gameplay FPS benchmark claimed |
| NVIDIA GeForce RTX 20/40/50 series | DLSS / DLAA | EXPECTED COMPATIBLE — NOT TESTED | KCDDLSS 2.0.5 upstream supports RTX 20+; this project has not run on those GPUs |
| NVIDIA RTX 30 other models | DLSS / DLAA | EXPECTED COMPATIBLE — NOT TESTED | RTX 3070 evidence is not generalized to other models |
| GeForce GTX 10/16, Intel Arc, older GPUs | — | UNSUPPORTED | No backend implemented |
| AMD Radeon RX 9070 16 GB | FSR 4.1.2, AMDNR + Mochi neural rendering (Before/After/Foveated) | **HARDWARE VERIFIED** with this installer (owner hardware test of alpha.3, 2027-01-01) and in the earlier private reference integration (main menu only); **SOFTWARE TESTED** | Owner report: alpha.3 installer works on physical RX 9070; detailed profile/driver logs pending archive. Earlier reference logs are local evidence; installer passed real-archive install/verify/uninstall (3,260 files) and AMD GPU-override E2E/CLI checks |
| AMD Radeon RX 6000/7000, other RX 9000 | FSR 4 / Neural Rendering | EXPERIMENTAL — NOT TESTED | RDNA 2+ candidate per upstream; no physical test by this project |
| NVIDIA DLSS 5 Neural Rendering | — | UNSUPPORTED | Not offered/downloaded/distributed by this project on any GPU |

Frame Generation is OFF in every profile and rejected by validators/tests. Supported game: KCD 1.9.8 Steam
(App ID 379430, buildid 22623230); GOG/Epic are detected as experimental; other builds are blocked; KCD II is rejected.

## 3. Architecture decisions (stable)

- Version single source: `KcdNeuralVersion` → MSBuild-generated `AppInfo.Version/ReleaseTag`; scripts read the XML property.
- Recovery copies: every overwritten file gets a verified rollback copy; rollback restores and hashes it. Journal entries
  reference backup path; corrupt journals are quarantined.
- Layered component staging: staged files are de-duplicated by destination; later dependency order (overlay) wins.
- Stale-log rule: log timestamp must be ≥ manifest `UpdatedUtc` − 2 s; otherwise `NotTested` with explanation.
- Custom overrides persisted in `InstallManifest`; verify/repair/analyze apply them.
- Update check: `UpdateService` + local/HTTPS feed schema 1; report/skip only; no auto-apply; no shipped live URL.
- Repair/rollback/restore run off the UI thread; dialogs expose AutomationIds for deterministic UI automation.

## 4. Public repository policy

- Public tree contains only own source, tests, scripts, catalogs, docs, licenses, original branding and screenshots.
- Machine-specific reports, raw logs, reference installations and local backups stay outside Git (never commit them).
- Workflows: `build.yml` and `tests.yml` run on push/PR; `release-preparation.yml` is manual read-only preparation;
  `publish-release-manual.yml` is manual with `PUBLISH` confirmation and is the only workflow with `contents: write`.
- No automatic publication on tag push. Do not create/publish a public binary Release without the owner's decision.

## 5. Next actions

1. Archive the RX 9070 evidence details when available (driver, display, profiles, sanitized diagnostics) in
   `docs/19-amd-hardware-testing.md` and here.
2. Community compatibility reports for RTX 20/40/50 and RDNA 2/3 via the Compatibility Report issue template.
3. Optional: code signing, gameplay benchmarks with reproducible methodology; physical DPI/4K display matrix.
4. Future research (NOT integrated, owner has RTX 40 and RTX 50 PCs available): OpenDLSS-NR — MIT Vulkan
   reimplementation of the DLSS 5 NR network for RTX 40/50 only, user-supplied weights, no DX11/KCD hook yet. See
   `docs/NVIDIA-NEURAL-RENDERING-RESEARCH.md` §6.2 for theoretical analysis and the minimal experiment plan. Do not
   ship it or call it NVIDIA DLSS 5; weights are user-provided only; no code/manifest/profile changes until the
   experiment and legal checks pass.
5. Keep open licence questions honest (see `docs/LICENSE-AUDIT.md`, re-checked 2027-01-01: AMDNR source availability,
   NVIDIA RTX SDKs License compliance for direct official download, user-side weight extraction, trademarks). All
   third-party components stay download-only/user-provided (`redistributable: false`, enforced by a unit test); do not
   add binaries to Git or release artifacts. Newer upstream releases (KCDDLSS 2.0.6, AMDNR `v0.3.5.8-Final`) are not
   adopted automatically.

## 6. Verification commands

```powershell
powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
powershell -ExecutionPolicy Bypass -File tools\test.ps1
powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1
powershell -ExecutionPolicy Bypass -File tools\publish.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1
powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
```
