# Preflight checks for the architect skill. Prints one line per check: OK / WARN / FAIL.
# The stage file preflight.md says what to do with each result. Always exits 0.

$ErrorActionPreference = 'Continue'

# Database container name: TBD (set when docker-compose exists).
$dbContainer = $env:AUXILIUM_DB_CONTAINER

function Write-Check([string]$name, [string]$result, [string]$detail) {
    Write-Output ("{0}: {1}{2}" -f $name, $result, $(if ($detail) { " ($detail)" } else { '' }))
}

# git
$changes = git status --porcelain 2>$null
if ($LASTEXITCODE -ne 0) { Write-Check 'git' 'FAIL' 'not a git repository' }
elseif ($changes) { Write-Check 'git' 'FAIL' 'uncommitted changes' }
else {
    $branch = git rev-parse --abbrev-ref HEAD
    if ($branch -eq 'main') { Write-Check 'git' 'WARN' 'on main' } else { Write-Check 'git' 'OK' "branch $branch" }
}

# docker
docker info --format '{{.ServerVersion}}' *> $null
$dockerOk = $LASTEXITCODE -eq 0
if ($dockerOk) { Write-Check 'docker' 'OK' '' } else { Write-Check 'docker' 'FAIL' 'daemon not reachable' }

# database
if (-not $dbContainer) { Write-Check 'database' 'WARN' 'container name not configured (AUXILIUM_DB_CONTAINER)' }
elseif (-not $dockerOk) { Write-Check 'database' 'FAIL' 'docker not running' }
else {
    $state = docker inspect -f '{{.State.Status}}' $dbContainer 2>$null
    if ($state -eq 'running') { Write-Check 'database' 'OK' $dbContainer }
    else { Write-Check 'database' 'FAIL' "container $dbContainer is '$state'" }
}

exit 0
