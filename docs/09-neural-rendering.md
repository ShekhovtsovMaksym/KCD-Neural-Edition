# 09. Neural Rendering — research report (target: NVIDIA DLSS 5 Neural Rendering on GeForce RTX 3070)

Status: **UNSUPPORTED on GeForce RTX 3070 (Ampere)**. No NVIDIA Neural Rendering runtime was installed, downloaded,
extracted or stubbed. Profile `nvidia-nr-experimental` (NVIDIA-08) is listed honestly as unavailable and is not
installable (`supportsProfile = false`, compatibility `Unsupported`, manifest component `nvidia-dlssnr` is
`ManualAcquisitionRequired` with no URL and `redistributable = false`).

## 1. What DLSS 5 Neural Rendering is

- NVIDIA **DLSS 5** ("DLSS Neural Rendering", 3D-Guided Neural Rendering) is a *generative rendering stage* that adds
  AI-generated lighting and material detail to a game's frames. It is **not** an upscaler: it is separate from DLSS Super
  Resolution, DLAA and Frame Generation (Source: NVIDIA DLSS technology page, `nvidia.com/en-us/geforce/technologies/dlss`;
  NVIDIA ADLR DLSS 5 page, `research.nvidia.com/labs/adlr/DLSS5`).
- DLSS 5 launched on **3 September 2026** (NBA 2K27), with more titles following (e.g. Hogwarts Legacy, War Thunder,
  Where Winds Meet; announced/upcoming: more). It runs locally as a rendering stage inside a game pipeline and is
  implemented by game developers in cooperation with NVIDIA; the setting appears in supported games as "DLSS Neural
  Rendering". (NVIDIA GeForce news: War Thunder DLSS 5, 2026-11-12; NVIDIA DLSS 5 FAQ, 2026-09-03.)
- It is distinct from **DLSS Frame Generation / Multi Frame Generation** (frame insertion), which this project
  permanently disables.

## 2. Which GPU generations are actually supported

Checked against NVIDIA's public DLSS "Supported Hardware" table (status December 2026):

| GPU family | DLSS 5 Neural Rendering | DLSS Super Resolution / DLAA | Notes |
|---|---|---|---|
| GeForce RTX 50 series (desktop & laptop, RTX 5050–5090) | **Yes** | Yes | Requires Game Ready Driver 621.24+ (varies by title: 616.64 / 621.14 / 621.24) |
| RTX Spark PCs | Yes (from 16 Oct 2026) | Yes | NVIDIA's new PC class |
| GeForce NOW Ultimate | Yes (cloud, RTX 5080 rigs) | Yes | not local hardware |
| GeForce RTX 40 series | **No — NVIDIA says support is planned, no date announced** | Yes | not available as of 2026-12 |
| GeForce RTX 30 series (Ampere) | **No — not supported, no plans announced** | Yes | **current test platform: RTX 3070** |
| GeForce RTX 20 series (Turing) | No | Yes | — |
| Radeon / Intel Arc | No official support | No native NVIDIA support | unofficial community workarounds only (AMDNR; see §6) |

The current GPU on this computer is a **GeForce RTX 3070 (Ampere, 8 GB, PCI 0x10DE:0x2488)**. Its driver (NVIDIA 621.47,
32.0.16.2147) is new enough for DLSS 5 in general, but the GPU architecture is explicitly not supported by NVIDIA for
DLSS 5 Neural Rendering. This is an architectural product segmentation by NVIDIA (5th-generation Tensor Cores / RTX 50
class hardware are cited in NVIDIA's DLSS 5 messaging), not a configuration issue that an installer can fix.

## 3. DirectX 11, DX11→DX12 bridge and KCDDLSS

- Kingdom Come: Deliverance is DirectX 11. DLSS 5 runs inside modern game engines that integrate NVIDIA's DLSS 5 SDK
  (DX12 titles at launch). It does **not** run in a DX11 game "out of the box".
- In the earlier reference integration the DX11→DX12 bridge exists inside **AMDNR/OptiScaler**: it intercepts the NGX interface
  that KCDDLSS calls, translates it to D3D12, and runs FSR 4 plus Mochi neural rendering. That bridge is an AMD
  community implementation for RDNA 4.
- **KCDDLSS 2.0.5** (the NVIDIA-native path) only calls NGX DLSS Super Resolution (`CreateFeature`/`EvaluateFeature` with
  DLSS SR parameters). It has no Neural Rendering hooks, no NGX NR feature flags, no U-Net/3D-guide inputs (camera
  matrices, normals, albedo, motion data beyond what DLSS SR consumes) and no swap-chain bridge. It cannot invoke DLSS 5
  NR by itself.
- Therefore on KCD a DLSS 5 NR pipeline could only be attempted through an OptiScaler/AMDNR-style NGX reimplementation
  that has no supported NVIDIA backend on RTX 30.

## 4. Assessment of the target pipeline and the specific questions

Target pipeline:
`CryEngine → Internal Render Resolution → DLSS 5 Neural Rendering → DLSS Super Resolution → Native HUD/UI → Display`

| Question | Finding |
|---|---|
| Official NVIDIA way to integrate DLSS 5 on RTX 3070 | None. Not in NVIDIA's SDK support matrix. |
| Compatible open-source projects | None that officially supports DLSS 5 NR on RTX 30. AMDNR is a community project targeting **AMD** RDNA 3/4 (it emulates the NGX provider and uses extracted model weights on AMD's D3D12 ACO backend); it is not an NVIDIA RTX implementation and does not make NVIDIA's runtime run on Ampere. |
| Ampere limitations | DLSS 5 NR officially requires RTX 50 class hardware; RTX 30 lacks the supported Tensor Core generation and the feature is not exposed to RTX 30 drivers/SDK. 8 GB VRAM would additionally be a practical constraint for a full-resolution generative stage plus DLSS SR at 1080p→4K, but the primary blocker is architectural support, not VRAM. |
| DirectX 11 | No official DLSS 5 NR on DX11. |
| DX11→DX12 bridge required? | Yes for any attempt to provide NR to a DX11 title; neither KCDDLSS nor an NVIDIA-blessed component offers one for NR here. |
| Integration with KCDDLSS | Not possible for NR: KCDDLSS 2.0.5 is a DLSS SR client only. |
| Before Upscaling | Would require the NR stage to run on the internal render resolution inside the game pipeline with depth/normal/guide inputs — no supported NVIDIA route exists on RTX 30; AMDNR does this on AMD (Mochi Before Upscaling, 1920×1080 → 1920×1088 network). |
| After Upscaling | Would run on the upscaled frame (AMDNR profile 06: Mochi at 3840×2160, ~29.8 ms GPU on RX 9070) — supported on AMD only. |
| Sequence DLSS NR → DLSS SR | Conceptually the target order; on NVIDIA RTX 50 it is a game-engine integration, not something an external ASI plugin can inject on RTX 30. |
| Foveated NR | AMDNR feature on AMD (work 1536×832 for 1080p render size, −38.4% pixels). No NVIDIA implementation on RTX 30. |
| VRAM requirements | NVIDIA has not published a standalone VRAM table for DLSS 5 NR; RTX 50 cards start at 8 GB but the feature is GPU-generation gated. On RTX 3070 (8 GB, 8017 MB reported by DXGI) no supported path exists regardless. |
| Components the user would have to provide | The NVIDIA Neural Rendering runtime (`nvngx_dlssnr.dll`, ~310.x, ~266 MB) is NVIDIA proprietary and not redistributable. This project does **not** download it, does not mirror it, does not extract models from it and does not include it in any artifact or diagnostic archive. |
| Licensing | NVIDIA RTX SDKs License / proprietary; redistribution, reverse engineering or extraction restrictions apply. The AMDNR project's use of a user's own DLL for local model extraction is an AMD-community workaround with legal uncertainty (documented in `docs/LICENSE-AUDIT.md`); KCD Neural Edition does not perform or automate that extraction. |

## 5. Experiments performed on the RTX 3070

1. Verified NVIDIA driver 621.47 (supports the driver baseline for DLSS 5 titles) and RTX 3070 Ampere hardware through
   DXGI: vendor `0x10de`, device `0x2488`, 8017 MB, feature levels up to 12_1.
2. Verified that KCDDLSS 2.0.5 on this system loads NVIDIA's NGX core `_nvngx.dll` and creates DLSS SR features — i.e.
   the official DLSS SR/ DLAA stack works, but no DLSS NR feature is created or requested; log contains no NR lines.
3. Confirmed the system has no `nvngx_dlssnr.dll` in the game folder or driver path exposed to the game; none was
   downloaded or extracted (policy). No attempt was made to modify closed NVIDIA components.
4. Checked NVIDIA public documentation (DLSS supported-hardware table; DLSS 5 FAQ 2026-09-03; DLSS 5 launch articles) —
   DLSS 5 NR is listed for RTX 50 series only, RTX 40 "planned, no date", RTX 30/20 not supported.
5. Conclusion: **NVIDIA DLSS 5 Neural Rendering cannot be implemented on GeForce RTX 3070 through official or
   licence-compliant means in this version.** `NVIDIA-022` = research completed (this document), `NVIDIA-023` = NOT
   APPLICABLE / UNSUPPORTED with the reasons above.

## 6. What the app does offer instead

- **AMD Radeon (RDNA 2+)**: AMDNR 0.3.5.8.32 + Mochi 0.1.1 Neural Rendering (Before Upscaling, Foveated, After
  Upscaling) as previously verified on RX 9070, with manual user weight import. This is a separate community project,
  not NVIDIA DLSS 5.
- **NVIDIA GeForce RTX 20–50**: native DLSS Super Resolution and DLAA via KCDDLSS — fully working on RTX 3070 and the
  recommended NVIDIA configuration.
- Future: if NVIDIA extends DLSS 5 NR to RTX 40/30 or if a licence-compliant integration route appears, a new backend
  component and profile can be added via `manifests/components.json` and `profiles/catalog.json` without changing the
  architecture. The `nvidia-dlssnr` manifest entry and `nvidia-nr-experimental` profile are the reserved placeholders.

## 7. References

- NVIDIA, DLSS technology and supported hardware table — https://www.nvidia.com/en-us/geforce/technologies/dlss/
- NVIDIA, DLSS 5 FAQ (3 September 2026) — https://www.nvidia.com/en-us/geforce/forums/game-ready-drivers/13/583738/
- NVIDIA, War Thunder DLSS 5 / 3D-Guided Neural Rendering (12 November 2026) — https://www.nvidia.com/en-us/geforce/news/war-thunder-dlss-5-3d-guided-neural-rendering-out-now
- NVIDIA ADLR, DLSS 5: Generative Neural Rendering — https://research.nvidia.com/labs/adlr/DLSS5
- DLSS 5 system requirements summary (third-party tracker, checked 2026-12-24) — https://www.dlss5.net/dlss-5-system-requirements
- KCDDLSS HOW-IT-WORKS.md — https://github.com/qahtni/kcd1-dlss/blob/main/HOW-IT-WORKS.md
- AMDNR FAQ — https://github.com/3zwr1/AMD-NR---OptiScaler/blob/main/docs/FAQ.md
- Earlier private RX 9070 reference measurements (main menu; raw evidence is not part of this repository)


> **Alpha.3/alpha.4 update (checked 2027-01-01/02):** DLSS 5 Neural Rendering remains officially RTX 50-only (RTX 40
> is "planned", no date). Community RTX 40/RTX 50 mods exist but rely on leaked or patched proprietary NVIDIA
> `nvngx_dlssnr.dll` binaries/weights from unofficial sources, target DX12 games, and are not compatible with KCD1 DX11
> / KCDDLSS 2.0.6 (which is DLSS Super Resolution/DLAA only). They are **not integrated** for legal and verification
> reasons. A clean-room independent candidate exists for RTX 40/50 only — **OpenDLSS-NR** (MIT Vulkan code,
> user-supplied NVIDIA-derived weights, no DX11/KCD integration yet) — recorded as theoretical research in
> `docs/NVIDIA-NEURAL-RENDERING-RESEARCH.md` §6.2; not integrated, not offered in the app. See also
> `docs/LICENSE-AUDIT.md`.
>
> **Alpha.2 update:** this file summarizes the official-support position. The alpha.2 re-research (including independent
> Ampere reimplementations such as `lmxxf/DLSS5-RTX-3080-laptop`, OptiScaler/AMDNR forks and licensing analysis) is in
> `docs/NVIDIA-NEURAL-RENDERING-RESEARCH.md`. Conclusion for integration on RTX 3070 in this project is still
> **UNSUPPORTED** — no KCDDLSS/DX11-compatible, verified, licence-clean route exists; no fake support is added.
