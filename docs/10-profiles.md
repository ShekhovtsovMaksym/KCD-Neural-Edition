# 10. Profiles

Source of truth: `profiles/catalog.json` (embedded in Core, validated on load). Frame Generation is off in every
profile; NVIDIA profiles never contain `NgxDll`; AMD profiles always use `AMDNR\OptiScaler.dll` and `FrameGen.Enabled=false`.

## NVIDIA profiles

| Code | Key | Mode | Preset | Sharpness | Quality / Load | Composition | Verification | Notes |
|---|---|---|---|---|---|---|---|---|
| NVIDIA-01 | `nvidia-dlaa` | DLAA | Transformer | 0 | 100 / 8 | `DLSS at the output size` | HardwareVerified (RTX 3070) | Heaviest NVIDIA profile; best AA |
| NVIDIA-02 | `nvidia-ultra-quality` | UltraQuality | Transformer | 0 | 95 / 6 | 0.83 render scale (1594×896 at 1080p), feature created as Quality | HardwareVerified (RTX 3070) | KCDDLSS own mode |
| NVIDIA-03 | `nvidia-quality` | Quality | Transformer | 0 | 90 / 4 | 1280×720 → 1920×1080 at 1080p | HardwareVerified (RTX 3070) | **Recommended** up to 1440p |
| NVIDIA-04 | `nvidia-balanced` | Balanced | Transformer | 0 | 80 / 3 | 1114×626 → 1920×1080 at 1080p | HardwareVerified (RTX 3070) | NGX optimal size |
| NVIDIA-05 | `nvidia-performance` | Performance | Transformer | 0 | 70 / 2 | 960×540 → 1920×1080; 1920×1080 → 3840×2160 at 4K | HardwareVerified (RTX 3070) | **Recommended** by the app at ≥ 4K |
| NVIDIA-06 | `nvidia-ultra-performance` | UltraPerformance | Transformer | 0 | 60 / 1 | 640×360 → 1920×1080 at 1080p | HardwareVerified (RTX 3070) | Intended for 4K+; soft at 1080p |
| NVIDIA-07 | `nvidia-custom` | user (default Quality) | user (Transformer) | user (0) | 85 / 4 | Supported mode + advanced KCDDLSS keys | HardwareVerified (RTX 3070) | `--set Preset=CNN --set Mode=Balanced --set Sharpness=0.6`; no arbitrary render scale in KCDDLSS 2.0.5 |
| NVIDIA-08 | `nvidia-nr-experimental` | — | — | — | 0 / 0 | reserved for NVIDIA DLSS 5 NR → DLSS SR | **Unsupported** on RTX 30 | Not installable; see docs/09 |

"HardwareVerified (RTX 3070)" means verified on RTX 3070 only (main menu, 1080p); other RTX models are expected
compatible but not tested by this project.

Managed KCDDLSS keys and defaults: `Mode`, `Preset`, `Sharpness`, `FrameGeneration=0`, `MipBiasOffset=-1.0`, `GIFullRes=1`,
`InventoryFix=1`, `StableBlur=1`, `CleanMotionBlur=1`, `SmoothRipples=1`, `ShowInfo=0`. Allowed custom keys: `Mode`
(Auto/DLAA/UltraQuality/Quality/Balanced/Performance/UltraPerformance/Native), `Preset` (Transformer/CNN), `Sharpness`
0–1, boolean keys 0/1, `MipBiasOffset` −4…2; `FrameGeneration` must stay `0`; `NgxDll` is rejected.

## AMD profiles

| Code | Key | Upscaler | Neural Rendering | Weights | Quality / Load | Verification | Notes |
|---|---|---|---|---|---|---|---|
| AMD-01 | `amd-fsr-only` | FSR 4.1.2 (`Dx11Upscaler=ffx_12`) | OFF | no | 70 / 2 | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED | Works without Neural Rendering |
| AMD-02 | `amd-quality` | FSR 4.1.2 | Mochi 0.1.1, Before Upscaling (`pre`), NR 100%, 1 pass, Foveated OFF, Model auto | yes | 100 / 7 | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED | **Recommended** for RX 9070 at 4K; main AMD profile |
| AMD-03 | `amd-foveated` | FSR 4.1.2 | Mochi Before Upscaling, Foveated ON | yes | 92 / 5 | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED | Lighter NR profile; recommended for other Radeons/displays |
| AMD-04 | `amd-after-upscaling` | FSR 4.1.2 | Mochi After Upscaling (`post`), NR 100% | yes | 100 / 9 | HARDWARE VERIFIED in earlier reference integration (main menu); SOFTWARE TESTED | Expensive (network at output resolution) |
| AMD-05 | `amd-custom` | FSR 4.1.2 | user-editable | yes | 85 / 6 | EXPERIMENTAL | Overrides via `--set DlssNr.AmdPlacement=post` etc.; all 50 managed keys allowed; `FrameGen.Enabled=false`, `DlssNr.AmdFinalImage=false` enforced |

AMD profiles are covered by real-archive software install/verify/uninstall tests, and the alpha.3 installer is
hardware-verified on Radeon RX 9070 (owner hardware test, 2027-01-01; detailed logs pending archive). Other Radeon
models remain experimental. Earlier reference profiles for NR 85% and 70% are not offered because Mochi 0.1.1 did not
reduce network size (1920×1088, ~7.16 ms vs ~7.2 ms). They can be requested via `amd-custom` with the limitation shown.

## Resolution display

The Profiles page and `--list-profiles` show, per profile: output resolution, render resolution (measured values at
1920×1080 are marked as measured; factor-table results for other sizes carry an "(estimate)" suffix), upscaling
algorithm, neural rendering, neural rendering resolution, actual network resolution, neural runtime and Frame Generation
state (always OFF / fixed). For AMD at 1080p render size the known facts are shown: Neural Rendering resolution
1920×1080; actual Mochi network 1920×1088 (8-row padding); 1536×832 when Foveated NR is ON. For NVIDIA these fields show
N/A because DLSS SR does not use a separate neural rendering stage.

## Recommendation logic (`ProfileRecommender`)

| GPU | Display | Recommended |
|---|---|---|
| NVIDIA RTX (any supported) | < 4K pixels | `nvidia-quality` |
| NVIDIA RTX | ≥ 3840×2160 | `nvidia-performance` |
| Radeon RX 9070 (device 0x7550) | ≥ 4K | `amd-quality` |
| Other Radeon RDNA 2+ | any | `amd-foveated` |
| Intel / GTX / unknown | any | none (Unsupported) |

Labels `RelativeQuality` (0–100) and `RelativeLoad` (1–9) are presentation hints derived from the mode/configuration, not
benchmark results. Measured facts from the earlier reference integration are quoted only as "main menu observations".
No FPS, frametime or VRAM numbers are invented.
