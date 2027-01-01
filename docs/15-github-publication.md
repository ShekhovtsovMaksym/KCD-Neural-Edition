# 15. GitHub Publication

KCD Neural Edition is published as a public open-source repository:

- Repository: <https://github.com/ShekhovtsovMaksym/KCD-Neural-Edition> (PUBLIC)
- Default branch: `main`
- License: MIT (own source code and documentation only)
- Language: English is the primary language; Russian and French README translations are maintained.

## What is in the public repository

- Own source code (`src/`), tests (`tests/`), build/release scripts (`tools/`), catalogs and profiles (`manifests/`,
  `profiles/`, `resources/`), packaging sources, third-party license texts, public documentation (`docs/`), original
  branding and screenshots of the real application, GitHub workflows and community templates.
- Only files tracked in Git are public. Build output, release artifacts, logs, local data directories, downloaded
  components and private hardware evidence are ignored and never committed.

## What is never in the public repository or public Release assets

Terrible ideas that are explicitly forbidden: game executables/DLLs/resources/saves, reference game copies, user logs,
diagnostic archives with personal data, local absolute paths, machine names, secrets, neural network weights (`*.bin`),
`nvngx_dlssnr.dll`, driver/NVIDIA/AMDNR/OptiScaler/FidelityFX/XeSS binaries or archives, third-party test packs and
backup archives. `tools/verify-portability.ps1`, `tools/verify-release.ps1`, `.gitignore` and CI enforce this.

## Workflows and Release policy

- Push/PR to `main`: `build.yml` and `tests.yml` (read-only).
- `release-preparation.yml` (manual only, read-only): build, test, publish and verify release candidates; uploads public candidate
  files and internal test packs as workflow artifacts. It never creates a GitHub Release.
- `publish-release-manual.yml` (manual only, `contents: write`): requires an existing tag matching `v<KcdNeuralVersion>` and the
  literal confirmation `PUBLISH`. It attaches only user-facing files: EXE, portable ZIP, SBOM, `SHA256SUMS.txt`,
  `RELEASE-NOTES.md`. Alpha/beta/rc versions are normally pre-releases; the owner may publish an alpha as Latest for visibility (alpha.4 is published this way and clearly marked alpha). Internal AMD/NVIDIA test packs are never
  attached.
- No push, tag or pull request publishes a Release automatically. Public binary Release publication requires the owner's
  explicit decision and is first prepared as a Draft Release.

## Repository settings

- Description: open-source Windows installer and graphics manager for Kingdom Come: Deliverance with DLSS, DLAA, FSR and
  optional Neural Rendering community integrations.
- Topics: `kingdom-come-deliverance`, `kcd`, `dlss`, `dlaa`, `fsr`, `fsr4`, `optiscaler`, `neural-rendering`, `amd`,
  `nvidia`, `radeon`, `geforce`, `cryengine`, `game-modding`, `graphics`, `upscaling`, `windows`, `dotnet`, `wpf`,
  `installer`.
- Issues enabled with templates for Bug Report, Feature Request, Compatibility Report and Installation Problem.
- Security policy: private reporting via GitHub Security Advisories (`SECURITY.md`).
- Wiki/Discussions are not used; documentation lives in `docs/` and the READMEs.

## Publishing a new version (maintainer)

1. Update `KcdNeuralVersion` in `Directory.Build.props`, `packaging/RELEASE-NOTES.md`, `CHANGELOG.md` and status docs.
2. Run `tools\start-here.ps1`, `tools\publish.ps1`, `tools\verify-release.ps1`, `tools\verify-portability.ps1`.
3. Commit, tag `v<version>` and push the branch and tag. Tag push does not publish anything.
4. Start the `release-preparation` workflow manually and confirm all jobs pass.
5. With the owner's explicit approval, start `publish-release` manually with the tag and `PUBLISH` confirmation.
6. Verify the Release assets and `SHA256SUMS.txt`, and the intended pre-release/latest state (alpha.4 is Latest while clearly marked alpha).
7. Never attach game files, third-party binaries/archives, weights, logs, backups or internal test packs to a Release.

## Clean-clone verification after publication

Clone the public repository by its HTTPS URL into a new folder and run `tools\start-here.ps1`, `tools\publish.ps1
-SkipTests`, `tools\verify-release.ps1`. A successful clone/build/test without access to any private folder confirms the
repository is self-contained. See [BUILDING-FROM-SOURCE.md](BUILDING-FROM-SOURCE.md).
