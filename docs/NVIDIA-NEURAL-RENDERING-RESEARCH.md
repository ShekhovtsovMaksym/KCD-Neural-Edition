# NVIDIA Neural Rendering on GeForce RTX 3070 — Research Report (alpha.2)

Date: 2026-12-29. Author: KCD Neural Edition development. Supersedes the narrower official-support-only conclusion in
`docs/09-neural-rendering.md`. Research was performed from the RTX 3070 test computer using public repositories and
release metadata; no NVIDIA DLL was downloaded, modified, extracted or redistributed.

## 1. Question and definitions

Question: can NVIDIA DLSS 5 Neural Rendering (or an independent neural-rendering implementation of equivalent purpose)
run on this PC's **GeForce RTX 3070 (Ampere, 8 GB, PCI 0x10DE:0x2488)** inside **Kingdom Come: Deliverance (DX11)**
together with native DLSS Super Resolution through **KCDDLSS 2.0.5**, in a way that is license-compliant and honest?

The following concepts are kept strictly separate:

1. **Official NVIDIA hardware support** — which GPU generations NVIDIA supports for DLSS Neural Rendering.
2. **SDK/version support** — what a specific DLSSSDK/NGX runtime exposes.
3. **Third-party Neural Rendering runtime support** — independent reimplementations that run weights on other GPUs.
4. **Theoretical feasibility** — whether the math/storage could run on Ampere.
5. **Practically verified operation** — an observed, reproducible run in this title on this hardware.
6. **Legal public distribution** — whether the project could fetch or ship the needed files lawfully.

## 2. Official NVIDIA position (concept 1)

- DLSS 5 Neural Rendering officially launched 2026-09-03; NVIDIA's supported-hardware list (status December 2026)
  lists **GeForce RTX 50 series / RTX Spark / GeForce NOW**, RTX 40 as "planned, no date", and does **not** list
  RTX 30 (Ampere) or RTX 20. RTX 3070 has an Ampere `sm_86` GPU without native FP8 Tensor Core instructions used by
  the DLSSNR model (FP8/m16n8k32/e4m3x2 class).
- Official DLSS 5 integration is done by game developers inside DX12 titles through the NVIDIA SDK; KCDDLSS 2.0.5 is a
  DX11 DLSS Super Resolution/DLAA client only (`CreateFeature` for SR; no neural-rendering inputs or flags).
- This alone does not prove impossibility of an independent implementation — the rest of this report examines those.

## 3. Researched projects

Metadata fetched from the GitHub API on 2026-12-29 (stars/dates as reported then).

| Project / repository | Version, last release | Licence (metadata) | Target GPUs / API | Minimum requirements | RTX 3070 compatibility | Compatibility with KCDDLSS 2.0.5 / KCD DX11 | Practical test by this project | Decision and reason |
|---|---|---|---|---|---|---|---|---|
| **NVIDIA/DLSS** (`github.com/NVIDIA/DLSS`) | `v310.9.16`, 2026-10-16 | `NOASSERTION` (NVIDIA RTX SDKs License, proprietary; redistribution restricted) | GeForce RTX; DLSS 5 NR officially RTX 50 | Supported NVIDIA GPU + driver + game integration | No official NR support on RTX 30 | SDK samples are DX12; KCDDLSS does not call NR | Not downloaded/extracted | **Rejected for integration** — architecture-gated; proprietary SDK redistribution terms; no DX11 KCD route. |
| **NVIDIA-RTX/Streamline** | `v2.14.16`, 2026-10-16 | `NOASSERTION` (NVIDIA licence) | RTX 20+ for upscaling; DLSS 5 NR as officially supported | Game integration (DX12) | No NR feature exposed for RTX 30 | Not used by KCDDLSS 2.0.5 | Not used | **Rejected** — plugin framework for game developers, not an external DX11 injector. |
| **optiscaler/OptiScaler** (`github.com/optiscaler/OptiScaler`) | latest non-pre release `v0.9.5`, 2026-11-16; repo active 2026-12-29 | **GPL-3.0** | AMD/NVIDIA/Intel; DX11→DX12 bridge (used by AMDNR) | Windows, game with DLSS/FSR/XeSS input | Can host third-party NR runtimes; plain OptiScaler does not include an NR network for NVIDIA | AMD-Reference uses it under AMDNR as NGX provider for KCDDLSS; no NVIDIA DLSS 5 NR integration | Not modified/run for NR | **Not used for NVIDIA NR** — GPL-3.0 obligations and no NR implementation for NVIDIA; our app stays backend-isolated and does not ship it. Researched for AMD path. |
| **3zwr1/AMD-NR---OptiScaler** (AMDNR) | `Alpha0.3.5.8.32`, 2026-12-15 | **GPL-3.0** (source publication scheduled for v0.3.6; repository root has no source directory today) | AMD Radeon RDNA 2/3/4; DX11→DX12 bridge via OptiScaler | AMD GPU, AMD driver, model weights from own NVIDIA DLL | **No** — AMD-only GPU backends (Direct D3D12 ACO/HIP/Vulkan paths for AMD) | Used by our AMD backend; not an NVIDIA runtime and not usable on RTX 3070 | Already integration-tested on AMD mock + real-archive extraction only | **Rejected for RTX 3070** — not an NVIDIA implementation; no Ampere FP8 execution path. |
| **danielblnc/DLSS-NR-on-AMD** / NeuralHub | `v0.9.0`, 2026-11-18 (`NeuralHub_v0.9.0_setup.exe`) | Custom proprietary-style licence: personal, non-commercial use only; **no redistribution**, no modification/reverse engineering | AMD RX 9000/7000 (RDNA 4/3), RDNA 2 partial; DirectX 12 games | Windows 11, DirectX 12 game, Adrenalin 26.1.1+, user's own `nvngx_dlssnr.dll` 310.8+ | **No** — AMD GPU kernels only | DX12 host, not KCDDLSS/DX11 | Not downloaded/installed | **Rejected** — AMD-only and non-redistributable licence; cannot be bundled or automated. |
| **lmxxf/dlss5-on-amd-9070xt-porting** | 0.46.1 (2026-11-08) per README; no GitHub Release assets; repository MIT (code) | MIT (own code); distributions via Quark/Gofile; weights from user's DLL | AMD RDNA 4 (gfx1201/1200); HIP 7; OptiScaler ReShade add-on / Magpie / REFramework host | RX 9070-class AMD GPU | **No** — AMD HIP kernels | AMD-only host; no KCDDLSS route | Not downloaded | **Rejected** for RTX 3070 — AMD-only; interesting for future AMD runtime research (`docs/AMD-RUNTIME-COMPARISON.md`). |
| **lmxxf/DLSS5-RTX-3080-laptop** | repo pushed 2026-12-13; README lists v0.4.0 (2026-11-01), v0.3.0, v0.2.0, v0.1.0; **no GitHub Releases/assets**, downloads via Quark/Gofile | MIT (own patcher/engine); ships a **patched NVIDIA `nvngx_dlssnr.dll`** in release ZIPs (SHA-256 `749dadb…` for v0.4.0) and the 31-block Small model (`Preset 2`) | **GeForce RTX 30 Ampere `sm_86`** (tested by author on RTX 3080 Laptop); host routes: OptiScaler (regular, DX12 games with DLSS/FSR), OptiScaler-REFramework (RE Engine), Magpie window scaler | Ampere RTX 30, Windows, NVIDIA driver with CUDA/PTX JIT, a host (OptiScaler/Magpie); author's model GPU median: 720p 5.6 ms, 900p 8.3 ms, 1080p 11.0 ms; 8 GB VRAM sufficient for Small model | **Technically targets RTX 30** (unverified on this exact 3070) | **No KCDDLSS 2.0.5 integration** — KCDDLSS is a DX11 SR client; this project works via DX12 OptiScaler hooks or Magpie capture; no KCD logs/protocol; Magpie capture of a fullscreen DX11 game with DLSS is not a supported pipeline here | Not run (no official GitHub release assets, only third-party file hosts; not tested on KCD) | **Not integrated** — only community implementation targeting Ampere; unverified on RTX 3070/KCD; uses patched proprietary NVIDIA binary (modification/redistribution prohibited by NVIDIA RTX SDK licence) distributed outside official GitHub releases; no licence-clean way for this installer to fetch or ship it; could only be an opt-in manual experiment, not a verified backend. |
| **wilsjo2/OptiScaler_DLSSNR**, **Dagherbou/OptiScaler_DLSSNR**, **MatheusFerreiraS/OpenNR-OptiScaler** | wilsjo2 pushed 2026-09-13; Dagherbou `v0.2.0-dlssnr` 2026-09-03; OpenNR `v1.0.0-opennr` 2026-12-28 | GPL-3.0 | AMD-focused / generic OptiScaler forks with DLSSNR experiments; DX12 | OptiScaler host | No evidence of RTX 30 Ampere NR support | Not compatible with KCDDLSS 2.0.5 DX11 path | Not run | **Rejected** — forks without RTX 3070 NR verification; GPL obligations; no KCD integration. |
| **dlss5.net / third-party trackers** | checked 2026-12-29 | n/a | — | — | Confirms official RTX 30 = no support, community "forced" attempts have large performance cost | — | — | Reference only (unofficial). |

## 4. Target pipeline feasibility

Desired pipeline: `CryEngine (DX11) → internal render resolution → Neural Rendering → native DLSS SR (KCDDLSS) → HUD → display`.

| Question | Finding |
|---|---|
| Official NVIDIA integration on RTX 3070 | Not supported (hardware generation gated). |
| Independent Ampere implementation | One community project exists (`lmxxf/DLSS5-RTX-3080-laptop`, v0.4.0) using a patched NVIDIA `nvngx_dlssnr.dll` (PTX FP8→f16x2 lowering for `sm_86`) with the 31-block Small model. Author-reported GPU time 11 ms at 1080p; RTX 3070 not tested in this project. |
| API / host requirement | The Ampere community project is delivered for DX12 games through OptiScaler hooks or via Magpie window capture. KCD is DX11 and is driven by KCDDLSS 2.0.5; KCDDLSS does not expose neural-rendering inputs, NGX NR feature creation or a second pass. |
| Before-Upscaling / one pass / VRAM priority | Not demonstrated for KCD. Magpie capture is after the game's output, violates native HUD and minimal-VRAM goals; OptiScaler route has no KCD test. |
| Native DLSS SR preservation | Any OptiScaler/NgxDll path on NVIDIA risks conflicting with the verified native driver NGX path used by our NVIDIA backend. Project rule: never break standard NVIDIA DLSS. |
| Licence-compliant distribution | NVIDIA RTX SDK licence permits object-code use in applications but forbids modifying NVIDIA binaries except permitted SDK source; third-party patched `nvngx_dlssnr.dll` cannot be fetched/shipped by KCD Neural Edition. The project lies on third-party file hosts (Quark/Gofile), with checksums in README only. Weights must come from the user's own DLL. |
| Practical proof in KCD on RTX 3070 | None. No log, no screenshot, no reproducible package from an official GitHub release, no KCDDLSS integration. |

## 5. Decision

1. **NVIDIA DLSS 5 Neural Rendering remains UNSUPPORTED on RTX 3070 in KCD Neural Edition.** The reason is no longer
   just "NVIDIA does not list RTX 30": there is a credible independent Ampere reimplementation, but it is not
   KCDDLSS/DX11-compatible, not verified in KCD on RTX 3070, depends on a modified proprietary NVIDIA DLL distributed off
   GitHub, and cannot be integrated without violating licence/distribution rules and risking the verified native DLSS path.
2. **No fake support** is created: `nvidia-nr-experimental` stays non-installable, `nvidia-dlssnr` stays
   `ManualAcquisitionRequired` with no URL/mirror; no NVIDIA runtime is downloaded or bundled.
3. **Do not call any analogue "DLSS 5"**: if a future independent algorithm is integrated, it will be named by its own
   project name (for example "lmxxf Ampere NR") and clearly marked Experimental/Unverified.
4. **Standard NVIDIA DLSS/DLAA path is unchanged and verified** (RTX 3070 matrix in `docs/18-nvidia-hardware-testing.md`).

## 6. What would make integration revisitable

- lmxxf (or another project) publishes a reproducible official release with licence terms that allow third-party use
  without shipping modified NVIDIA binaries (or a clean reverse-engineered engine without NVIDIA code), supporting
  DX11/OptiScaler-style NGX interception **and** KCDDLSS 2.0.5;
- independent RTX 3070 test evidence in KCD showing Before-Upscaling single pass, VRAM usage, stability and no fallback;
- explicit licence review allowing the packaging mode used by this MIT project.

## 6.1 Re-check 2027-01-01: DLSS 5 NR on RTX 50 and RTX 40

- **Official support unchanged:** NVIDIA's DLSS supported-hardware table still marks DLSS 3D-Guided Neural Rendering
  (DLSS 5) only for GeForce RTX 50 series (plus RTX Spark / GeForce NOW). RTX 40 is **not** officially supported;
  NVIDIA says official RTX 40 support is planned after RTX 50 optimisation, with no release date. RTX 30/20 are not
  supported.
- **Community RTX 40 mods exist, but are not a lawful integration path:** they rely on a leaked `nvngx_dlssnr.dll`
  (e.g. from NBA 2K27, 310.9.16) patched for Ada, or similar modified NVIDIA binaries/weights distributed outside
  official GitHub releases (third-party file hosts / Discord). Typical projects: DLSS 5 Autopilot, M0 Mod Menu,
  RTX Remix/Uncle Burrito patches, OptiScaler-DLSSNR forks. They target DX12 games with DLSS/FSR, modify NVIDIA's
  proprietary binary and have no licence permission from NVIDIA.
- **RTX 50 does not automatically mean KCD1 support:** DLSS 5 NR is integrated by game developers through NVIDIA's SDK
  in supported DX12 titles. Kingdom Come: Deliverance (2018) is a DX11 game with KCDDLSS, and KCDDLSS 2.0.6 (latest
  upstream, 2026-12-30) remains DLSS Super Resolution / DLAA only (fixes only; no NR support). The public NVIDIA/DLSS
  GitHub release v310.9.16 ships only the DLSS Super Resolution SDK demo (`ngx_dlss_demo_windows.zip` contains
  `nvngx_dlss.dll`), not `nvngx_dlssnr.dll` or its proprietary weights.
- **Decision for alpha.3/alpha.4:** DLSS 5 Neural Rendering is **not integrated** for any GPU (RTX 50, RTX 40, RTX 30 or RTX 20).
  Adding it would require leaked/modified proprietary NVIDIA files from unofficial sources, breach NVIDIA RTX SDK
  licence restrictions, and could not be tested or labelled honestly on this project's hardware. `nvidia-dlssnr` stays
  `ManualAcquisitionRequired` with no URL and `nvidia-nr-experimental` stays non-installable. Revisit only if NVIDIA
  publicly releases the DLSS 5 NR runtime/SDK with clear redistribution and download terms and a supported DX11 route
  for KCD1 exists.

## 7. References

- NVIDIA/DLSS — https://github.com/NVIDIA/DLSS (v310.9.16, 2026-10-16)
- NVIDIA-RTX/Streamline — https://github.com/NVIDIA-RTX/Streamline (v2.14.16, 2026-10-16)
- OptiScaler — https://github.com/optiscaler/OptiScaler (v0.9.5, 2026-11-16, GPL-3.0)
- AMDNR — https://github.com/3zwr1/AMD-NR---OptiScaler (Alpha0.3.5.8.32, 2026-12-15, GPL-3.0)
- DLSS-NR on AMD / NeuralHub — https://github.com/danielblnc/DLSS-NR-on-AMD (v0.9.0, 2026-11-18)
- lmxxf AMD port — https://github.com/lmxxf/dlss5-on-amd-9070xt-porting (0.46.1, 2026-11-08, MIT)
- **lmxxf Ampere port — https://github.com/lmxxf/DLSS5-RTX-3080-laptop (v0.4.0, 2026-11-01, MIT code; modified NVIDIA DLL in packages)**
- wilsjo2 / Dagherbou / MatheusFerreiraS OptiScaler NR forks (GPL-3.0), checked 2026-12-29
- KCDDLSS — https://github.com/qahtni/kcd1-dlss (v2.0.5, 2026-12-27, The Unlicense)
- Earlier private RTX 3070 DLSS SR/DLAA hardware runs (raw evidence is not part of this repository)
