# Shared helpers for build/test/publish scripts. Windows PowerShell 5.1 compatible. ASCII only.
$ErrorActionPreference = 'Stop'
$script:RepoRoot = Split-Path -Parent $PSScriptRoot

function Find-Dotnet {
    if ($env:DOTNET_ROOT) {
        $candidate = Join-Path $env:DOTNET_ROOT 'dotnet.exe'
        if (Test-Path $candidate) { return $candidate }
    }
    $cmd = Get-Command dotnet -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    $fallbacks = @(
        (Join-Path (Split-Path -Parent $script:RepoRoot) 'tools\dotnet\dotnet.exe'),
        (Join-Path $env:LOCALAPPDATA 'Microsoft\dotnet\dotnet.exe'),
        'C:\Program Files\dotnet\dotnet.exe'
    )
    foreach ($f in $fallbacks) { if ($f -and (Test-Path $f)) { return $f } }
    throw 'dotnet SDK not found. Install .NET 10 SDK (see docs/22-development-environment.md) or set DOTNET_ROOT.'
}

function Invoke-Dotnet {
    # Simple function (no CmdletBinding): all arguments are forwarded verbatim to dotnet.
    $dotnet = Find-Dotnet
    $env:DOTNET_CLI_TELEMETRY_OPTOUT = '1'
    $env:DOTNET_NOLOGO = '1'
    [Console]::OutputEncoding = New-Object System.Text.UTF8Encoding($false)
    & $dotnet @args
    if ($LASTEXITCODE -ne 0) { throw ("dotnet " + ($args -join ' ') + " failed with exit code $LASTEXITCODE") }
}
