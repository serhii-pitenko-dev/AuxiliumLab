# Preflight checks for the architect workflow. Prints one line per check: OK / WARN / FAIL.
# Requires PowerShell 7 (pwsh).
# stages/preflight.md says what to do with each result. Exit code: 0 no FAIL, 2 at least one FAIL, 1 the script itself failed (also PowerShell's own code for an unhandled error).
# Configuration (optional environment variables):
#   AUXILIUM_DB_CONTAINER  database container name; default aisandbox-postgres (compose.yaml)
#   AUXILIUM_PORTS         comma-separated ports the app needs free, e.g. "5000,5001"

$ErrorActionPreference = 'Continue'
$script:failed = $false
trap { Write-Output "preflight: script error: $_"; exit 1 }

function Write-Check([string]$name, [string]$result, [string]$detail) {
    if ($result -eq 'FAIL') { $script:failed = $true }
    Write-Output ("{0}: {1}{2}" -f $name, $result, $(if ($detail) { " ($detail)" } else { '' }))
}

$root = git rev-parse --show-toplevel 2>$null

# git
$changes = git status --porcelain 2>$null
if ($LASTEXITCODE -ne 0) { Write-Check 'git' 'FAIL' 'not a git repository' }
elseif ($changes) { Write-Check 'git' 'FAIL' 'uncommitted changes' }
else { Write-Check 'git' 'OK' ("branch " + (git rev-parse --abbrev-ref HEAD)) }

# sdk: with global.json, `dotnet --version` fails when no installed SDK satisfies it
if (-not (Get-Command dotnet -ErrorAction SilentlyContinue)) { Write-Check 'sdk' 'FAIL' 'dotnet not found' }
elseif ($root -and (Test-Path -LiteralPath (Join-Path $root 'global.json'))) {
    Push-Location -LiteralPath $root
    $sdkOut = (dotnet --version 2>&1 | Out-String).Trim()
    $sdkOk = $LASTEXITCODE -eq 0
    Pop-Location
    $sdks = (dotnet --list-sdks 2>$null | ForEach-Object { ($_ -split ' ')[0] }) -join ', '
    if ($sdkOk) { Write-Check 'sdk' 'OK' $sdkOut }
    else {
        $required = try { (Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw | ConvertFrom-Json).sdk.version } catch { 'unreadable global.json' }
        Write-Check 'sdk' 'FAIL' "global.json requires $required; installed: $sdks"
    }
}
else {
    $sdks = (dotnet --list-sdks 2>$null | ForEach-Object { ($_ -split ' ')[0] }) -join ', '
    Write-Check 'sdk' 'WARN' "no global.json; installed: $sdks"
}

# docker: always needed, the integration tests start their own containers
$dockerOk = $false
if (Get-Command docker -ErrorAction SilentlyContinue) {
    docker info --format '{{.ServerVersion}}' *> $null
    $dockerOk = $LASTEXITCODE -eq 0
}
if ($dockerOk) { Write-Check 'docker' 'OK' '' } else { Write-Check 'docker' 'FAIL' 'daemon not reachable' }

# database: WARN at most, because only manual and one-off checks use the Compose database
$db = if ($env:AUXILIUM_DB_CONTAINER) { $env:AUXILIUM_DB_CONTAINER } else { 'aisandbox-postgres' }
$startCommand = 'start: docker compose up -d --wait'
if (-not $dockerOk) { Write-Check 'database' 'WARN' "not checked, docker not reachable; $startCommand" }
else {
    # State.Health is missing for a container without a health check.
    $state = docker inspect -f '{{.State.Status}}{{if .State.Health}} {{.State.Health.Status}}{{end}}' $db 2>$null
    if ($LASTEXITCODE -ne 0) { Write-Check 'database' 'WARN' "container $db not found; $startCommand" }
    elseif ($state -eq 'running healthy') { Write-Check 'database' 'OK' $db }
    else { Write-Check 'database' 'WARN' "container $db is '$state'; $startCommand" }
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
if (-not $solution) { Write-Check 'build' 'FAIL' 'no solution' }
else {
    dotnet build $solution.FullName -nologo -v q *> $null
    $buildOk = $LASTEXITCODE -eq 0
    if ($buildOk) { Write-Check 'build' 'OK' $solution.Name } else { Write-Check 'build' 'FAIL' "$($solution.Name) does not build" }
}

# references: project references against the allowlist of engineering/check-references.ps1 (needs no build)
$checker = if ($root) { Join-Path $root 'engineering/check-references.ps1' }
if (-not $checker -or -not (Test-Path -LiteralPath $checker)) { Write-Check 'references' 'FAIL' 'no reference checker' }
else {
    $refOut = (pwsh -NoProfile -File $checker 2>&1 | Out-String).Trim()
    if ($LASTEXITCODE -eq 0) { Write-Check 'references' 'OK' '' }
    else { Write-Check 'references' 'FAIL' (($refOut -split '\r?\n') -join '; ') }
}

# unit-tests baseline: unit test projects only (tests/**/*.UnitTests.csproj); no integration or Playwright tests
$unitProjects = if ($root) { Get-ChildItem -Path (Join-Path $root 'tests') -Recurse -Filter '*.UnitTests.csproj' -ErrorAction SilentlyContinue }
if (-not $solution -or -not $unitProjects) { Write-Check 'unit-tests' 'FAIL' 'no unit test projects' }
elseif (-not $buildOk) { Write-Check 'unit-tests' 'FAIL' 'not run: build failed' }
else {
    # global.json "test": { "runner": "Microsoft.Testing.Platform" } switches dotnet test to MTP mode, which takes --project instead of a positional path
    $mtp = try { (Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw -ErrorAction Stop | ConvertFrom-Json).test.runner -eq 'Microsoft.Testing.Platform' } catch { $false }
    $total = 0; $counted = $true; $failedProjects = @(); $failedTests = @()
    foreach ($p in $unitProjects) {
        $testArgs = if ($mtp) { @('test', '--project', $p.FullName, '--no-build') } else { @('test', $p.FullName, '--no-build', '-nologo') }
        $out = & dotnet @testArgs 2>&1 | Out-String
        if ($LASTEXITCODE -ne 0) {
            $failedProjects += $p.BaseName
            $failedTests += ($out -split "`n" | Where-Object { $_ -match '^\s*Failed\s+\S' } | ForEach-Object { $_.Trim() })
        }
        $m = [regex]::Matches($out, '(?i)total(?: tests)?:\s*(\d+)')
        if ($m.Count -gt 0) { $total += [int]$m[$m.Count - 1].Groups[1].Value } else { $counted = $false }
    }
    if ($failedProjects) {
        Write-Check 'unit-tests' 'FAIL' ("red baseline in " + ($failedProjects -join ', '))
        $failedTests | Select-Object -First 20 | ForEach-Object { Write-Output "  $_" }
    }
    elseif ($counted) { Write-Check 'unit-tests' 'OK' "baseline green: $total tests in $($unitProjects.Count) projects" }
    else { Write-Check 'unit-tests' 'OK' "baseline green in $($unitProjects.Count) projects; test count not found in the output, read it from dotnet test" }
}

exit ($script:failed ? 2 : 0)
