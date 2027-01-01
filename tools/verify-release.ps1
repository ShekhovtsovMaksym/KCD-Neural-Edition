# Verifies the public release artifacts: presence, checksums, ZIP contents, no forbidden files or personal data.
# Usage: powershell -ExecutionPolicy Bypass -File tools\verify-release.ps1 [-ArtifactsDir <path>]
param(
    [string]$ArtifactsDir = ''
)
$ErrorActionPreference = 'Stop'
Add-Type -AssemblyName System.IO.Compression.FileSystem
$root = Split-Path -Parent $PSScriptRoot
if (-not $ArtifactsDir) { $ArtifactsDir = Join-Path $root 'artifacts' }
[xml]$propsXml = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8
$version = ([string]$propsXml.Project.PropertyGroup.KcdNeuralVersion).Trim()
$failures = New-Object System.Collections.Generic.List[string]
$warnings = New-Object System.Collections.Generic.List[string]

function Fail([string]$m) { $script:failures.Add($m); Write-Host ("  [FAIL] " + $m) -ForegroundColor Red }
function Pass([string]$m) { Write-Host ("  [ OK ] " + $m) -ForegroundColor Green }
function Warn([string]$m) { $script:warnings.Add($m); Write-Host ("  [WARN] " + $m) -ForegroundColor Yellow }

Write-Host "Verifying release artifacts in $ArtifactsDir"
$expected = @(
    ("KCD-Neural-Edition-v{0}-win-x64.exe" -f $version),
    ("KCD-Neural-Edition-v{0}-portable.zip" -f $version),
    ("KCD-Neural-Edition-v{0}-amd-test.zip" -f $version),
    ("KCD-Neural-Edition-v{0}-nvidia-test.zip" -f $version),
    ("KCD-Neural-Edition-v{0}-sbom.json" -f $version),
    'SHA256SUMS.txt',
    'RELEASE-NOTES.md'
)
foreach ($n in $expected) {
    $p = Join-Path $ArtifactsDir $n
    if (-not (Test-Path -LiteralPath $p)) { Fail "Missing artifact: $n" } else { Pass ("Present: {0} ({1:N1} MB)" -f $n, ((Get-Item $p).Length / 1MB)) }
}
if ($failures.Count -gt 0) { Write-Host "Release verification FAILED"; exit 1 }

# --- SHA256SUMS.txt ---
$sumsFile = Join-Path $ArtifactsDir 'SHA256SUMS.txt'
$sums = @{}
foreach ($line in Get-Content -LiteralPath $sumsFile -Encoding ASCII) {
    if ($line -match '^([0-9a-fA-F]{64})\s+\*?(.+)$') { $sums[$Matches[2].Trim()] = $Matches[1].ToLowerInvariant() }
}
foreach ($n in @($expected | Where-Object { $_ -ne 'SHA256SUMS.txt' -or $true })) {
    if ($n -eq 'SHA256SUMS.txt') { continue }
    $p = Join-Path $ArtifactsDir $n
    $actual = (Get-FileHash -LiteralPath $p -Algorithm SHA256).Hash.ToLowerInvariant()
    if (-not $sums.ContainsKey($n)) { Fail "SHA256SUMS.txt has no entry for $n" }
    elseif ($sums[$n] -ne $actual) { Fail "SHA-256 mismatch for $n" }
    else { Pass "SHA-256 matches manifest: $n" }
}

# --- SBOM ---
try {
    $sbom = Get-Content -LiteralPath (Join-Path $ArtifactsDir ("KCD-Neural-Edition-v{0}-sbom.json" -f $version)) -Raw -Encoding UTF8 | ConvertFrom-Json
    if ($sbom.components.Count -lt 5) { Fail 'SBOM has too few components' } else { Pass ("SBOM valid JSON with {0} components" -f $sbom.components.Count) }
    foreach ($c in $sbom.components) {
        if ($c.bundledInRelease -eq $true -and $c.name -notmatch 'SharpCompress|\.NET Runtime') { Fail ("Unexpected bundled component in SBOM: " + $c.name) }
    }
} catch { Fail ("SBOM is not valid JSON: " + $_.Exception.Message) }

# --- ZIP contents ---
$forbiddenNames = '(?i)(KingdomCome\.exe|WHGame\.dll|nvngx_dlssnr|nvngx_dlss\.dll|nvngx_dlssg|KCDDLSS\.asi|KCDDLSS\.log|\.bin$|\.sav$|\.log$|\.pdb$|steam_api64|AMD-Reference|NVIDIA-Reference|(^|[\\/])backups?[\\/]|sl\.interposer|amd_fidelityfx|\.kcdne-|credential|secret|\.pfx$|\.key$)'
$forbiddenText = @(
    '(?i)[A-Z]:[\\/]+Users[\\/]+(?!<USER)',
    '(?i)D:[\\/]+DEV[\\/]+KCDNR',
    '(?i)E:[\\/]+SteamLibrary',
    '(?i)C:[\\/]+Users[\\/]+Intel',
    '(?i)AppData[\\/]+Local[\\/]+AMDNR[\\/]+mochi',
    '(?i)(api[_-]?key|token|password)\s*[:=]\s*[A-Za-z0-9_\-]{12,}'
)
$textExt = '\.(md|txt|json|cmd|ps1|flag|yml|yaml|xml|csv)$'
foreach ($zipName in @(("KCD-Neural-Edition-v{0}-portable.zip" -f $version), ("KCD-Neural-Edition-v{0}-amd-test.zip" -f $version), ("KCD-Neural-Edition-v{0}-nvidia-test.zip" -f $version))) {
    $zipPath = Join-Path $ArtifactsDir $zipName
    Write-Host "Inspecting $zipName"
    $zip = [IO.Compression.ZipFile]::OpenRead($zipPath)
    try {
        $names = @($zip.Entries | ForEach-Object { $_.FullName })
        foreach ($n in $names) {
            if ($n -match $forbiddenNames) { Fail ("Forbidden entry in ${zipName}: $n") }
            if ($n -match '\.\.' -or $n.StartsWith('/') -or $n.StartsWith('\')) { Fail ("Unsafe entry path in ${zipName}: $n") }
        }
        $hasExe = $false
        foreach ($e in $zip.Entries) {
            if ($e.FullName -match '(?i)\.exe$') {
                $hasExe = $true
                if ($e.FullName -notmatch 'KcdNeuralEdition\.exe|KCD-Neural-Edition\.exe') { Fail ("Unexpected EXE in ${zipName}: " + $e.FullName) }
                if ($e.Length -lt 20MB) { Fail ("EXE suspiciously small in ${zipName}: " + $e.Length) }
            }
            if ($e.FullName -match $textExt) {
                $reader = New-Object IO.StreamReader($e.Open(), [Text.Encoding]::UTF8)
                $text = $reader.ReadToEnd(); $reader.Close()
                foreach ($rx in $forbiddenText) {
                    if ($text -match $rx) { Fail ("Forbidden personal/secret text in ${zipName}!/" + $e.FullName + " (pattern " + $rx + ")") }
                }
            }
        }
        if (-not $hasExe) { Fail "No application EXE inside $zipName" } else { Pass "$zipName contents verified ($($names.Count) entries, no forbidden files or personal paths)" }
        if ($zipName -like '*amd-test*') {
            foreach ($req in @('KCD-Neural-Edition.exe', 'START-AMD-TEST.cmd', 'COLLECT-RESULTS.cmd', 'RESTORE.cmd', 'README-AMD-TEST.md')) {
                if ($names -notcontains $req) { Fail "AMD test pack is missing $req" }
            }
        }
        if ($zipName -like '*nvidia-test*') {
            foreach ($req in @('KCD-Neural-Edition.exe', 'START-NVIDIA-TEST.cmd', 'COLLECT-RESULTS.cmd', 'RESTORE.cmd', 'README-NVIDIA-TEST.md')) {
                if ($names -notcontains $req) { Fail "NVIDIA test pack is missing $req" }
            }
        }
        if ($zipName -like '*portable*' -and ($names -notcontains 'portable.flag')) { Fail 'Portable ZIP is missing portable.flag' }
    } finally { $zip.Dispose() }
}

# --- EXE metadata ---
$exePath = Join-Path $ArtifactsDir ("KCD-Neural-Edition-v{0}-win-x64.exe" -f $version)
$vi = [Diagnostics.FileVersionInfo]::GetVersionInfo($exePath)
Write-Host ("EXE metadata: Product='{0}' ProductVersion='{1}' FileVersion='{2}'" -f $vi.ProductName, $vi.ProductVersion, $vi.FileVersion)
if ($vi.ProductName -ne 'KCD Neural Edition') { Fail 'EXE ProductName metadata mismatch' } else { Pass 'EXE product metadata' }
$productVersion = ($vi.ProductVersion -split '\+')[0]
if ($productVersion -ne $version) { Fail ("EXE ProductVersion '" + $vi.ProductVersion + "' does not match version $version") } else { Pass ('EXE version metadata ' + $vi.ProductVersion) }
if ((Get-Item $exePath).Length -lt 20MB) { Fail 'Single-file EXE is unexpectedly small' } else { Pass 'Single-file EXE size is plausible' }

Write-Host ''
if ($failures.Count -gt 0) {
    Write-Host ("RELEASE VERIFICATION FAILED ({0} problem(s))" -f $failures.Count) -ForegroundColor Red
    exit 1
}
Write-Host ("RELEASE VERIFICATION PASSED with {0} warning(s)" -f $warnings.Count) -ForegroundColor Green
exit 0


