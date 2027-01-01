# Distribution Policy

This policy governs what may be published in the public GitHub repository and its Releases and what must stay local.
Version: alpha.4 (0.1.0-alpha.4). Source of truth for license facts: [LICENSE-AUDIT.md](LICENSE-AUDIT.md).

## 1. What is published

1. **Repository** — own source code (C#, XAML, JSON catalogs, PowerShell tools, tests), public documentation, original
   icon and branding, license texts of third-party components (texts only), CI workflows and community templates.
   Every tracked file passes `tools/verify-portability.ps1`.
2. **Public Release assets** — built by `tools/publish.ps1` from a clean checkout of the tracked source:
   - `KCD-Neural-Edition-v<version>-win-x64.exe` — own application; bundles only SharpCompress (MIT) and the .NET 10
     runtime (MIT); self-contained, no .NET install needed;
   - `KCD-Neural-Edition-v<version>-portable.zip` — same EXE + `portable.flag`, README files, CHANGELOG, licenses;
   - `KCD-Neural-Edition-v<version>-sbom.json`, `SHA256SUMS.txt`, `RELEASE-NOTES.md`.
   Internal hardware regression packs (`*-amd-test.zip`, `*-nvidia-test.zip`) are CI/local artifacts only and are not
   attached to public Releases. Old versions remain in their own Releases and are never overwritten.
3. **Third-party components** are not in the repository or artifacts. The app downloads them on explicit user action
   from the official GitHub releases pinned in `manifests/components.json` (HTTPS URL, size, SHA-256) and extracts only
   files listed by explicit rules (with their license files). No third-party file hosts or mirrors are used.
   The update check never downloads or installs anything automatically and ships no live feed URL.

## 2. What is never published

- `KingdomCome.exe`, `WHGame.dll`, any game resource, save, or copy of a game installation; local reference
  installations (`AMD-Reference`, `NVIDIA-Reference`), copied game folders, backups from any computer.
- Extracted neural network weights (`*.bin`), `nvngx_dlssnr.dll`, `nvngx_dlssg.dll`, `nvngx_dlss.dll`,
  `KCDDLSS.asi`, `version.dll`, `OptiScaler*.dll`, AMDNR/Mochi archives or payloads.
- Closed components without confirmed redistribution rights; modified NVIDIA binaries; GPL-covered binaries for which
  source-availability is unresolved.
- User logs, diagnostic archives, personal data, machine names, local absolute paths, keys, tokens, certificates.
- Raw hardware-testing evidence, machine-specific reports and internal development/AI notes.

Enforcement: `tools/verify-release.ps1` checks every artifact and every nested ZIP entry against forbidden file names
and text patterns (user paths, local drive paths, secrets), checks SHA256SUMS, SBOM and EXE version metadata;
`tools/verify-portability.ps1` scans sources, scripts, catalogs, workflows, docs and the Git index; `.gitignore` excludes
build outputs, artifacts, binaries, reference folders, logs and secrets. CI never publishes automatically: `release-preparation.yml`
is a manual read-only preparation workflow, and `publish-release-manual.yml` requires a manual dispatch, an existing matching
tag and the literal `PUBLISH` confirmation.

## 3. User-provided components (model weights and optional local imports)

- Mochi 0.1.1 weights are required only for AMD Neural Rendering profiles; the user supplies them from their own copy.
  The app verifies SHA-256/size, copies them locally, never uploads/mirrors them and excludes them from diagnostics.
  Uninstall removes them only if unchanged and originally added by the app.
- `AMDNR\model-tools\dlssnr_extract_model.exe` (from the official AMDNR package) is installed as part of that package
  but is **never executed** by KCD Neural Edition.
- NVIDIA DLSS 5 Neural Rendering is not offered for download (`ManualAcquisitionRequired`, no URL).

## 4. Attribution, notices, names

- `THIRD-PARTY-NOTICES.md`, `docs/LICENSE-AUDIT.md`, `licenses/third-party/*` and license files installed next to
  components preserve author credits. No copyright notice is removed or altered.
- README/app texts state clearly that KCD Neural Edition is an independent installer, not affiliated with or endorsed
  by Warhorse Studios, Deep Silver, NVIDIA, AMD, Intel, OptiScaler, AMDNR, KCDDLSS or Mochi authors; names are used
  descriptively only. The project does not claim to create DLSS/FSR algorithms or neural models.

## 5. Rules for contributions

- Contributions accepted under MIT. Do not paste GPL/LGPL code (including OptiScaler, AMDNR) into this codebase.
- Do not add binary files, weights, game data, logs, personal absolute paths, machine names or real local URLs/secrets.
- Do not add screenshots containing local user paths or other personal data.
- Data about third-party components (official URLs, hashes, license names) is factual metadata and welcome.

## 6. Honest labels

- No unverified performance numbers. Measurements are labeled with hardware, scene (main menu vs gameplay), date.
- Status labels used in README compatibility matrices, `PROJECT_STATE.md` and hardware docs: `HARDWARE VERIFIED`,
  `SOFTWARE TESTED`, `EXPERIMENTAL`, `EXPECTED COMPATIBLE`, `NOT TESTED`, `UNSUPPORTED`.
- NVIDIA DLSS 5 NR is **UNSUPPORTED** by this project (research in `NVIDIA-NEURAL-RENDERING-RESEARCH.md`); additional
  AMD runtimes are **researched, not offered** (`AMD-RUNTIME-COMPARISON.md`); the AMD RX 9070 installer run is
  **HARDWARE VERIFIED** by the owner hardware test report of 2027-01-01 (detailed logs pending archive).
- `0.1.0-alpha.4` is an alpha release published as the Latest GitHub Release for visibility. Public binary Release
  publication always requires the owner's explicit decision.

## 7. Handling license uncertainty

When redistribution rights are unclear, the component is excluded from public artifacts and only referenced as an
official, user-initiated download (or user-imported file). This applies to AMDNR/Mochi (GPL source availability
scheduled for upstream v0.3.6), NVIDIA DLLs, neural weights and community neural-rendering ports. Open questions are
tracked in [LICENSE-AUDIT.md](LICENSE-AUDIT.md); none is declared resolved without evidence.
