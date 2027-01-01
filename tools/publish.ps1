# Publishes the single-file self-contained application and assembles the public release artifacts:
#   artifacts/KCD-Neural-Edition-v<version>-win-x64.exe
#   artifacts/KCD-Neural-Edition-v<version>-portable.zip
#   artifacts/KCD-Neural-Edition-v<version>-amd-test.zip
#   artifacts/KCD-Neural-Edition-v<version>-nvidia-test.zip
#   artifacts/KCD-Neural-Edition-v<version>-sbom.json
#   artifacts/SHA256SUMS.txt
#   artifacts/RELEASE-NOTES.md
# The version comes from the single source of truth: KcdNeuralVersion in Directory.Build.props.
# Usage: powershell -ExecutionPolicy Bypass -File tools\publish.ps1 [-SkipTests]
param(
    [switch]$SkipTests
)
. (Join-Path $PSScriptRoot 'common.ps1')
Add-Type -AssemblyName System.IO.Compression.FileSystem
Add-Type -AssemblyName System.IO.Compression

$root = $script:RepoRoot
[xml]$propsXml = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8
$version = ([string]$propsXml.Project.PropertyGroup.KcdNeuralVersion).Trim()
if ([string]::IsNullOrWhiteSpace($version)) { throw 'KcdNeuralVersion is missing in Directory.Build.props.' }
Write-Host ("Building release {0}" -f $version)

$artifacts = Join-Path $root 'artifacts'
$publishDir = Join-Path $artifacts 'publish\win-x64'
$stageDir = Join-Path $artifacts 'stage'
if (Test-Path $publishDir) { Remove-Item -LiteralPath $publishDir -Recurse -Force }
if (Test-Path $stageDir) { Remove-Item -LiteralPath $stageDir -Recurse -Force }
New-Item -ItemType Directory -Path $publishDir -Force | Out-Null
New-Item -ItemType Directory -Path $stageDir -Force | Out-Null

if (-not $SkipTests) {
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'test.ps1') -Configuration Release
    if ($LASTEXITCODE -ne 0) { throw 'Tests failed; publish aborted.' }
}

$appProj = Join-Path $root 'src\KcdNeuralEdition.App\KcdNeuralEdition.App.csproj'
Invoke-Dotnet publish $appProj -c Release -r win-x64 --self-contained true -o $publishDir `
    '-p:PublishSingleFile=true' '-p:IncludeNativeLibrariesForSelfExtract=true' '-p:EnableCompressionInSingleFile=true' `
    '-p:DebugType=none' '-p:DebugSymbols=false' '-p:PublishReadyToRun=false' '-p:SatelliteResourceLanguages=en' -nologo --verbosity minimal

$exeSource = Join-Path $publishDir 'KcdNeuralEdition.exe'
if (-not (Test-Path $exeSource)) { throw "Published EXE not found: $exeSource" }

function New-ZipFromFolder {
    param([string]$SourceDir, [string]$ZipPath)
    if (Test-Path $ZipPath) { Remove-Item -LiteralPath $ZipPath -Force }
    [IO.Compression.ZipFile]::CreateFromDirectory($SourceDir, $ZipPath, [IO.Compression.CompressionLevel]::Optimal, $false, [Text.Encoding]::UTF8)
}

function Copy-CommonDocs {
    param([string]$TargetDir)
    foreach ($f in @('LICENSE', 'THIRD-PARTY-NOTICES.md')) {
        Copy-Item -LiteralPath (Join-Path $root $f) -Destination (Join-Path $TargetDir $f) -Force
    }
    $licDir = Join-Path $TargetDir 'licenses'
    New-Item -ItemType Directory -Path $licDir -Force | Out-Null
    if (Test-Path (Join-Path $root 'licenses\third-party')) {
        Copy-Item -Path (Join-Path $root 'licenses\third-party\*') -Destination $licDir -Force
    }
}

# ---- 1. Main EXE artifact -------------------------------------------------------------------
$exeArtifact = Join-Path $artifacts ("KCD-Neural-Edition-v{0}-win-x64.exe" -f $version)
Copy-Item -LiteralPath $exeSource -Destination $exeArtifact -Force

# ---- 2. Portable ZIP ------------------------------------------------------------------------
$portableDir = Join-Path $stageDir 'portable'
New-Item -ItemType Directory -Path $portableDir -Force | Out-Null
Copy-Item -LiteralPath $exeSource -Destination (Join-Path $portableDir 'KcdNeuralEdition.exe') -Force
Set-Content -LiteralPath (Join-Path $portableDir 'portable.flag') -Value ("KCD Neural Edition {0} portable mode. Keep this file next to the EXE to store settings, cache and backups in the data folder beside it." -f $version) -Encoding ASCII
Copy-CommonDocs $portableDir
foreach ($f in @('README.md', 'README.ru.md', 'README.fr.md', 'CHANGELOG.md')) {
    if (Test-Path (Join-Path $root $f)) { Copy-Item -LiteralPath (Join-Path $root $f) -Destination (Join-Path $portableDir $f) -Force }
}
$portableZip = Join-Path $artifacts ("KCD-Neural-Edition-v{0}-portable.zip" -f $version)
New-ZipFromFolder $portableDir $portableZip

# ---- 3. AMD regression test pack ------------------------------------------------------------
$amdDir = Join-Path $stageDir 'amd-test'
New-Item -ItemType Directory -Path $amdDir -Force | Out-Null
Copy-Item -LiteralPath $exeSource -Destination (Join-Path $amdDir 'KCD-Neural-Edition.exe') -Force
foreach ($f in @('START-AMD-TEST.cmd', 'COLLECT-RESULTS.cmd', 'RESTORE.cmd', 'README-AMD-TEST.md')) {
    Copy-Item -LiteralPath (Join-Path $root ("packaging\amd-test\" + $f)) -Destination (Join-Path $amdDir $f) -Force
}
Copy-CommonDocs $amdDir
$amdZip = Join-Path $artifacts ("KCD-Neural-Edition-v{0}-amd-test.zip" -f $version)
New-ZipFromFolder $amdDir $amdZip

# ---- 4. NVIDIA test pack --------------------------------------------------------------------
$nvidiaDir = Join-Path $stageDir 'nvidia-test'
New-Item -ItemType Directory -Path $nvidiaDir -Force | Out-Null
Copy-Item -LiteralPath $exeSource -Destination (Join-Path $nvidiaDir 'KCD-Neural-Edition.exe') -Force
foreach ($f in @('START-NVIDIA-TEST.cmd', 'COLLECT-RESULTS.cmd', 'RESTORE.cmd', 'README-NVIDIA-TEST.md')) {
    Copy-Item -LiteralPath (Join-Path $root ("packaging\nvidia-test\" + $f)) -Destination (Join-Path $nvidiaDir $f) -Force
}
Copy-CommonDocs $nvidiaDir
$nvidiaZip = Join-Path $artifacts ("KCD-Neural-Edition-v{0}-nvidia-test.zip" -f $version)
New-ZipFromFolder $nvidiaDir $nvidiaZip

# ---- 5. Release notes, SBOM, checksums ------------------------------------------------------
$releaseNotes = Join-Path $root 'packaging\RELEASE-NOTES.md'
$notesText = [IO.File]::ReadAllText($releaseNotes, [Text.Encoding]::UTF8)
if ($notesText -notmatch [Regex]::Escape($version)) { throw ("packaging\RELEASE-NOTES.md does not mention the version {0}" -f $version) }
Copy-Item -LiteralPath $releaseNotes -Destination (Join-Path $artifacts 'RELEASE-NOTES.md') -Force

$components = (Get-Content -LiteralPath (Join-Path $root 'manifests\components.json') -Raw -Encoding UTF8 | ConvertFrom-Json).components
$sbomComponents = @()
foreach ($c in $components) {
    $sbomComponents += [ordered]@{
        type = 'library'; name = $c.name; version = $c.version; author = $c.author; projectUrl = $c.projectUrl
        license = $c.license; acquisitionMethod = $c.acquisitionMethod; redistributable = $c.redistributable
        archiveName = $c.archiveName; sha256 = $c.sha256; bundledInRelease = $false
    }
}
foreach ($p in @(
    @{ name = 'SharpCompress'; version = '1.0.0'; license = 'MIT'; role = 'runtime dependency (archive extraction, bundled inside the EXE)' },
    @{ name = '.NET Runtime'; version = '10.0 (LTS, win-x64)'; license = 'MIT'; role = 'self-contained runtime bundled inside the EXE' }
)) { $sbomComponents += [ordered]@{ type = 'library'; name = $p.name; version = $p.version; license = $p.license; role = $p.role; bundledInRelease = $true } }
$sbom = [ordered]@{
    bomFormat = 'KCD-Neural-Edition-SBOM'; specVersion = '1.0'; version = $version
    metadata = [ordered]@{ timestamp = (Get-Date).ToUniversalTime().ToString('o'); component = [ordered]@{ name = 'KCD-Neural-Edition'; version = $version; license = 'MIT' }; note = 'Application source code is MIT-licensed. Third-party components are not bundled in public artifacts and are downloaded from official sources at the user request (or supplied by the user).' }
    components = $sbomComponents
}
$sbomPath = Join-Path $artifacts ("KCD-Neural-Edition-v{0}-sbom.json" -f $version)
$sbom | ConvertTo-Json -Depth 6 | Set-Content -LiteralPath $sbomPath -Encoding UTF8

$sumLines = @()
foreach ($f in @($exeArtifact, $portableZip, $amdZip, $nvidiaZip, $sbomPath, (Join-Path $artifacts 'RELEASE-NOTES.md'))) {
    $hash = (Get-FileHash -LiteralPath $f -Algorithm SHA256).Hash.ToLowerInvariant()
    $name = [IO.Path]::GetFileName($f)
    $sumLines += ("{0}  {1}" -f $hash, $name)
}
$sumLines | Set-Content -LiteralPath (Join-Path $artifacts 'SHA256SUMS.txt') -Encoding ASCII

Write-Host ''
Write-Host 'Release artifacts:'
foreach ($f in @($exeArtifact, $portableZip, $amdZip, $nvidiaZip, (Join-Path $artifacts 'SHA256SUMS.txt'), (Join-Path $artifacts 'RELEASE-NOTES.md'), $sbomPath)) {
    $item = Get-Item -LiteralPath $f
    Write-Host ("  {0}  ({1:N1} MB)" -f $item.FullName, ($item.Length / 1MB))
}

