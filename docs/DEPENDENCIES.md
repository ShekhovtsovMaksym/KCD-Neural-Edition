# Dependencies

## Build and test (pinned)

| Dependency | Version | Used by | License | Notes |
|---|---|---|---|---|
| .NET SDK | 10.0.405 (LTS 10.0) | build / test / publish | MIT | Runtime 10.0 bundled self-contained in the EXE |
| SharpCompress | 1.0.0 | Infrastructure, App | MIT | managed .zip/.7z extraction, no native binaries |
| xunit | 2.9.3 | unit/integration/E2E/UI tests | Apache-2.0 | test framework |
| xunit.runner.visualstudio | 3.1.5 | tests | Apache-2.0 | VSTest adapter |
| Microsoft.NET.Test.Sdk | 18.13.0 | tests | MIT | test host |
| FlaUI.Core / FlaUI.UIA3 | 5.0.0 | **UI tests only** (`KcdNeuralEdition.UiTests`) | MIT | Windows UI Automation driver for automated GUI tests; not shipped in the application |
| Git (MinGit) | 2.56.1 (dev tool) | local repository | GPL-2.0 (tool, not linked) | not required for build/tests |

No other NuGet packages are referenced by application projects. `dotnet list KcdNeuralEdition.sln package --include-transitive`
(in CI / manual audit) records the full transitive test inventory; test packages do not ship in the application.

## Runtime third-party components (official downloads, never bundled)

| Component id | Version | Author / owner | Archive | Size (bytes) | SHA-256 | License | Hardware tag | Acquisition |
|---|---|---|---|---|---|---|---|---|
| `kcddlss-nvidia` | 2.0.5 | mrtaxerman | `KCDDLSS-2.0.5.7z` | 38,326,328 | `c3f1cb331f79d1f359fd330019fddbdd576720ec918a28107755d0ede596aa8e` | Unlicense; MIT (UAL) | nvidia-rtx20plus | OfficialDownload |
| `nvidia-dlss-runtime` | 310.9.1 | NVIDIA Corporation | `ngx_dlss_demo_windows.zip` | 84,484,111 | `21c0511c6b45e80c9d0338f504f4f986d261d52050f7fe2af480e3c42581fc35` | NVIDIA RTX SDKs License (proprietary; direct official download, not redistributed by us) | nvidia-rtx20plus | OfficialDownload |
| `kcddlss-amd` | 2.0.5 | mrtaxerman | `KCDDLSS-2.0.5-OptiScaler.7z` | 46,561,207 | `d1bc41b059a411b5d342f270c809be065beb0914f02bb35ead0948fcadd2aa75` | Unlicense; MIT (UAL); archive also contains GPL-3.0 OptiScaler which is NOT extracted | amd-rdna2plus | OfficialDownload |
| `amdnr-main` | 0.3.5.8.32 | 3zwr1 et al. | `AMDNR-v0.3.5.8.32.zip` | 451,275,821 | `007cdf3ce4054096ec39b918c8a1ebd6c798757d0f5ebeb74ff8d55d621a5b6f` | Mixed; repo GPL-3.0, archive `Licenses/AMDNR_NOTICE.txt` + component licences | amd-rdna2plus | OfficialDownload |
| `amdnr-mochi` | 0.1.1 | AMDNR / mochizuki0323 | `AMDNR-Mochi-0.1.1-component.zip` | 126,760,892 | `60649599ea2cf897e217b961668d3c129a54a87d6688ce14ee1952c9143e04ae` | Mochi / FidelityFX FSR1 / RenoDX notices in archive `Licenses/` | amd-rdna2plus | OfficialDownload |
| `mochi-model-weights` | 0.1.1 | user's own copy | four `.bin` files | 147,756,560 / 147,841,371 / 47,195,761 / 113,917,248 | `2b41c888…f7fbd` / `6503c904…fba6e` / `af75dec1…4273f` / `7e966e26…c6e33` (full values in `manifests/components.json`) | not redistributable | amd-rdna2plus | UserProvidedFile |
| `nvidia-dlssnr` | 310.x | NVIDIA | — | — | — | NVIDIA proprietary | nvidia-rtx50plus | ManualAcquisitionRequired (no URL; UNSUPPORTED on RTX 30) |

Live origin check 2027-01-01: KCDDLSS release `v2.0.5` (2026-12-27) still exposes exactly the two archives above
with the same sizes and SHA-256 digests; AMDNR release `Alpha0.3.5.8.32` (2026-12-15) still exposes
`AMDNR-v0.3.5.8.32.zip`, `AMDNR-Mochi-0.1.1-component.zip`, `AMDNR-Launcher-0.3.5.144.exe`, `SHA256SUMS.txt` with the
same digests. Newer upstream releases exist (KCDDLSS 2.0.6, AMDNR `v0.3.5.8-Final` with Mochi 0.1.2) but are not
adopted automatically: the tested pins above remain unchanged until contents, notices, hashes and tests are reviewed.
The NVIDIA and AMD real archives were downloaded and SHA-256-verified during alpha.2 testing; full license findings are
in [LICENSE-AUDIT.md](LICENSE-AUDIT.md).

### Key deployed files with pinned SHA-256

`kcddlss-nvidia` → `Bin\Win64\`: `KCDDLSS.asi` (242,176 B) `a8cd4366bc0f455734b070191158624b04f75cfc5ca565eff75709fb4047477c`;
`version.dll` (2,435,816 B) `57ec56390c92a18b82f58855e63c93985e254d1e29d5f75cbc28dc08f96c8a12`;
`Ultimate-ASI-Loader-LICENSE.txt` (1,088 B); `NVIDIA-DLSS-LICENSE.txt` (26,727 B). `KCDDLSS.ini` is generated.
The `nvngx_dlss.dll` inside the KCDDLSS archive is NOT extracted.

`nvidia-dlss-runtime` → `Bin\Win64\`: `nvngx_dlss.dll` (58,956,912 B)
`3975567b8943c53acce397f2b72380092f84f162d00b0d2c7d08a1025c563983`, extracted from NVIDIA's official
`ngx_dlss_demo_windows.zip` (`DLSS_Sample_App/bin/ngx_dlss_demo/nvngx_dlss.dll`).

`amdnr-main` → `Bin\Win64\AMDNR\` (406 files): `OptiScaler.dll` (41,822,320 B) `09402ef79741bd456297233c56922ef893a1b9d19b7b4037bc1287930d057538`;
`OptiScaler.ini` (patched), `LICENSE`, `Licenses\*`, `OptiScaler\amd_fidelityfx_upscaler_dx12.dll` (57,664,272 B),
`OptiScaler\D3D12_OptiScaler\D3D12Core.dll`, `FSR4Fast\`.

`amdnr-mochi` overlays `Bin\Win64\AMDNR\` (2,986 files): `MochizukiNrRuntime.dll` (4,391,536 B)
`73efacbf477dac801b74c984e0d19c73c2804216f6437733eb171a3cb978a18f`, `model-tools\dlssnr_extract_model.exe`,
`dlssnr-amd\aco\...`, `dlssnr-amd\shaders\...`, `Licenses\LICENSE-mochizuki0323.txt`, `Licenses\FidelityFX-FSR1-LICENSE.txt`,
`Licenses\RenoDX-LICENSE.txt`. Layered files that exist in both archives (e.g. `dlssnr-amd\shaders\accumulation.txt`)
are applied once with the Mochi overlay content.

Total real-archive AMD install observed: **3,260 files applied** (3,256 under `AMDNR\` + `KCDDLSS.asi`, `version.dll`,
`Ultimate-ASI-Loader-LICENSE.txt`, `KCDDLSS.ini`).

## Network endpoints

- GitHub Releases (HTTPS) of `qahtni/kcd1-dlss` and `3zwr1/AMD-NR---OptiScaler` — only when the user installs/repairs
  and the verified archive is not cached. Redirects must stay HTTPS; SHA-256 is mandatory.
- Update check: **no endpoint by default**. Only if the user enters a feed URL/file in Settings or `--update-feed`
  (HTTPS only for URLs; local JSON files supported). Nothing is downloaded/installed automatically.
- No telemetry, no analytics, no other network calls.

## Game environment (not dependencies of this project)

Kingdom Come: Deliverance 1.9.8 Steam (buildid 22623230), NVIDIA driver 470+ for DLSS (621.47 tested), Windows 10 x64
1903+ / Windows 11 x64. The app bundles its own .NET runtime.
