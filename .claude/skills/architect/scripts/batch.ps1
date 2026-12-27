# Git steps of a batch run that must not go wrong unattended (stages/batch.md). Requires PowerShell 7 (pwsh).
#   batch.ps1 start             creates and checks out batch/<yyyy-MM-dd-HHmm> from main
#   batch.ps1 merge <feature>   merges the finished feature/<feature> into the batch branch it was created from;
#                               needs a passed full run that covers it (engineering/full-tests.ps1 check)
# Checks first, changes only when every check passes; never changes main. Exit code: 0 done, 1 refused or failed (the reason is printed).

param(
    [Parameter(Mandatory)][ValidateSet('start', 'merge')][string]$Action,
    [ValidatePattern('^\d{4}-[a-z0-9]+(-[a-z0-9]+)*$')][string]$Feature
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
trap { Write-Output "batch: script error: $_"; exit 1 }

# Write-Host: the output of a function called inside an expression would be lost.
function Stop-Batch([string]$reason) { Write-Host "batch: refused: $reason"; exit 1 }

function Invoke-Git {
    $output = git @args 2>&1
    if ($LASTEXITCODE -ne 0) { Stop-Batch "git $args failed: $($output | Out-String)" }
    $output
}

# state.md as committed on a branch; the working tree does not matter.
function Get-State([string]$branch, [string]$name) {
    $lines = git show "refs/heads/${branch}:specs/$name/state.md" 2>$null
    $state = @{ stage = ''; status = ''; from = ''; 'base commit' = '' }
    foreach ($line in $lines) {
        if ($line -match '^(stage|status|from|base commit):\s*([^#]*)') { $state[$Matches[1]] = $Matches[2].Trim() }
    }
    $state
}

if (Invoke-Git status --porcelain) { Stop-Batch 'uncommitted changes' }

if ($Action -eq 'start') {
    $unmerged = foreach ($branch in Invoke-Git for-each-ref --no-merged main '--format=%(refname:lstrip=2)' refs/heads/feature/) {
        $state = Get-State $branch ($branch -replace '^feature/', '')
        if ($state.stage -eq 'done' -and $state.status -ne 'parked') { $branch }
    }
    if ($unmerged) { Stop-Batch "finished but not merged into main: $($unmerged -join ', ')" }

    $batch = "batch/$(Get-Date -Format 'yyyy-MM-dd-HHmm')"
    Invoke-Git switch -c $batch main | Out-Null
    Write-Output "batch: on $batch, from main $(Invoke-Git rev-parse HEAD)"
    exit 0
}

if (-not $Feature) { Stop-Batch 'no feature given' }
$source = "feature/$Feature"
$tip = Invoke-Git rev-parse --verify "refs/heads/$source"
$state = Get-State $source $Feature
if ($state.stage -ne 'done' -or $state.status -eq 'parked') { Stop-Batch "$source is not done (stage '$($state.stage)', status '$($state.status)')" }
if ($state.from -notmatch '^batch/\d{4}-\d{2}-\d{2}-\d{4}$') { Stop-Batch "$source was not created from a batch branch (from '$($state.from)')" }
$batch = $state.from
$target = Invoke-Git rev-parse --verify "refs/heads/$batch"

git merge-base --is-ancestor $tip $target
if ($LASTEXITCODE -eq 0) {
    Invoke-Git switch $batch | Out-Null
    Write-Output "batch: $source is already in $batch"
    exit 0
}

# Same start and nothing else on the batch branch since: the merge cannot conflict, its result is the reviewed tree.
if ($state.'base commit' -ne $target) { Stop-Batch "$batch is at $target, but $source started from '$($state.'base commit')'" }
git merge-base --is-ancestor $target $tip
if ($LASTEXITCODE -ne 0) { Stop-Batch "$source does not contain $batch" }

# Specs of all features as approved on main; the hook guard-specs sees only the edit tools.
git diff --quiet "main...$tip" -- ':(glob)specs/*/spec.md'
if ($LASTEXITCODE -ne 0) { Stop-Batch "$source changes an approved spec.md" }

# The full run at the end of the feature, so that a failure points to one spec.
$check = pwsh -NoProfile -File "$PSScriptRoot/../../../../engineering/full-tests.ps1" check $tip
if ($LASTEXITCODE -ne 0) { Stop-Batch "$source has no passed full run: $($check -join ' ')" }

Invoke-Git switch $batch | Out-Null
Invoke-Git merge --no-ff --no-edit $source | Out-Null
git diff --quiet $tip HEAD
if ($LASTEXITCODE -ne 0) { Stop-Batch "the merge commit on $batch differs from $source; the last good commit is $target" }
Write-Output "batch: $source ($tip) merged into $batch, now at $(Invoke-Git rev-parse HEAD)"
exit 0
