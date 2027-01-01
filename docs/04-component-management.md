# 04. Component Management

## Manifest

`manifests/components.json` (schema 1) is embedded into `KcdNeuralEdition.Core` and validated on every load by
`ComponentManifestValidator` (unit-tested with invalid manifests). Each component declares:

| Field | Meaning |
|---|---|
| `id`, `name`, `version`, `author`, `projectUrl` | Identity and attribution |
| `downloadUrl`, `archiveName`, `sizeBytes`, `sha256` | Official HTTPS source with real checksum (required for `OfficialDownload`) |
| `license`, `licenseUrl`, `redistributable` | Licensing facts; all third-party binary components are `redistributable: false` |
| `dependencies` | Resolved transitively, dependencies extracted first |
| `supportedHardware` | Tags from `HardwareSupport` (`nvidia-rtx20plus`, `nvidia-rtx50plus`, `amd-rdna2plus`, `amd-rdna4`, `any`) |
| `acquisitionMethod` | `OfficialDownload`, `UserProvidedFile`, `LocalImport`, `ExistingInstallation`, `BundledOwnComponent`, `ManualAcquisitionRequired` |
| `verificationStatus`, `verificationReference` | Hardware/integration status and the milestone that backs it |
| `files[]` | Extraction rules: exact `archivePath → destination [+ sha256 + sizeBytes]` or `fromPrefix: "*" → destinationPrefix` for whole-tree payloads |
| `requiredFiles[]` | Files relative to `Bin\Win64` that must exist after staging |
| `installationRules`, `removalRules`, `notes` | Human-readable rules (staging never runs scripts from archives) |
| `userProvidedArtifact` | For user-owned weights: destination path, SHA-256 and size of every expected file |

### Components

| ID | Version | Archive / Size / SHA-256 | Acquisition | Hardware | Status |
|---|---|---|---|---|---|
| `kcddlss-nvidia` | 2.0.5 | `KCDDLSS-2.0.5.7z` · 38,326,328 B · `c3f1cb33f79d1f359fd330019fddbdd576720ec918a28107755d0ede596aa8e` | OfficialDownload (GitHub release v2.0.5) | nvidia-rtx20plus | HardwareVerified (RTX 3070) |
| `nvidia-dlss-runtime` | 310.9.1 | `ngx_dlss_demo_windows.zip` - 84,484,111 B - `21c0511c6b45e80c9d0338f504f4f986d261d52050f7fe2af480e3c42581fc35` | OfficialDownload (NVIDIA/DLSS release v310.9.1) | nvidia-rtx20plus | HardwareVerified (byte-identical DLL used on RTX 3070) |
| `kcddlss-amd` | 2.0.5 | `KCDDLSS-2.0.5-OptiScaler.7z` · 46,561,207 B · `d1bc41b059a411b5d342f270c809be065beb0914f02bb35ead0948fcadd2aa75` | OfficialDownload | amd-rdna2plus | IntegrationTested |
| `amdnr-main` | 0.3.5.8.32 | `AMDNR-v0.3.5.8.32.zip` · 451,275,821 B · `007cdf3ce4054096ec39b918c8a1ebd6c798757d0f5ebeb74ff8d55d621a5b6f` | OfficialDownload (GitHub release Alpha0.3.5.8.32) | amd-rdna2plus | HardwareVerified (AMD Reference) |
| `amdnr-mochi` | 0.1.1 | `AMDNR-Mochi-0.1.1-component.zip` · 126,760,892 B · `60649599ea2cf897e217b961668d3c129a54a87d6688ce14ee1952c9143e04ae` | OfficialDownload | amd-rdna2plus | HardwareVerified (AMD Reference) |
| `mochi-model-weights` | 0.1.1 (Model A Full) | no archive; 4 files, SHA-256 pinned | **UserProvidedFile** | amd-rdna2plus | HardwareVerified (AMD Reference) |
| `nvidia-dlssnr` | 310.x | none | **ManualAcquisitionRequired** (no URL) | nvidia-rtx50plus | Unsupported on RTX 30 |

All five archive SHA-256 values were re-computed from the downloaded official files during this stage and matched the
official values recorded in the earlier reference integration (and the GitHub asset digests for KCDDLSS/AMDNR/NVIDIA).
`kcddlss-nvidia` declares `nvidia-dlss-runtime` as a dependency, so the NVIDIA DLSS runtime is always downloaded
directly from NVIDIA's official release instead of being extracted from the KCDDLSS archive.

### Extraction rules (least privilege)

- `kcddlss-nvidia` extracts only `KCDDLSS.asi`, `version.dll`, `Ultimate-ASI-Loader-LICENSE.txt` and
  `NVIDIA-DLSS-LICENSE.txt` from `KCDDLSS/install/`. Its `nvngx_dlss.dll` copy is **not** extracted; the runtime comes
  from `nvidia-dlss-runtime`. `install/KCDDLSS.ini` (template) and the whole `install/FrameGeneration/` tree are
  **not** extracted.
- `nvidia-dlss-runtime` extracts only `DLSS_Sample_App/bin/ngx_dlss_demo/nvngx_dlss.dll` from NVIDIA's official
  `ngx_dlss_demo_windows.zip` (NVIDIA/DLSS release v310.9.1) and installs it as `nvngx_dlss.dll`. No NVIDIA sample
  binaries or other files are extracted or executed.
- `kcddlss-amd` extracts only `KCDDLSS.asi`, `version.dll`, `Ultimate-ASI-Loader-LICENSE.txt` from
  `KCDDLSS-OptiScaler/install/`. The bundled OptiScaler 0.9.5 and FrameGeneration folders are not installed.
- `amdnr-main` and `amdnr-mochi` extract their complete official trees into `Bin\Win64\AMDNR\` (licenses preserved).
- `mochi-model-weights` files are copied from a user folder or the existing game directory after SHA-256/size checks:

| File (`Bin\Win64\AMDNR\dlssnr-amd\`) | Size | SHA-256 |
|---|---|---|
| `CC_SILVER_AARDWOLD.bin` | 147,756,560 | `2b41c888cf4155b8958c665ba64018ab0bd25c85fc71a2b6db86d0d04d1f7fbd` |
| `CC_SILVER_AARDWOLD_OPTIMIZED.bin` | 147,841,371 | `6503c904f37f3081186078df68ccca766b5dc73fbab47771414af7f4ce6fba6e` |
| `CC_SILVER_AARDWOLD_OPTIMIZED_INT4.bin` | 47,195,761 | `af75dec162690b4b173317e56a28e35771c1c7247a06722dfbc0f39df424273f` |
| `CC_SMALL_FP8.bin` | 113,917,248 | `7e966e2639dbec6596aa0bac3b8761137d2c40ca8cb4aca30df7ca10043c6e33` |

The extractor (`AMDNR\model-tools\dlssnr_extract_model.exe`) is never executed automatically by KCD Neural Edition.

## Acquisition flow

1. **Cache**: `cache\components\<id>\<archiveName>` verified by size + SHA-256 → reused (offline-capable).
2. **Downloads directory**: `%USERPROFILE%\Downloads`-like folder configured in Settings is checked for a pre-placed
   official archive; a verified copy is promoted to the cache.
3. **Download**: HTTPS with `Range` resume (a surviving `.part` file), 3 attempts with backoff, progress, cancellation.
   After completion the archive is moved to the cache and verified; invalid downloads are deleted.
4. **Local import** (`--import-archive <file>` or Components → Import): filename must match a manifest `archiveName`;
   SHA-256 verified; copied to the cache.
5. **User-provided weights**: folder import or existing files in the game folder with matching SHA-256; invalid or
   missing files produce a clear `ComponentError(8)` listing each file without touching the game.
6. **ManualAcquisitionRequired** (`nvidia-dlssnr`): never downloaded, never installable.

## Safe extraction

`ArchiveExtractor` (SharpCompress 1.0.0, zip and 7z):
- validates **every** entry name of the archive first (`PathSafety.NormalizeArchiveEntry` rejects absolute paths, drive
  letters, UNC paths, `..` segments, invalid characters) — an archive containing an unsafe entry is rejected entirely;
- extracts only entries matched by the manifest rules into `staging` under the run directory, using
  `PathSafety.CombineUnderRoot` for every destination;
- caps each entry at 3 GB;
- computes SHA-256 while streaming and enforces per-file SHA-256 and size where specified;
- fails if an expected entry is missing, a planned file was not produced or a `requiredFiles` item is absent;
- never executes anything from an archive.

Integration tests confirm real 7z extraction of the official KCDDLSS archive during hardware installation and synthetic
zip fixtures for every error path (hash mismatch, missing entry, missing required file, unsafe path traversal).

## Cache management

Settings → Clear component cache deletes cached archives. `offline` mode only uses verified cached/pre-placed archives.
Repair re-acquires from the cache and only downloads when the archive is missing.
