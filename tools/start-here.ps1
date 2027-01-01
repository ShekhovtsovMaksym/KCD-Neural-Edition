# One-command public entry point for developers and AI agents (Windows PowerShell 5.1+ compatible, ASCII only).
# Checks the toolchain, builds the solution, runs the automated tests and shows how to start the app or tests.
# Usage:
#   powershell -ExecutionPolicy Bypass -File tools\start-here.ps1
#   powershell -ExecutionPolicy Bypass -File tools\start-here.ps1 -SkipTests
#   powershell -ExecutionPolicy Bypass -File tools\start-here.ps1 -Ui
#   powershell -ExecutionPolicy Bypass -File tools\start-here.ps1 -PrepareHardwareTest
#   powershell -ExecutionPolicy Bypass -File tools\start-here.ps1 -Diagnostic
param(
    [switch]$SkipTests,
    [switch]$Ui,
    [switch]$PrepareHardwareTest,
    [switch]$Diagnostic
)
$ErrorActionPreference = 'Stop'
. (Join-Path $PSScriptRoot 'common.ps1')
$root = $script:RepoRoot

function Write-Step([string]$text) { Write-Host ''; Write-Host ("== " + $text) -ForegroundColor Cyan }
function Write-Ok([string]$text) { Write-Host ("  [ OK ] " + $text) -ForegroundColor Green }
function Write-Info([string]$text) { Write-Host ("  [INFO] " + $text) }

Write-Host 'KCD Neural Edition - start here' -ForegroundColor Yellow
Write-Host ("Repository: " + $root)

Write-Step '1. Environment'
$dotnet = $null
try { $dotnet = Find-Dotnet } catch { Write-Host ("  [FAIL] " + $_.Exception.Message) -ForegroundColor Red; exit 1 }
$dotnetVersion = (& $dotnet --version 2>$null | Select-Object -First 1)
Write-Ok (".NET SDK " + $dotnetVersion + " (" + $dotnet + ")")
Write-Ok ("PowerShell " + $PSVersionTable.PSVersion.ToString())

$git = Get-Command git -ErrorAction SilentlyContinue
if (-not $git) {
    $fallback = Join-Path (Split-Path -Parent $root) 'tools\git\cmd\git.exe'
    if (Test-Path $fallback) { $git = @{ Source = $fallback } }
}
if ($git) {
    Write-Ok ((& $git.Source --version 2>$null) + " (" + $git.Source + ")")
    $branch = (& $git.Source -C $root rev-parse --abbrev-ref HEAD 2>$null)
    if ($branch) { Write-Info ("Git branch: " + $branch) }
} else {
    Write-Info 'Git not found (optional for building/testing; install Git for commits and pushes)'
}

Write-Step '2. Hardware and game (informational)'
$gpus = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue | ForEach-Object { $_.Name })
if ($gpus.Count -gt 0) { Write-Info ("GPU: " + ($gpus -join '; ')) } else { Write-Info 'GPU: not detected' }
Write-Info 'Game detection is available after the build via: kcdne.exe --detect (or the published app --detect)'
Write-Info 'Unit/integration/end-to-end tests need no GPU, no game and no internet.'

Write-Step '3. Dependencies and build'
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'verify-portability.ps1')
if ($LASTEXITCODE -ne 0) { Write-Host '  [FAIL] Portability check failed.' -ForegroundColor Red; exit 1 }
& powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'build.ps1')
if ($LASTEXITCODE -ne 0) { Write-Host '  [FAIL] Build failed.' -ForegroundColor Red; exit 1 }
Write-Ok 'Build succeeded'

if (-not $SkipTests) {
    Write-Step '4. Automated tests (Unit + Integration + EndToEnd)'
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'test.ps1') -NoBuild
    if ($LASTEXITCODE -ne 0) { Write-Host '  [FAIL] Tests failed.' -ForegroundColor Red; exit 1 }
    Write-Ok 'All automated tests passed'
} else {
    Write-Step '4. Automated tests skipped (-SkipTests)'
}

if ($PrepareHardwareTest) {
    Write-Step '5. Prepare hardware test packs'
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'publish.ps1') -SkipTests
    if ($LASTEXITCODE -ne 0) { Write-Host '  [FAIL] Publish failed.' -ForegroundColor Red; exit 1 }
    & powershell -NoProfile -ExecutionPolicy Bypass -File (Join-Path $PSScriptRoot 'verify-release.ps1')
    if ($LASTEXITCODE -ne 0) { Write-Host '  [FAIL] Release verification failed.' -ForegroundColor Red; exit 1 }
    Write-Ok 'Hardware test packs are in the artifacts folder (see docs/HARDWARE-TESTING.md)'
}

if ($Diagnostic) {
    Write-Step '6. Sanitized diagnostic report'
    $cli = Join-Path $root 'src\KcdNeuralEdition.Cli\bin\Release\net10.0-windows\kcdne.exe'
    if (Test-Path $cli) {
        $outDir = Join-Path $root 'artifacts'
        New-Item -ItemType Directory -Path $outDir -Force | Out-Null
        $zip = Join-Path $outDir 'start-here-diagnostic.zip'
        & $cli --diagnose --output $zip
        if (Test-Path $zip) { Write-Ok ("Diagnostic archive (sanitized, local only): " + $zip) }
        else { Write-Info 'No diagnostic archive was created (this is normal when the game/app data is not present on this PC).' }
    } else {
        Write-Info 'Built CLI not found; run the build first.'
    }
}

Write-Step 'Next steps'
Write-Info 'GUI from source:    dotnet run --project src\KcdNeuralEdition.App'
Write-Info 'CLI from source:    dotnet run --project src\KcdNeuralEdition.Cli -- --list-profiles'
Write-Info 'Published EXE:      tools\publish.ps1  ->  artifacts\KCD-Neural-Edition-v<version>-win-x64.exe'
Write-Info 'GUI tests (FlaUI):  tools\test-ui.ps1  (needs desktop, real 1.9.8 game binaries + cached component archives)'
Write-Info 'Documentation:      docs\DEVELOPMENT-SETUP.md, docs\BUILDING-FROM-SOURCE.md, docs\HARDWARE-TESTING.md'
Write-Host ''
Write-Host 'START HERE: READY' -ForegroundColor Green
if ($Ui) {
    Write-Step 'Launching the WPF application from source'
    & $dotnet run --project (Join-Path $root 'src\KcdNeuralEdition.App\KcdNeuralEdition.App.csproj') -c Release --no-build
}
exit 0
