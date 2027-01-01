# Runs every automated test project with one command (Unit, Integration, EndToEnd).
# Usage: powershell -ExecutionPolicy Bypass -File tools\test.ps1 [-Configuration Release] [-NoBuild] [-Filter <expr>]
param(
    [string]$Configuration = 'Release',
    [switch]$NoBuild,
    [string]$Filter = ''
)
. (Join-Path $PSScriptRoot 'common.ps1')
$solution = Join-Path $script:RepoRoot 'KcdNeuralEdition.sln'
if (-not $NoBuild) {
    Invoke-Dotnet build $solution -c $Configuration -nologo --verbosity minimal
}
$projects = @(
    'tests\KcdNeuralEdition.UnitTests\KcdNeuralEdition.UnitTests.csproj',
    'tests\KcdNeuralEdition.IntegrationTests\KcdNeuralEdition.IntegrationTests.csproj',
    'tests\KcdNeuralEdition.EndToEndTests\KcdNeuralEdition.EndToEndTests.csproj'
)
$resultsDir = Join-Path $script:RepoRoot 'artifacts\test-results'
New-Item -ItemType Directory -Path $resultsDir -Force | Out-Null
$failed = 0
$total = 0
$passed = 0
foreach ($p in $projects) {
    $proj = Join-Path $script:RepoRoot $p
    $name = [IO.Path]::GetFileNameWithoutExtension($proj)
    $trx = Join-Path $resultsDir ($name + '.trx')
    $dotnetArgs = @('test', $proj, '-c', $Configuration, '--no-build', '--nologo', '--logger', ('trx;LogFileName=' + $trx), '--results-directory', $resultsDir)
    if ($Filter) { $dotnetArgs += @('--filter', $Filter) }
    & (Find-Dotnet) @dotnetArgs
    $code = $LASTEXITCODE
    $counts = @{ total = 0; passed = 0; failed = 0 }
    if (Test-Path $trx) {
        try {
            [xml]$xml = Get-Content -LiteralPath $trx -Encoding UTF8
            $c = $xml.TestRun.ResultSummary.Counters
            $counts.total = [int]$c.total
            $counts.passed = [int]$c.passed
            $counts.failed = [int]$c.failed + [int]$c.error
        } catch { }
    }
    $total += $counts.total; $passed += $counts.passed; $failed += $counts.failed
    $status = if ($code -eq 0) { 'PASS' } else { 'FAIL' }
    Write-Host ("[{0}] {1}: total={2} passed={3} failed={4}" -f $status, $name, $counts.total, $counts.passed, $counts.failed)
    if ($code -ne 0 -and $counts.failed -eq 0) { $failed++ }
}
$summary = [ordered]@{ generatedUtc = (Get-Date).ToUniversalTime().ToString('o'); total = $total; passed = $passed; failed = $failed }
$summary | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $resultsDir 'summary.json') -Encoding UTF8
Write-Host ("TOTAL: {0} tests, {1} passed, {2} failed" -f $total, $passed, $failed)
if ($failed -gt 0) { exit 1 } else { exit 0 }
