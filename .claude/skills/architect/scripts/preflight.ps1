# Preflight checks for the architect workflow. Prints one line per check: OK / WARN / FAIL.
# Requires PowerShell 7 (pwsh).
# stages/preflight.md says what to do with each result. Always exits 0.
# Configuration (TBD until the project exists):
#   AUXILIUM_DB_CONTAINER  database container name
#   AUXILIUM_PORTS         comma-separated ports the app needs free, e.g. "5000,5001"

$ErrorActionPreference = 'Continue'

function Write-Check([string]$name, [string]$result, [string]$detail) {
    Write-Output ("{0}: {1}{2}" -f $name, $result, $(if ($detail) { " ($detail)" } else { '' }))
}

$root = git rev-parse --show-toplevel 2>$null

# git
$changes = git status --porcelain 2>$null
if ($LASTEXITCODE -ne 0) { Write-Check 'git' 'FAIL' 'not a git repository' }
elseif ($changes) { Write-Check 'git' 'FAIL' 'uncommitted changes' }
else { Write-Check 'git' 'OK' ("branch " + (git rev-parse --abbrev-ref HEAD)) }

# docker
docker info --format '{{.ServerVersion}}' *> $null
$dockerOk = $LASTEXITCODE -eq 0
if ($dockerOk) { Write-Check 'docker' 'OK' '' } else { Write-Check 'docker' 'FAIL' 'daemon not reachable' }

# database
$db = $env:AUXILIUM_DB_CONTAINER
if (-not $db) { Write-Check 'database' 'WARN' 'not configured' }
elseif (-not $dockerOk) { Write-Check 'database' 'FAIL' 'docker not running' }
else {
    $state = docker inspect -f '{{.State.Status}}' $db 2>$null
    if ($state -eq 'running') { Write-Check 'database' 'OK' $db } else { Write-Check 'database' 'FAIL' "container $db is '$state'" }
}

# ports
if (-not $env:AUXILIUM_PORTS) { Write-Check 'ports' 'WARN' 'not configured' }
else {
    $busy = foreach ($p in $env:AUXILIUM_PORTS -split ',') {
        $c = Get-NetTCPConnection -State Listen -LocalPort ([int]$p.Trim()) -ErrorAction SilentlyContinue | Select-Object -First 1
        if ($c) { "$($p.Trim()) by $((Get-Process -Id $c.OwningProcess -ErrorAction SilentlyContinue).ProcessName)" }
    }
    if ($busy) { Write-Check 'ports' 'FAIL' ("in use: " + ($busy -join ', ')) } else { Write-Check 'ports' 'OK' $env:AUXILIUM_PORTS }
}

# web access (for research)
try {
    $null = Invoke-WebRequest -Uri 'https://learn.microsoft.com' -Method Head -UseBasicParsing -TimeoutSec 10
    Write-Check 'web' 'OK' ''
} catch { Write-Check 'web' 'WARN' 'no internet access' }

# playwright (UI tests): needed only when a test project references Microsoft.Playwright
$pwProject = if ($root) { Get-ChildItem -Path (Join-Path $root 'tests') -Recurse -Filter *.csproj -ErrorAction SilentlyContinue | Where-Object { Select-String -Path $_.FullName -Pattern 'Microsoft\.Playwright' -Quiet } | Select-Object -First 1 }
if (-not $pwProject) { Write-Check 'playwright' 'WARN' 'no Playwright test project' }
else {
    $browsers = if ($env:PLAYWRIGHT_BROWSERS_PATH) { $env:PLAYWRIGHT_BROWSERS_PATH } else { Join-Path $env:LOCALAPPDATA 'ms-playwright' }
    if (Get-ChildItem -Path $browsers -Directory -Filter 'chromium*' -ErrorAction SilentlyContinue) { Write-Check 'playwright' 'OK' $pwProject.Name }
    else {
        $pwsh = if (Get-Command pwsh -ErrorAction SilentlyContinue) { 'pwsh available' } else { 'pwsh missing' }
        Write-Check 'playwright' 'FAIL' "browsers not installed in $browsers; run: pwsh tests/<project>/bin/Debug/<tfm>/playwright.ps1 install ($pwsh)"
    }
}

# build
$solution = if ($root) { Get-ChildItem -Path (Join-Path $root '*') -File -Include *.sln, *.slnx -ErrorAction SilentlyContinue | Select-Object -First 1 }
$buildOk = $false
if (-not $solution) { Write-Check 'build' 'WARN' 'no solution' }
else {
    dotnet build $solution.FullName -nologo -v q *> $null
    $buildOk = $LASTEXITCODE -eq 0
    if ($buildOk) { Write-Check 'build' 'OK' $solution.Name } else { Write-Check 'build' 'FAIL' "$($solution.Name) does not build" }
}

# unit-tests baseline: unit test projects only (tests/**/*.UnitTests.csproj); no integration or Playwright tests
$unitProjects = if ($root) { Get-ChildItem -Path (Join-Path $root 'tests') -Recurse -Filter '*.UnitTests.csproj' -ErrorAction SilentlyContinue }
if (-not $solution -or -not $unitProjects) { Write-Check 'unit-tests' 'WARN' 'no unit test projects' }
elseif (-not $buildOk) { Write-Check 'unit-tests' 'FAIL' 'not run: build failed' }
else {
    $total = 0; $failedProjects = @(); $failedTests = @()
    foreach ($p in $unitProjects) {
        $out = dotnet test $p.FullName --no-build -nologo 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            $failedProjects += $p.BaseName
            $failedTests += ($out -split "`n" | Where-Object { $_ -match '^\s*Failed\s+\S' } | ForEach-Object { $_.Trim() })
        }
        $m = [regex]::Matches($out, 'Total(?: tests)?:\s*(\d+)')
        if ($m.Count -gt 0) { $total += [int]$m[$m.Count - 1].Groups[1].Value }
    }
    if ($failedProjects) {
        Write-Check 'unit-tests' 'FAIL' ("red baseline in " + ($failedProjects -join ', '))
        $failedTests | Select-Object -First 20 | ForEach-Object { Write-Output "  $_" }
    }
    else { Write-Check 'unit-tests' 'OK' "baseline green: $total tests in $($unitProjects.Count) projects" }
}

exit 0
