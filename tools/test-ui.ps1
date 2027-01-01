# Runs the automated GUI (FlaUI/UIA) tests against a real application process.
# Requirements: Windows desktop session, .NET 10 SDK, the built/published application, the real Kingdom Come: Deliverance
# 1.9.8 binaries (used only as an isolated fixture copy) and cached official KCDDLSS-2.0.5.7z + NVIDIA DLSS SDK archives
# (override with KCDNE_UI_CACHE_ARCHIVE / KCDNE_UI_DLSS_SDK_ARCHIVE). Tests never touch the real game folder or app data.
# Usage: powershell -ExecutionPolicy Bypass -File tools\test-ui.ps1 [-Configuration Release] [-ExePath <path>]
param(
    [string]$Configuration = 'Release',
    [string]$ExePath = ''
)
. (Join-Path $PSScriptRoot 'common.ps1')
$root = $script:RepoRoot
$proj = Join-Path $root 'tests\KcdNeuralEdition.UiTests\KcdNeuralEdition.UiTests.csproj'
$resultsDir = Join-Path $root 'artifacts\ui-test-results'
New-Item -ItemType Directory -Path $resultsDir -Force | Out-Null
if ($ExePath) { $env:KCDNE_UI_EXE = $ExePath }
Invoke-Dotnet test $proj -c $Configuration --nologo --logger "trx;LogFileName=KcdNeuralEdition.UiTests.trx" --results-directory $resultsDir
Write-Host ("UI test results: {0}" -f $resultsDir)
