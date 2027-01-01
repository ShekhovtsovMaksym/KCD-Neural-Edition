# Portability and publication-hygiene audit:
#   - no hardcoded personal paths, machine names, secrets or internal reference folders in source/config/docs;
#   - no binary payloads, archives, weights or game files inside the repository (outside build output);
#   - required public project structure present (community files, workflows, docs, tools);
#   - workflows never publish a GitHub Release automatically on push/tag;
#   - tracked Git files contain nothing forbidden.
# Usage: powershell -ExecutionPolicy Bypass -File tools\verify-portability.ps1
$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$failures = New-Object System.Collections.Generic.List[string]
function Fail([string]$m) { $script:failures.Add($m); Write-Host ("  [FAIL] " + $m) -ForegroundColor Red }
function Pass([string]$m) { Write-Host ("  [ OK ] " + $m) -ForegroundColor Green }

$scanDirs = @('src', 'tools', 'packaging', 'manifests', 'profiles', 'resources', '.github', 'docs')
$textExt = @('.cs', '.xaml', '.csproj', '.props', '.sln', '.json', '.ps1', '.cmd', '.yml', '.yaml', '.md', '.txt', '.xml', '.config', '.manifest', '.editorconfig')
$codeFiles = @()
foreach ($d in $scanDirs) {
    $full = Join-Path $root $d
    if (Test-Path $full) {
        $codeFiles += Get-ChildItem -LiteralPath $full -Recurse -File | Where-Object {
            $_.FullName -notmatch '[\\/](bin|obj|artifacts)[\\/]' -and $_.Extension -in $textExt
        }
    }
}
$rootFiles = @('Directory.Build.props', 'KcdNeuralEdition.sln', '.gitignore', '.gitattributes', '.editorconfig', 'README.md', 'README.ru.md', 'README.fr.md', 'CHANGELOG.md', 'CONTRIBUTING.md', 'SECURITY.md', 'CODE_OF_CONDUCT.md', 'THIRD-PARTY-NOTICES.md', 'AGENTS.md', 'PROJECT_STATE.md', 'NEXT-AGENT-START-HERE.md', '00-START-HERE.md')
foreach ($f in $rootFiles) {
    $p = Join-Path $root $f
    if (Test-Path $p) { $codeFiles += Get-Item $p }
}

$patterns = @(
    @{ rx = '(?i)[A-Z]:[\\/]+Users[\\/]+(?!<USER>|<USER_PROFILE>|<PATH>|<user>)'; why = 'hardcoded user profile path' },
    @{ rx = '(?i)D:\\DEV\\KCDNR'; why = 'absolute workspace path' },
    @{ rx = '(?i)C:\\KCD-Backups|C:/KCD-Backups|KCD-Backups'; why = 'local backup path' },
    @{ rx = '(?i)E:\\SteamLibrary|D:\\SteamLibrary|C:\\KCD-Shots'; why = 'local library/screenshot path' },
    @{ rx = '(?i)Intel i5 12600k|12600K|i7-14700F|ASUS|SK hynix|Force MP600|NVMe'; why = 'developer machine identifier' },
    @{ rx = '(?i)(?:^|[^A-Za-z])(?:sk-[A-Za-z0-9]{20,}|ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})'; why = 'possible secret token' },
    @{ rx = '-----BEGIN [A-Z ]*PRIVATE KEY-----'; why = 'private key block' }
)
$allowed = @(
    'tools\verify-portability.ps1',
    'tools\verify-release.ps1'
)
foreach ($f in $codeFiles) {
    $rel = $f.FullName.Substring($root.Length).TrimStart('\')
    if ($allowed -contains $rel) { continue }
    $text = [IO.File]::ReadAllText($f.FullName)
    foreach ($p in $patterns) {
        if ($text -match $p.rx) { Fail ("{0}: {1}" -f $rel, $p.why) }
    }
}
if ($failures.Count -eq 0) { Pass "No hardcoded personal paths, machine identifiers or secrets in $($codeFiles.Count) scanned text files" }

# No binary payloads inside the repository (outside build output and the original generated icon/screenshots)
$binExt = @('.exe', '.dll', '.asi', '.7z', '.zip', '.rar', '.bin', '.pak', '.pdb', '.sav', '.log', '.dmp', '.onnx', '.safetensors', '.pt', '.pth', '.engine')
$bins = Get-ChildItem -LiteralPath $root -Recurse -File | Where-Object {
    $_.FullName -notmatch '[\\/](bin|obj|artifacts|\.git)[\\/]' -and $_.Extension -in $binExt
}
if ($bins.Count -gt 0) { foreach ($b in $bins) { Fail ("binary/payload file in repository: " + $b.FullName.Substring($root.Length).TrimStart('\')) } } else { Pass 'No binary payloads in repository sources' }

# Required portable public structure
$required = @(
    'src\KcdNeuralEdition.Core', 'src\KcdNeuralEdition.Infrastructure', 'src\KcdNeuralEdition.App',
    'src\KcdNeuralEdition.Cli', 'src\KcdNeuralEdition.Diagnostics',
    'tests\KcdNeuralEdition.UnitTests', 'tests\KcdNeuralEdition.IntegrationTests',
    'tests\KcdNeuralEdition.EndToEndTests', 'tests\KcdNeuralEdition.UiTests',
    'manifests\components.json', 'profiles\catalog.json',
    'resources\localization\en.json', 'resources\localization\ru.json', 'resources\localization\fr.json',
    'tools\build.ps1', 'tools\test.ps1', 'tools\publish.ps1', 'tools\start-here.ps1', 'tools\start-here.cmd',
    'tools\verify-release.ps1', 'tools\verify-portability.ps1',
    '.github\workflows\build.yml', '.github\workflows\tests.yml', '.github\workflows\release-preparation.yml',
    '.github\workflows\publish-release-manual.yml', '.github\ISSUE_TEMPLATE\bug_report.yml',
    '.github\ISSUE_TEMPLATE\feature_request.yml', '.github\ISSUE_TEMPLATE\compatibility_report.yml',
    '.github\ISSUE_TEMPLATE\installation_problem.yml', '.github\PULL_REQUEST_TEMPLATE.md',
    '.github\dependabot.yml', '.gitattributes', '.gitignore',
    'LICENSE', 'README.md', 'README.ru.md', 'README.fr.md', 'CHANGELOG.md', 'CONTRIBUTING.md',
    'SECURITY.md', 'CODE_OF_CONDUCT.md', 'THIRD-PARTY-NOTICES.md', 'AGENTS.md', 'PROJECT_STATE.md',
    'NEXT-AGENT-START-HERE.md', 'docs\DEVELOPMENT-SETUP.md', 'docs\BUILDING-FROM-SOURCE.md',
    'docs\HARDWARE-TESTING.md', 'docs\AMD-SETUP.md', 'docs\NVIDIA-SETUP.md'
)
foreach ($req in $required) {
    if (-not (Test-Path (Join-Path $root $req))) { Fail "Required public project item missing: $req" }
}
Pass 'Public project structure present'

# Manifests and profiles must not contain absolute file paths (https URLs are fine)
foreach ($jsonFile in @('manifests\components.json', 'profiles\catalog.json')) {
    $text = [IO.File]::ReadAllText((Join-Path $root $jsonFile))
    if ($text -match '"[A-Za-z]:\\\\' -or $text -match '"[A-Za-z]:\\') { Fail "$jsonFile contains an absolute Windows path" }
}
Pass 'Manifests and profiles contain no absolute paths'

# Workflows: no automatic release publication on push/tag and minimal permissions by default
foreach ($wf in @('build.yml', 'tests.yml', 'release-preparation.yml', 'publish-release-manual.yml')) {
    $wfPath = Join-Path $root ('.github\workflows\' + $wf)
    if (-not (Test-Path $wfPath)) { continue }
    $wfText = [IO.File]::ReadAllText($wfPath)
    if ($wf -ne 'publish-release-manual.yml' -and $wfText -match '(?m)^\s*contents:\s*write') { Fail "$wf requests contents: write" }
    if ($wf -eq 'release-preparation.yml' -and $wfText -match '(?m)^\s*(push|pull_request|tags):') { Fail 'release-preparation.yml must be manual (workflow_dispatch) only' }
    if ($wf -eq 'publish-release-manual.yml') {
        if ($wfText -match '(?m)^\s*push:') { Fail 'publish-release-manual.yml must not trigger on push or tags' }
        if ($wfText -notmatch "confirm_publish == 'PUBLISH'") { Fail 'publish-release-manual.yml is missing explicit confirmation guard' }
    }
}
Pass 'Workflows use minimal permissions and no automatic Release publication'

# Git tracked-file audit (when a repository exists)
$gitDir = Join-Path $root '.git'
if (Test-Path $gitDir) {
    $gitCmd = Get-Command git -ErrorAction SilentlyContinue
    if (-not $gitCmd) { $g = Join-Path (Split-Path -Parent $root) 'tools\git\cmd\git.exe'; if (Test-Path $g) { $gitCmd = @{ Source = $g } } }
    if ($gitCmd) {
        $tracked = & $gitCmd.Source -C $root ls-files
        $bad = @()
        foreach ($t in $tracked) {
            if ($t -match '(?i)(^|/)(AMD-Reference|NVIDIA-Reference|artifacts|backups?)/' -or $t -match '(?i)\.(exe|dll|asi|7z|zip|rar|bin|pdb|log|sav|dmp|onnx|safetensors|pt|pth|engine|pfx|key)$') { $bad += $t }
            if ($t -match '(?i)KingdomCome\.exe|WHGame\.dll|nvngx_dlssnr|CC_SILVER_AARDWOLD|CC_SMALL_FP8') { $bad += $t }
            if ($t -match '(?i)(^|/)(STORAGE-RECOVERY-AUDIT|ALPHA1-AUDIT|ALPHA2-IMPLEMENTATION-PLAN|ALPHA2-TEST-RESULTS|AMD-REFERENCE-AUDIT|NVIDIA-REFERENCE-AUDIT|GUI-AUDIT|PERFORMANCE-AUDIT)\.md$') { $bad += $t }
        }
        if ($bad.Count -gt 0) { foreach ($b in $bad) { Fail "Forbidden file tracked by Git: $b" } } else { Pass ("Git index clean: {0} tracked files, none forbidden" -f @($tracked).Count) }
    } else { Write-Host '  [WARN] Git not found; tracked-file audit skipped' -ForegroundColor Yellow }
} else {
    Write-Host '  [INFO] No .git directory yet; tracked-file audit skipped'
}

Write-Host ''
if ($failures.Count -gt 0) { Write-Host ("PORTABILITY CHECK FAILED ({0} problem(s))" -f $failures.Count) -ForegroundColor Red; exit 1 }
Write-Host 'PORTABILITY CHECK PASSED' -ForegroundColor Green
exit 0
