# 08. NVIDIA Backend Integration

Backend id: `nvidia`. Status: **Hardware Verified on GeForce RTX 3070 (Ampere, 8 GB) on this computer.**

## Components deployed

| Component | Files in `Bin\Win64` | Source | SHA-256 |
|---|---|---|---|
| `kcddlss-nvidia` 2.0.5 | `KCDDLSS.asi` (242,176 B) | `KCDDLSS-2.0.5.7z` -> `KCDDLSS/install/` | `a8cd4366bc0f455734b070191158624b04f75cfc5ca565eff75709fb4047477c` |
| | `version.dll` (2,435,816 B, Ultimate ASI Loader 10.0.2) | same archive | `57ec56390c92a18b82f58855e63c93985e254d1e29d5f75cbc28dc08f96c8a12` |
| | `Ultimate-ASI-Loader-LICENSE.txt`, `NVIDIA-DLSS-LICENSE.txt` | same archive | - |
| `nvidia-dlss-runtime` 310.9.1 | `nvngx_dlss.dll` (58,956,912 B, NVIDIA DLSS 310.9.1) | `ngx_dlss_demo_windows.zip` (NVIDIA/DLSS release v310.9.1) -> `DLSS_Sample_App/bin/ngx_dlss_demo/` | `3975567b8943c53acce397f2b72380092f84f162d00b0d2c7d08a1025c563983` |
| generated | `KCDDLSS.ini` | `ConfigGenerator` | per profile |

Archives: `KCDDLSS-2.0.5.7z` (NVIDIA standard download, 38,326,328 bytes, SHA-256 `c3f1cb331f79d1f359fd330019fddbdd576720ec918a28107755d0ede596aa8e`, official release v2.0.5 of 2026-12-27) and `ngx_dlss_demo_windows.zip` (84,484,111 bytes, SHA-256 `21c0511c6b45e80c9d0338f504f4f986d261d52050f7fe2af480e3c42581fc35`, NVIDIA/DLSS official release v310.9.1 of 2026-09-08). The `nvngx_dlss.dll` inside the NVIDIA package is byte-identical (same SHA-256) to the DLL previously used in the RTX 3070 hardware runs; it is now obtained directly from NVIDIA rather than extracted from KCDDLSS. The similar `KCDDLSS-2.0.5-OptiScaler.7z` is a different package for AMD/Intel/GTX and is never used for NVIDIA profiles. Newer upstream releases (KCDDLSS 2.0.6, NVIDIA DLSS 310.9.16) are not adopted automatically; pins change only after contents, licence notices, hashes and tests are reviewed.

The `KCDDLSS/install/FrameGeneration/` directory (AMD FSR 3 / NVIDIA Streamline + `nvngx_dlssg.dll`) is deliberately not
extracted. `KCDDLSS/install/KCDDLSS.ini` from the archive is not copied; KCDDLSS.ini is generated/patched by the app.
The Frame Generation folder from the 2.0.5 package never appears in the game directory (verified by integration tests
and the hardware test).

## Loading chain

```text
KingdomCome.exe
  → version.dll (Ultimate ASI Loader) loads KCDDLSS.asi
  → KCDDLSS.asi reads Bin\Win64\KCDDLSS.ini
      Mode, Preset, Sharpness, FrameGeneration=0, MipBiasOffset, GIFullRes, InventoryFix, StableBlur, CleanMotionBlur,
      SmoothRipples, ShowInfo   (no NgxDll)
  → NGX core from the NVIDIA driver: …\nv_dispi.inf_…\_nvngx.dll
  → NGX DLL next to the plugin: Bin\Win64\nvngx_dlss.dll (310.9.1)
  → NVSDK_NGX_D3D11_Init_ProjectID → GetCapabilityParameters → CreateFeature → EvaluateFeature per frame
  → DLSS Super Resolution / DLAA output into the game's full-size target; HUD/UI native
```

Why no OptiScaler/AMDNR is installed: native DLSS through KCDDLSS is the shortest, officially intended NVIDIA path.
OptiScaler is only needed to translate NGX calls to FSR/XeSS on non-RTX hardware. AMDNR is never extracted for NVIDIA
profiles and `NgxDll` is removed from `KCDDLSS.ini` if an earlier AMD configuration left it there.

## KCDDLSS 2.0.5 behaviour relied upon (from upstream source `tools/asi/kcd_dlss.c` and HOW-IT-WORKS.md, cross-checked on hardware)

- `Mode` values: `Auto`, `DLAA`, `UltraQuality`, `Quality`, `Balanced`, `Performance`, `UltraPerformance`, `Native`.
  Standard modes ask NGX for optimal render sizes; `UltraQuality` is KCDDLSS's own 0.83 render scale and its feature is
  created with the Quality preset hint (`CreateFeature … UltraQuality (as Quality)`); DLAA renders at output size.
- `Preset = Transformer | CNN`. On RTX 20/30 (no FP8 tensor cores) Transformer always maps to preset K; CNN maps to E
  for Performance/Balanced/Quality and F for UltraPerformance/UltraQuality/DLAA.
- The GPU memory layout and render path are the game's own native-resolution stretch; no game file is modified on disk.
- KCDDLSS writes user changes from the in-game Advanced Graphics rows back to `KCDDLSS.ini`.

## Measured render sizes on RTX 3070, 1920×1080 display (earlier private reference runs, main menu)

| Mode | Configured Mode | Render → Output | Feature result | Preset (Transformer / CNN) |
|---|---|---|---|---|
| NVIDIA-01 | `DLAA` | 1920×1080 → 1920×1080 | `CreateFeature … DLAA … result 0x1` | K / F |
| NVIDIA-02 | `UltraQuality` | 1594×896 → 1920×1080 | `UltraQuality (as Quality) … result 0x1` | K / F |
| NVIDIA-03 | `Quality` | 1280×720 → 1920×1080 | `result 0x1`, 1000 frames, 0 errors | K / E |
| NVIDIA-04 | `Balanced` | 1114×626 → 1920×1080 | `result 0x1` | K / E |
| NVIDIA-05 | `Performance` | 960×540 → 1920×1080 | `result 0x1`, 1000 frames, 0 errors | K / E |
| NVIDIA-06 | `UltraPerformance` | 640×360 → 1920×1080 | `result 0x1`, 1000 frames, 0 errors | K / E |
| NVIDIA-07 | `Quality` (base) | as Quality + user options | same | user choice |
| NVIDIA-08 | — | not installable on RTX 30 | — | UNSUPPORTED |

Balanced was measured at 1114×626 (NGX optimal size), not at the factor-table estimate 1120×630. Other display sizes
are computed with the documented factor table (Performance 2.0, Balanced 1.72, Quality 1.5, UltraPerformance 3.0,
UltraQuality 1/0.83) and marked "(estimate)" until confirmed in the log.

## Profiles and model selection

- `nvidia-dlaa` (NVIDIA-01), `nvidia-ultra-quality` (02), `nvidia-quality` (03, recommended 1080p–1440p),
  `nvidia-balanced` (04), `nvidia-performance` (05, recommended at ≥ 4K), `nvidia-ultra-performance` (06),
  `nvidia-custom` (07), `nvidia-nr-experimental` (08, UNSUPPORTED on RTX 30, not installable).
- All profiles: `FrameGeneration = 0`, `Sharpness = 0`, `Preset = Transformer`, `MipBiasOffset = -1.0`, `GIFullRes = 1`,
  `InventoryFix = 1`, `StableBlur = 1`, `CleanMotionBlur = 1`, `SmoothRipples = 1`, `ShowInfo = 0` (the DMI/screenshot
  tests toggled `ShowInfo = 1` to capture the KCDDLSS status line).
- `nvidia-custom` selects one of the supported DLSS modes, Transformer or CNN, Sharpness 0–1 and the advanced KCDDLSS
  keys; KCDDLSS 2.0.5 offers no arbitrary custom render scale, which is documented instead of faked.
- In-game switching: Options → Advanced Graphics rows allow live change of DLSS/Upscaling mode, DLSS Model, Sharpening
  without reinstalling; KCDDLSS persists the choice into `KCDDLSS.ini`. The app reads the INI and verifies actual
  values on the next `--verify`/`--diagnose` (tested in the hardware test run: the game menu wrote `Mode = Quality`).

## Runtime verification rules (`RunAnalyzer`, NVIDIA)

To reach **Runtime Verified** a run must show all of:
1. `NGX core from the driver` and `NVSDK_NGX_D3D11_Init_ProjectID: result 0x1`;
2. no `NGX provider from KCDDLSS.ini NgxDll` line; adapter vendor `0x10de`;
3. `CreateFeature … result 0x1` with the mode matching the profile;
4. preset kind and letter matching the profile (Transformer→K, CNN→E/F on RTX 20/30);
5. output resolution equals the display and the render size equals the measured/expected value for the profile;
6. no frame generation activity;
7. 0 errors (`N frames upscaled so far, 0 errors` or at least the first evaluated frame).

A forced `NgxDll` under an NVIDIA profile is reported as **Failed / fallback**, never as working.
