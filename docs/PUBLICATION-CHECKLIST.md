# Publication Checklist (maintainer reference)

The public source repository is <https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition>. Releases `v0.1.0-alpha.3`
(pre-release) and `v0.1.0-alpha.4` (Latest, alpha status) are published. Publishing a new binary GitHub Release always
requires the owner's explicit decision; the manual workflow is `publish-release-manual.yml`.

## Preconditions

- [ ] Independent audit / maintainer review completed; findings addressed or explicitly accepted by the owner.
- [ ] Owner explicit decision to publish the binary Release (the source repository is already public).
- [ ] Version tag matches `KcdNeuralVersion` in `Directory.Build.props` (`v0.1.0-alpha.4`); alpha releases are clearly
      marked as alpha even when published as Latest for visibility.
- [ ] Open legal questions in [LICENSE-AUDIT.md](LICENSE-AUDIT.md) reviewed (AMDNR GPL source availability — upstream
      source publication still pending; NVIDIA RTX SDKs License compliance for downloading NVIDIA's official release
      at the user's request — no redistribution by us; Mochi weight extraction; trademarks).

## Local gates (all must pass on a clean checkout)

- [ ] `tools/verify-portability.ps1` — no personal paths/secrets/binaries/docs leaks; required public structure; workflow
      guards; clean tracked index.
- [ ] `tools/test.ps1` — 171/171 non-GUI tests.
- [ ] `tools/test-ui.ps1` — 9/9 GUI tests when the desktop/game fixture/archive prerequisites exist (skip gracefully
      otherwise; not run on hosted CI).
- [ ] `tools/publish.ps1` — artifacts generated from tracked public source only.
- [ ] `tools/verify-release.ps1` — presence, SHA-256, SBOM, ZIP whitelists/no forbidden names or personal paths, EXE
      ProductName/ProductVersion, test pack contents.
- [ ] Clean public clone verified: `git clone`, `tools/start-here.ps1`, `tools/publish.ps1 -SkipTests`,
      `tools/verify-release.ps1`.
- [ ] GitHub Actions on `main` verified green after the latest push (build + tests). Release preparation workflow run
      manually and green.

## Public Release assets (draft first)

- `KCD-Neural-Edition-v0.1.0-alpha.4-win-x64.exe` — self-contained single-file EXE (no .NET install needed).
- `KCD-Neural-Edition-v0.1.0-alpha.4-portable.zip` — EXE + `portable.flag` + README/CHANGELOG/licenses.
- `KCD-Neural-Edition-v0.1.0-alpha.4-sbom.json` — SBOM.
- `SHA256SUMS.txt` — SHA-256 of the assets.
- `RELEASE-NOTES.md` — English release notes.

Not attached publicly: `*-amd-test.zip`, `*-nvidia-test.zip` (internal hardware-testing packs, available only as CI
workflow artifacts / local publish output).

## Never publish

Game exe/dll/resources/saves, reference game copies, backups, logs, diagnostic archives, `*.bin` weights,
`nvngx_dlssnr.dll`, `nvngx_dlss*.dll`, KCDDLSS/AMDNR/OptiScaler/FidelityFX/XeSS archives/binaries, personal paths,
machine names, secrets. `verify-release.ps1` blocks these; never bypass it.

## Honest statements required in Release notes/README

- Alpha status; not affiliated with Warhorse/Deep Silver/NVIDIA/AMD/Intel/component authors.
- AMD backend: hardware-verified on RX 9070 (owner test 2027-01-01) and software tested with real archives; other
  Radeon models experimental.
- NVIDIA DLSS 5 Neural Rendering UNSUPPORTED and not offered; no NVIDIA runtime distributed.
- Frame Generation always OFF. Update check is opt-in/report-only. EXE unsigned (SmartScreen possible).

## After publication

- [x] Verify GitHub Actions runs green (build, tests, manual release-preparation).
- [x] Verify uploaded asset SHA-256 matches `SHA256SUMS.txt`; Release visibility/latest state as intended.
- [x] Record owner RX 9070 result (2027-01-01: alpha.3 installer works) and update statuses/docs; detailed logs pending.
