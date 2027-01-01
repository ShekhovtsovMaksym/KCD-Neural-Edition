# Publication Checklist (before any public binary Release)

The public source tree is prepared in the local `main` branch for
<https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition>; GitHub publication, Actions verification and the Draft
Release are pending authentication. Publishing a public **binary GitHub Release** additionally requires the owner's
explicit decision; until then a prepared release stays in Draft.

## Preconditions

- [ ] Independent audit / maintainer review completed; findings addressed or explicitly accepted by the owner.
- [ ] Owner explicit decision to publish the binary Release (the source repository is already public).
- [ ] Version tag matches `KcdNeuralVersion` in `Directory.Build.props` (`v0.1.0-alpha.3`); alpha/beta/rc are
      published as pre-releases.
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

- `KCD-Neural-Edition-v0.1.0-alpha.3-win-x64.exe` — self-contained single-file EXE (no .NET install needed).
- `KCD-Neural-Edition-v0.1.0-alpha.3-portable.zip` — EXE + `portable.flag` + README/CHANGELOG/licenses.
- `KCD-Neural-Edition-v0.1.0-alpha.3-sbom.json` — SBOM.
- `SHA256SUMS.txt` — SHA-256 of the assets.
- `RELEASE-NOTES.md` — English release notes.

Not attached publicly: `*-amd-test.zip`, `*-nvidia-test.zip` (internal hardware-testing packs, available only as CI
workflow artifacts / local publish output).

## Never publish

Game exe/dll/resources/saves, reference game copies, backups, logs, diagnostic archives, `*.bin` weights,
`nvngx_dlssnr.dll`, `nvngx_dlss*.dll`, KCDDLSS/AMDNR/OptiScaler/FidelityFX/XeSS archives/binaries, personal paths,
machine names, secrets. `verify-release.ps1` blocks these; never bypass it.

## Honest statements required in Release notes/README

- Alpha pre-release; not affiliated with Warhorse/Deep Silver/NVIDIA/AMD/Intel/component authors.
- AMD backend: software tested with real archives; physical RX 9070 re-test with this installer pending.
- NVIDIA DLSS 5 Neural Rendering UNSUPPORTED and not offered; no NVIDIA runtime distributed.
- Frame Generation always OFF. Update check is opt-in/report-only. EXE unsigned (SmartScreen possible).

## After publication

- [ ] Verify GitHub Actions runs green (build, tests, manual release-preparation).
- [ ] Verify uploaded asset SHA-256 matches `SHA256SUMS.txt`; Release is marked pre-release.
- [ ] Record physical AMD RX 9070 results when available and update statuses/docs.
