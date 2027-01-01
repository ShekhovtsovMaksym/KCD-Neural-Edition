# Builds the whole KCD Neural Edition solution (Release by default).
# Usage: powershell -ExecutionPolicy Bypass -File tools\build.ps1 [-Configuration Release] [-NoRestore]
param(
    [string]$Configuration = 'Release',
    [switch]$NoRestore
)
. (Join-Path $PSScriptRoot 'common.ps1')
$solution = Join-Path $script:RepoRoot 'KcdNeuralEdition.sln'
if (-not $NoRestore) {
    Invoke-Dotnet restore $solution
}
Invoke-Dotnet build $solution -c $Configuration --no-restore -nologo --verbosity minimal
Write-Host "Build succeeded ($Configuration): $solution"
