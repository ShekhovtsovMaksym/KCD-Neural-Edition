# AMD Neural Runtime Comparison (research)

Date: 2026-12-29. Target: AMD Radeon RX 9070 (RDNA 4, 16 GB), Kingdom Come: Deliverance DX11 via KCDDLSS 2.0.5 +
AMDNR 0.3.5.8.32 + FSR 4.1.2, DX11→DX12 bridge. This document is research and decision rationale, not AMD hardware
verification for this installer.

## Earlier reference configuration (RX 9070, main menu only, private reference integration)

- AMDNR `Alpha0.3.5.8.32` (`AMDNR-v0.3.5.8.32.zip`, 451,275,821 B) + `AMDNR-Mochi-0.1.1-component.zip`
  (126,760,892 B) + user-provided Mochi weights (4 `.bin`, SHA-256 verified) + KCDDLSS 2.0.5 OptiScaler package.
- NR: Before Upscaling, NR resolution 100%, 1 pass, dynamic NR OFF, model interleave OFF, foveated OFF (profile
  `amd-quality`), network 1920×1088, GPU avg ~7.2 ms; foveated ~4.56 ms; After Upscaling ~29.8 ms.
- Known limitation: `AmdModelScale` 85%/70% does not reduce the actual Mochi network size/GPU time (7.158/7.161 ms),
  so Balanced/Performance profiles based on 85/70% are intentionally not offered.

## Additional runtimes researched

| Runtime | Where it comes from (status 2026-12-29) | Licence | Architectures / API | AMDNR integration | RX 9070 compatibility | Variable NR resolution / performance evidence | Decision |
|---|---|---|---|---|---|---|---|
| **Mochi 0.1.1** (`MochizukiNrRuntime.dll`) | `AMDNR-Mochi-0.1.1-component.zip` asset in AMDNR `Alpha0.3.5.8.32` release; author mochizuki0323 (MIT attribution in `Licenses/LICENSE-mochizuki0323.txt`) | MIT-style attribution (Mochizuki licence / FidelityFX FSR1 / RenoDX notices inside archive) | RDNA 4 Direct D3D12 ACO (C-ABI), RDNA 3/2 paths in package; DX12 via bridge | Built-in (`DlssNr.NrBackend=mochizuki`, `MochizukiNrRuntime.dll`) | Verified earlier on RX 9070 in the private reference integration — 7.2 ms before, 4.56 ms foveated | 100% network fixed for offered profiles; 85%/70% ignored; no variable-resolution gain measured | **Keep as the only verified default runtime** (`amd-quality`, `amd-foveated`, `amd-after-upscaling`, `amd-custom`). |
| **lmxxf Neural Runtime 0.4.6.2** | `AMDNR-lmxxf-0.4.6.2.zip` was an asset of older AMDNR releases `Alpha0.3.5.8.30`…`8.29` (not present in `8.32`/`8.31` asset lists). lmxxf's own `dlss5-on-amd-9070xt-porting` is MIT code with distributions on third-party file hosts and no GitHub Release assets. | MIT (lmxxf code, `Licenses/lmxxf_LICENSE.txt` in AMDNR); runtime archives not in latest release | AMD RDNA 2/3/4 (HIP / Vulkan); RX 9070 = RDNA 4 HIP | Requires adding the runtime archive to `AMDNR\` and switching backend; key not documented for the KCDDLSS bridge path | Not tested on RX 9070 here; author reports 9070 XT numbers for a different host/pipeline | No independent KCD measurement; no evidence for KCD variable NR resolution | **Do not ship a profile.** No runtime asset in the pinned AMDNR release, no KCD verification. Candidate for manual experiments only. |
| **Daniel Blanco NeuralHub 0.8.0 / 0.9.0** (`danielblnc/DLSS-NR-on-AMD`) | `NeuralHub_v0.9.0_setup.exe` (30.9 MB) released 2026-11-18 | Custom restrictive licence: personal non-commercial use only; **no redistribution**, no modification/reverse engineering | AMD RX 9000/7000 (RDNA 4/3), RDNA 2 partial; **DirectX 12 games**; requires Windows 11, Adrenalin 26.1.1+, user's own `nvngx_dlssnr.dll` 310.8+ | Separate installer/host with its own overlay; not a drop-in `AMDNR` runtime component in our pinned package | Not tested here; README claims 90–100 FPS at 1080p on RX 9070 XT in DX12 games | Different pipeline (own DX12 host, not KCDDLSS bridge); unknown for KCD DX11 | **Rejected for integration** — non-redistributable licence, separate DX12 host, no KCD/DX11 bridge evidence. Documented as alternative project only. |
| lmxxf standalone / Magpie / OptiScaler ReShade add-on | Not part of AMDNR release assets; separate hosts | MIT code + NVIDIA weights extracted by user | Windows / AMD RDNA 4 | Not our KCDDLSS→NgxDll path | Not tested | No KCD result | **Not integrated**; same reasons as above. |

Sources checked: GitHub API (`repos/3zwr1/AMD-NR---OptiScaler` releases/assets: Alpha0.3.5.8.32 assets are only
`AMDNR-v0.3.5.8.32.zip`, `AMDNR-Mochi-0.1.1-component.zip`, `AMDNR-Launcher-0.3.5.144.exe`, `SHA256SUMS.txt`);
repository README/CHANGELOG/Licenses; `danielblnc/DLSS-NR-on-AMD` README/LICENSE/releases; lmxxf repositories.

## Why no additional profiles were added

- Project rule: do not add profiles/runtimes that are not backed by a real functional difference and verification.
- The latest pinned AMDNR release does not publish `AMDNR-lmxxf-*.zip`; adding a runtime whose download URL is absent
  from the manifest would create a broken profile. Adding a mirror would violate the "official origin only" policy.
- NeuralHub is a separate non-redistributable DX12 host, not compatible with the AMDNR/KCDDLSS DX11→DX12 bridge.
- Neither runtime could be validated for stability/VRAM/GPU time in KCD on physical RX 9070.
- Mochi 0.1.1 remains the verified default; `DlssNr.NrBackend` validation in `ConfigGenerator` intentionally accepts
  only `mochizuki` for now.

## If a tester wants to evaluate lmxxf later (experimental, outside the installer)

1. Obtain `AMDNR-lmxxf-0.4.6.2.zip` from the official AMDNR `Alpha0.3.5.8.30` release and record its SHA-256; do not use
   third-party mirrors.
2. On a copy of the game, overlay it next to the existing `AMDNR\` (do not replace Mochi files), switch the runtime
   selection per AMDNR documentation, keep `FrameGeneration=false`, run the same KCDDLSS/AMDNR log capture, and compare:
   network resolution actually executed, GPU avg ms, VRAM, artifacts, crash stability. Only after a verified KCD
   RX 9070 run would a new component/profile be added to manifests.

## Verdict

| Candidate | Status in KCD Neural Edition alpha.4 |
|---|---|
| Mochi 0.1.1 | **Selected / verified default** (hardware-verified on RX 9070 with this installer by owner test 2027-01-01 and in the earlier reference integration; software tested; detailed logs pending archive) |
| lmxxf 0.4.6.2 | **Researched, not offered** (asset missing in pinned release; no KCD verification) |
| NeuralHub 0.8.0/0.9.0 | **Rejected** (restrictive licence, separate DX12 host, no KCD bridge) |
| Mochi 85%/70% NR resolution | **Not offered** (Mochi ignores it; no functional difference) |
