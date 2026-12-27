# The full test run and what may follow from it. Requires PowerShell 7 (pwsh).
#   full-tests.ps1 run               runs every test project on the committed HEAD and records the verdict (needs Docker)
#   full-tests.ps1 affected [<base>] during work: runs only the tests that the changes since <base> can affect, uncommitted
#                                    ones included (default: where the branch left main); records nothing, so it never
#                                    allows a merge. <base> has to be a commit on which all tests passed.
#   full-tests.ps1 check [<ref>]     is there a passed run for this commit (default HEAD)?
#   full-tests.ps1 merge <branch>    check, then merges the branch into main with --no-ff; does not push
# Read the exit code, never the text: 0 passed or done, 1 failed or refused (the reason is printed).
# The tests of ml/ run in the container and are not part of it.

param(
    [Parameter(Mandatory)][ValidateSet('run', 'affected', 'check', 'merge')][string]$Action,
    [string]$Ref
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
trap { Write-Host "full-tests: script error: $_"; exit 1 }
Set-Location (Split-Path $PSScriptRoot -Parent)

# Changes only here cannot change a result of the .NET tests.
$untested = '^(specs|docs|engineering|\.claude)/|^[^/]+\.md$'

# Changes only here cannot change a result of the integration tests (15 of 17 minutes): Host only serves the files of the
# client, and only Host.UnitTests (ClientRoutingTests) looks at them.
$uiOnly = '^(src/AiSandBox\.UI\.Web|tests/AiSandBox\.UI\.Web\.UnitTests)/'
$uiTests = 'tests/AiSandBox.UI.Web.UnitTests', 'tests/AiSandBox.Host.UnitTests'

function Stop-Gate([string]$reason) { Write-Host "full-tests: REFUSED: $reason"; exit 1 }

function Invoke-Git {
    $output = git @args 2>&1
    if ($LASTEXITCODE -ne 0) { Stop-Gate "git $args failed: $($output | Out-String)" }
    $output
}

function Get-TestedChanges([string]$from, [string]$to) {
    @(Invoke-Git -c core.quotepath=off diff --name-only --no-renames $from $to | Where-Object { $_ -notmatch $untested })
}

# Inside .git: never committed, shared by all branches. One file per tested commit.
$records = Invoke-Git rev-parse --git-path full-tests
New-Item -ItemType Directory -Force $records | Out-Null

# The newest verdict that covers the commit decides, so a later failed run is not hidden by an older passed one.
function Assert-Passed([string]$commit) {
    $record = Get-ChildItem $records -Filter *.json | ForEach-Object { Get-Content $_ -Raw | ConvertFrom-Json } |
        Sort-Object { [datetime]$_.time } -Descending |
        Where-Object {
            git merge-base --is-ancestor $_.commit $commit 2>$null
            $LASTEXITCODE -eq 0 -and (Get-TestedChanges $_.commit $commit).Count -eq 0
        } | Select-Object -First 1
    if (-not $record) { Stop-Gate "no full run covers $commit; run: full-tests.ps1 run" }
    if (-not $record.passed) { Stop-Gate "the full run on $($record.commit) FAILED: $($record.reasons -join '; ')" }
    Write-Host "full-tests: PASSED: $($record.succeeded) tests on $($record.commit), covers $commit"
}

if ($Action -eq 'run') {
    if (Invoke-Git status --porcelain) { Stop-Gate 'uncommitted changes' }
    $commit = Invoke-Git rev-parse HEAD
    $file = Join-Path $records "$commit.json"
    $log = Join-Path $records "$commit.log"
    if (Test-Path $file) { Remove-Item $file }

    $env:DOTNET_CLI_UI_LANGUAGE = 'en'
    dotnet test --solution AiSandBox.slnx *> $log
    $exitCode = $LASTEXITCODE
    $lines = Get-Content $log

    # Every sign has to be good; one that is missing counts as bad.
    $count = @{}
    foreach ($line in $lines) { if ($line -match '^\s*(total|failed|succeeded|skipped): (\d+)\s*$') { $count[$Matches[1]] = [int]$Matches[2] } }
    $reasons = @(
        if ($exitCode -ne 0) { "exit code $exitCode" }
        if ($count.Count -ne 4) { 'no complete summary in the output' }
        elseif ($count.failed -ne 0 -or $count.total -eq 0 -or $count.succeeded + $count.skipped -ne $count.total) {
            "$($count.failed) of $($count.total) failed, $($count.succeeded) succeeded, $($count.skipped) skipped"
        }
        foreach ($project in Get-ChildItem tests -Recurse -Filter *Tests.csproj) {
            if (-not ($lines -match "[\\/]$([regex]::Escape($project.BaseName))\.dll \(.*\) passed \[")) { "$($project.BaseName) has not passed" }
        }
        if ((Invoke-Git rev-parse HEAD) -ne $commit -or (Invoke-Git status --porcelain)) { 'the working copy changed during the run' }
    )
    @{ commit = "$commit"; time = (Get-Date).ToString('o'); passed = $reasons.Count -eq 0; succeeded = $count.succeeded; reasons = $reasons } |
        ConvertTo-Json | Set-Content $file

    $lines | Where-Object { $_ -match '^failed ' } | Write-Host
    Write-Host "full-tests: log: $log"
    if ($count.skipped) { Write-Host "full-tests: $($count.skipped) skipped" }
    Assert-Passed $commit
    exit 0
}

if ($Action -eq 'affected') {
    $base = $Ref ? (Invoke-Git rev-parse --verify "$Ref^{commit}") : (Invoke-Git merge-base main HEAD)
    # Against the working copy; new files are not in the diff. safecrlf: a warning about line ends would count as a file.
    $changes = @(
        Invoke-Git -c core.quotepath=off -c core.safecrlf=false diff --name-only --no-renames $base
        Invoke-Git -c core.quotepath=off ls-files --others --exclude-standard
    ) | Where-Object { $_ -notmatch $untested }
    if (-not $changes) { Write-Host "full-tests: nothing to test since $base"; exit 0 }

    $other = @(@($changes) -notmatch $uiOnly)
    if ($other) {
        Write-Host "full-tests: all tests, because of $($other[0]) (files outside the UI: $($other.Count))"
        dotnet test --solution AiSandBox.slnx | Out-Host
        $failed = @(if ($LASTEXITCODE -ne 0) { 'AiSandBox.slnx' })
    }
    else {
        Write-Host "full-tests: only the UI changed since ${base}: $($uiTests -join ', ')"
        $failed = @(foreach ($project in $uiTests) {
            dotnet test --project $project | Out-Host
            if ($LASTEXITCODE -ne 0) { $project }
        })
    }
    if ($failed) { Write-Host "full-tests: FAILED: $($failed -join ', ')"; exit 1 }
    Write-Host 'full-tests: the affected tests passed; a merge into main still needs a passed: full-tests.ps1 run'
    exit 0
}

if ($Action -eq 'check') {
    Assert-Passed (Invoke-Git rev-parse --verify "$($Ref ? $Ref : 'HEAD')^{commit}")
    exit 0
}

if (-not $Ref) { Stop-Gate 'no branch given' }
if (Invoke-Git status --porcelain) { Stop-Gate 'uncommitted changes' }
$tip = Invoke-Git rev-parse --verify "refs/heads/$Ref"
$main = Invoke-Git rev-parse --verify refs/heads/main

# Then the merge cannot conflict, and its result is the tested tree.
git merge-base --is-ancestor $main $tip
if ($LASTEXITCODE -ne 0) { Stop-Gate "$Ref does not contain main; merge main into it first" }
if ($main -eq $tip) { Stop-Gate "$Ref has nothing that main does not have" }

$changes = Get-TestedChanges $main $tip
if ($changes) { Assert-Passed $tip } else { Write-Host 'full-tests: only documents and scripts changed, no run needed' }
if ($changes -match '^(ml|contracts)/') { Write-Host 'full-tests: ml/ or contracts/ changed: the tests of ml/ are separate' }

Invoke-Git switch main | Out-Null
Invoke-Git merge --no-ff --no-edit $Ref | Out-Null
git diff --quiet $tip HEAD
if ($LASTEXITCODE -ne 0) { Stop-Gate "the merge commit differs from $Ref; the last good commit of main is $main" }
Write-Host "full-tests: $Ref ($tip) merged into main, now at $(Invoke-Git rev-parse HEAD); not pushed"
exit 0
