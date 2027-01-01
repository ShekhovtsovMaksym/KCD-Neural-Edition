# Checks the development environment: OS, .NET SDK, Git, hardware, game detection, disk space.
# Safe and read-only. Required build tools: Windows x64 + .NET 10 SDK.
# Git, a discrete GPU and a game installation are reported as optional information and never fail the check
# (CI runners have no discrete GPU; unit/integration tests need neither a GPU nor the game).
# Usage: powershell -ExecutionPolicy Bypass -File tools\check-environment.ps1 [-Json]
param([switch]$Json)
$ErrorActionPreference = 'Continue'
$root = Split-Path -Parent $PSScriptRoot
$report = [ordered]@{ ok = $true; problems = @(); items = @() }
function Add-Item([string]$name, [string]$value, [bool]$ok, [bool]$required = $true) {
    $report.items += [ordered]@{ name = $name; value = $value; ok = $ok; required = $required }
    if ($required -and -not $ok) { $report.problems += "${name}: ${value}"; $report.ok = $false }
    if (-not $Json) {
        $color = if ($ok) { 'Green' } elseif ($required) { 'Red' } else { 'Yellow' }
        $tag = if ($ok) { ' OK ' } elseif ($required) { 'FAIL' } else { 'INFO' }
        Write-Host ("[{0}] {1,-22} {2}" -f $tag, $name, $value) -ForegroundColor $color
    }
}

$os = Get-CimInstance Win32_OperatingSystem -ErrorAction SilentlyContinue
$osOk = ($os -ne $null -and [Environment]::Is64BitOperatingSystem)
Add-Item 'Windows' ("{0} (build {1}, {2})" -f $os.Caption, $os.BuildNumber, $os.OSArchitecture) $osOk

$powershellVersion = $PSVersionTable.PSVersion.ToString()
Add-Item 'PowerShell' $powershellVersion ([version]$PSVersionTable.PSVersion -ge [version]'5.1')

$dotnet = $null
if ($env:DOTNET_ROOT -and (Test-Path (Join-Path $env:DOTNET_ROOT 'dotnet.exe'))) { $dotnet = Join-Path $env:DOTNET_ROOT 'dotnet.exe' }
if (-not $dotnet) { $c = Get-Command dotnet -ErrorAction SilentlyContinue; if ($c) { $dotnet = $c.Source } }
if (-not $dotnet) { $local = Join-Path (Split-Path -Parent $root) 'tools\dotnet\dotnet.exe'; if (Test-Path $local) { $dotnet = $local } }
if ($dotnet) {
    $ver = (& $dotnet --version 2>$null | Select-Object -First 1)
    $ok = ($ver -match '^10\.')
    Add-Item '.NET SDK 10' ("{0} ({1})" -f $ver, $dotnet) $ok
    if (-not $ok) { $report.problems += '.NET 10 SDK is required (found ' + $ver + ')' }
} else {
    Add-Item '.NET SDK 10' 'not found (install .NET 10 SDK; see docs/DEVELOPMENT-SETUP.md)' $false
}

$git = Get-Command git -ErrorAction SilentlyContinue
if (-not $git) { $g = Join-Path (Split-Path -Parent $root) 'tools\git\cmd\git.exe'; if (Test-Path $g) { $git = @{ Source = $g } } }
if ($git) { Add-Item 'Git' (& $git.Source --version 2>$null) $true $false } else { Add-Item 'Git' 'not found (optional for build/tests; needed for commits)' $false $false }

$gpus = @(Get-CimInstance Win32_VideoController -ErrorAction SilentlyContinue)
$gpuText = ($gpus | ForEach-Object { $_.Name }) -join '; '
if (-not $gpuText) { $gpuText = 'none detected' }
$hasDiscrete = $false
foreach ($g in $gpus) { if ($g.Name -match 'NVIDIA|Radeon RX|Arc') { $hasDiscrete = $true } }
Add-Item 'GPU (WMI names)' $gpuText ([bool]$hasDiscrete) $false
$smi = Get-Command nvidia-smi -ErrorAction SilentlyContinue
if ($smi) { $mem = (& $smi.Source --query-gpu=name,driver_version,memory.total --format=csv,noheader 2>$null | Select-Object -First 1); Add-Item 'NVIDIA (nvidia-smi)' $mem $true $false }

$drive = Get-PSDrive -Name ($root.Substring(0, 1)) -ErrorAction SilentlyContinue
if ($drive) { Add-Item 'Free space (repo drive)' ("{0:N1} GB" -f ($drive.Free / 1GB)) ($drive.Free -gt 2GB) } else { Add-Item 'Free space (repo drive)' 'unknown' $true }

# Game detection through the built CLI when available (read-only --detect)
[xml]$propsXml = Get-Content -LiteralPath (Join-Path $root 'Directory.Build.props') -Raw -Encoding UTF8
$version = ([string]$propsXml.Project.PropertyGroup.KcdNeuralVersion).Trim()
$exeCandidates = @(
    (Join-Path $root ("artifacts\KCD-Neural-Edition-v{0}-win-x64.exe" -f $version)),
    (Join-Path $root 'src\KcdNeuralEdition.Cli\bin\Release\net10.0-windows\kcdne.exe'),
    (Join-Path $root 'src\KcdNeuralEdition.Cli\bin\Debug\net10.0-windows\kcdne.exe')
)
$exe = $exeCandidates | Where-Object { Test-Path $_ } | Select-Object -First 1
if ($exe) {
    $detect = & $exe --detect --json 2>$null | Out-String
    $hasGame = ($LASTEXITCODE -eq 0)
    Add-Item 'Game detection' ($(if ($hasGame) { 'Kingdom Come: Deliverance found (see --detect)' } else { 'not found on this machine (optional; tests run without the game)' })) $true $false
} else {
    Add-Item 'Game detection' 'app not built yet (run tools\build.ps1 or tools\publish.ps1)' $true $false
}

if ($Json) { $report | ConvertTo-Json -Depth 5 } else {
    Write-Host ''
    if ($report.ok) { Write-Host 'Environment check PASSED (required build tools present)' -ForegroundColor Green; exit 0 }
    Write-Host ('Environment check FAILED: ' + ($report.problems -join '; ')) -ForegroundColor Red
}
if ($report.ok) { exit 0 } else { exit 1 }
