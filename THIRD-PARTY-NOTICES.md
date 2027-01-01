# Third-Party Notices

KCD Neural Edition (application, source code, tests and documentation in this repository) is licensed under the MIT
License (see `LICENSE`). It integrates with, downloads on request, or documents the following third-party projects.
**No third-party binaries, model weights or game files are stored in this repository or bundled into its public
release artifacts.** The only third-party code compiled into the application EXE is SharpCompress (MIT) and the .NET
Runtime (MIT). The detailed audit and open legal questions are in `docs/LICENSE-AUDIT.md`; distribution rules are in
`docs/DISTRIBUTION-POLICY.md`. Every component is pinned to a tested version (`redistributable: false`, download-only or
user-provided). Upstream may have newer releases (for example KCDDLSS 2.0.6 or AMDNR `v0.3.5.8-Final`); they are not
adopted automatically — see `docs/LICENSE-AUDIT.md` and `docs/16-maintenance.md`.

## Bundled inside the application EXE

| Component | Version | Copyright / author | License | Source |
|---|---|---|---|---|
| SharpCompress | 1.0.0 | Adam Hathcock and contributors | MIT | https://github.com/adamhathcock/sharpcompress |
| .NET Runtime (self-contained win-x64) | 10.0 LTS | .NET Foundation and contributors | MIT | https://github.com/dotnet/runtime |

Test-only NuGet packages (not shipped): xunit 2.9.3 and xunit.runner.visualstudio 3.1.5 (Apache-2.0),
Microsoft.NET.Test.Sdk 18.13.0 (MIT), FlaUI.Core / FlaUI.UIA3 5.0.0 (MIT).

## Components downloaded from official sources at the user's request

| Component | Version | Author / owner | License | Official source | Redistributed by this project? |
|---|---|---|---|---|---|
| KCDDLSS (`KCDDLSS-2.0.5.7z`, `KCDDLSS-2.0.5-OptiScaler.7z`) | 2.0.5 | mrtaxerman (qahtni) | The Unlicense | https://github.com/qahtni/kcd1-dlss/releases/tag/v2.0.5 | No |
| Ultimate ASI Loader (`version.dll` inside both KCDDLSS archives) | 10.0.2 | ThirteenAG | MIT | https://github.com/ThirteenAG/Ultimate-ASI-Loader | No (MIT text copied to `licenses/third-party/Ultimate-ASI-Loader-MIT.txt`) |
| NVIDIA DLSS runtime `nvngx_dlss.dll` (downloaded directly from NVIDIA's official `NVIDIA/DLSS` release v310.9.1, archive `ngx_dlss_demo_windows.zip`; the copy inside `KCDDLSS-2.0.5.7z` is not extracted) | 310.9.1 | NVIDIA Corporation | NVIDIA RTX SDKs License | https://github.com/NVIDIA/DLSS/releases/tag/v310.9.1 | No (license text copied to `licenses/third-party/NVIDIA-DLSS-LICENSE.txt` and installed as `NVIDIA-DLSS-LICENSE.txt`) |
| AMDNR (`AMDNR-v0.3.5.8.32.zip`) | 0.3.5.8.32 | 3zwr1, GIGI756, Emion, Joo JOO and contributors | GPL-3.0 repository with additional terms in `Licenses/AMDNR_NOTICE.txt`; bundle also includes FidelityFX, XeSS, DirectX, lmxxf (MIT), danielblnc/RenoDX/dlssg-to-fsr3 attributions | https://github.com/3zwr1/AMD-NR---OptiScaler/releases/tag/Alpha0.3.5.8.32 | No. Upstream public source publication is scheduled for v0.3.6; 0.3.5.8.32 is binary-only. |
| AMDNR Mochi component (`AMDNR-Mochi-0.1.1-component.zip`) | 0.1.1 | AMDNR project; Mochi runtime by mochizuki0323 | Mochizuki / FidelityFX FSR1 / RenoDX notices inside `Licenses/` | same release | No |
| OptiScaler (present in `KCDDLSS-2.0.5-OptiScaler.7z`, **not extracted from it**; bundled inside AMDNR as its provider core) | 0.9.5 archive / AMDNR-bundled build | OptiScaler team (cdozdil, FakeMichau and contributors) | GPL-3.0 | https://github.com/optiscaler/OptiScaler | No |
| AMD FidelityFX SDK / FSR 4.1.2 libraries (inside AMDNR) | 4.1.2.4555 | Advanced Micro Devices, Inc. | AMD FidelityFX license | https://github.com/GPUOpen-LibrariesAndSDKs/FidelityFX-SDK | No |
| Intel XeSS libraries (inside AMDNR) | as shipped by AMDNR | Intel Corporation | Intel XeSS SDK license | https://github.com/intel/xess | No |
| Mochi neural rendering runtime (`MochizukiNrRuntime.dll`) | 0.1.1 | mochizuki0323 / AMDNR | `Licenses/LICENSE-mochizuki0323.txt` in the component | via AMDNR release | No |

## User-provided components (never downloaded, uploaded or redistributed)

| Component | Version | Owner | Notes |
|---|---|---|---|
| Mochi 0.1.1 model weights (`CC_SILVER_AARDWOLD*.bin`, `CC_SMALL_FP8.bin`) | 0.1.1 | Derived from NVIDIA's DLSS 5 Neural Rendering model; extracted by the user from their own `nvngx_dlssnr.dll` | Not included in app, repository, releases or diagnostics; SHA-256 verified locally; uninstall removes only if unchanged |
| NVIDIA `nvngx_dlssnr.dll` | 310.9.16 (user copy) | NVIDIA Corporation | Not distributed; not used by the app; official DLSS 5 NR not supported on RTX 30 |

## Research references (no code or binaries used)

| Project | Author | Use |
|---|---|---|
| KCDDLSS HOW-IT-WORKS / CHANGELOG / README | mrtaxerman | KCDDLSS modes, presets, INI keys, diagnostics |
| AMDNR README / CHANGELOG / Licenses / FAQ | 3zwr1 | AMDNR architecture, runtime options, licensing facts |
| OptiScaler wiki | OptiScaler team | NGX provider mechanics |
| DLSS-NR-on-AMD / NeuralHub | danielblnc | Neural rendering on AMD (rejected for integration — licence/DX12 host) |
| lmxxf AMD port and `DLSS5-RTX-3080-laptop` | lmxxf (Kien) | Ampere/AMD DLSS 5 NR research (rejected for integration — patched NVIDIA DLL, no KCD route) |
| mochizuki0323 | mochizuki0323 | Mochi runtime |
| NVIDIA DLSS / Streamline documentation, DLSS 5 public information | NVIDIA | DLSS integration facts; neural rendering feasibility |

## Game and trademarks

Kingdom Come: Deliverance © 2018 Warhorse Studios s.r.o., published by Deep Silver / PLAION. CryEngine is a trademark
of Crytek. NVIDIA, GeForce, RTX, DLSS and NGX are trademarks of NVIDIA Corporation. AMD, Radeon, FidelityFX and FSR are
trademarks of Advanced Micro Devices, Inc. Intel and XeSS are trademarks of Intel Corporation. All other trademarks are
the property of their respective owners. KCD Neural Edition is not affiliated with, sponsored or endorsed by any of them.

## Attribution requirements kept in installed files

Every installed component keeps its own license files next to the files (for example `Ultimate-ASI-Loader-LICENSE.txt`,
`NVIDIA-DLSS-LICENSE.txt`, `AMDNR\LICENSE`, `AMDNR\Licenses\*`, `AMDNR\FSR4Fast\LICENSE-GPL-2.0.txt`). Uninstall removes
these files together with the components when they were added by this application.
