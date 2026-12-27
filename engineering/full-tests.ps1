# The full test run and what may follow from it. Requires PowerShell 7 (pwsh).
#   full-tests.ps1 run               runs every test project on the committed HEAD and records the verdict (needs Docker)
#   full-tests.ps1 affected [<base>] [-Classes A,B]
#                                    during work: runs only the tests that the changes since <base> can affect, uncommitted
#                                    ones included (default: where the branch left main); records nothing, so it never
#                                    allows a merge. <base> has to be a commit on which the affected tests passed.
#                                    -Classes: the integration tests by class; without it they run completely when needed.
#                                    Changed and new test classes of the integration projects are added to the named ones.
#   full-tests.ps1 check [<ref>]     is there a passed run for this commit (default HEAD)?
#   full-tests.ps1 merge <branch>    check, then merges the branch into main with --no-ff; does not push
# Read the exit code, never the text: 0 passed or done, 1 failed or refused (the reason is printed).
# The tests of ml/ run in the container and are not part of it.

param(
    [Parameter(Mandatory)][ValidateSet('run', 'affected', 'check', 'merge')][string]$Action,
    [string]$Ref,
    [string[]]$Classes
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
trap { Write-Host "full-tests: script error: $_"; exit 1 }
Set-Location (Split-Path $PSScriptRoot -Parent)

# Changes only here cannot change a result of the .NET tests, except in files that a project links (Get-Projects).
$untested = '^(specs|docs|engineering|\.claude)/|^[^/]+\.md$'

# A full run passes only with all of them. A new test project is added here, so that a deleted one is noticed.
$required = @(
    'AiSandBox.Decision.UnitTests'
    'AiSandBox.Heavy.IntegrationTests'
    'AiSandBox.Host.UnitTests'
    'AiSandBox.IntegrationTests'
    'AiSandBox.Integrations.AI.UnitTests'
    'AiSandBox.Simulation.UnitTests'
    'AiSandBox.Statistics.UnitTests'
    'AiSandBox.UI.Web.UnitTests'
)

# Host only serves the files of the client, and only Host.UnitTests (ClientRoutingTests) looks at them. So a change in the
# client cannot change a result of the integration tests, although they reach it through Host.
$client = 'AiSandBox.UI.Web'

function Stop-Gate([string]$reason) { Write-Host "full-tests: REFUSED: $reason"; exit 1 }

function Invoke-Git {
    $output = git @args 2>&1
    if ($LASTEXITCODE -ne 0) { Stop-Gate "git $args failed: $($output | Out-String)" }
    $output
}

# Every project of a commit, or of the working copy without one: its folder, the projects it references, and as patterns
# what it takes from outside its folder (linked files, imports).
function Get-Projects([string]$commit) {
    $root = (Get-Location).Path
    $files = @(
        if ($commit) { Invoke-Git -c core.quotepath=off ls-tree -r --name-only $commit }
        else { Invoke-Git -c core.quotepath=off ls-files --cached --others --exclude-standard | Where-Object { Test-Path -LiteralPath $_ } }
    ) -match '\.csproj$'
    foreach ($file in $files) {
        $folder = $file -replace '[^/]+$', ''
        $text = @(if ($commit) { Invoke-Git show "${commit}:$file" } else { Get-Content -LiteralPath $file }) -join "`n"
        $xml = [xml]($text -replace '^[^<]+', '')
        $references = @()
        $links = @()
        foreach ($attribute in $xml.SelectNodes('//*/@Include | //*[local-name()="Import"]/@Project')) {
            foreach ($include in $attribute.Value -split ';') {
                $include = $include.Trim() -replace '^\$\(MSBuild(ThisFile|Project)Directory\)[\\/]?', './'
                if ($include -match '[$@]\(') { Stop-Gate "$file has '$include', which this script cannot resolve" }
                if ($include -notmatch '^\.{1,2}[\\/]|^[\\/]|^\w:') { continue }
                $path = [IO.Path]::GetRelativePath($root, [IO.Path]::GetFullPath($include, "$root/$folder")) -replace '\\', '/'
                if ($attribute.OwnerElement.LocalName -eq 'ProjectReference') { $references += $path; continue }
                $links += '^' + ([regex]::Escape($path) -replace '\\\*\\\*/', '(.*/)?' -replace '\\\*\\\*', '.*' -replace '\\\*', '[^/]*' -replace '\\\?', '[^/]') + '$'
            }
        }
        [pscustomobject]@{ Path = $file; Name = [IO.Path]::GetFileNameWithoutExtension($file); Folder = $folder; References = $references; Links = $links }
    }
}

function Test-Linked([string]$file, $projects) { @($projects.Links | Where-Object { $_ -and $file -match $_ }).Count -gt 0 }

$projectsOfCommit = @{}
function Get-TestedChanges([string]$from, [string]$to) {
    if (-not $projectsOfCommit[$to]) { $projectsOfCommit[$to] = @(Get-Projects $to) }
    @(Invoke-Git -c core.quotepath=off diff --name-only --no-renames $from $to |
        Where-Object { $_ -notmatch $untested -or (Test-Linked $_ $projectsOfCommit[$to]) })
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
    if (-not $record.passed) { Stop-Gate "the full run on $($record.commit) did not pass: $($record.reasons -join '; ')" }
    Write-Host "full-tests: PASSED: $($record.succeeded) tests on $($record.commit), covers $commit"
}

if ($PSBoundParameters.ContainsKey('Classes') -and $Action -ne 'affected') { Stop-Gate '-Classes is only for affected' }

if ($Action -eq 'run') {
    if (Invoke-Git status --porcelain) { Stop-Gate 'uncommitted changes' }
    $commit = Invoke-Git rev-parse HEAD
    $log = Join-Path $records "$commit.log"

    # Replaced in one step: a broken record would not count, and an older pass would again.
    function Save-Record([string[]]$reasons, $succeeded) {
        $new = Join-Path $records "$commit.tmp"
        @{ commit = "$commit"; time = (Get-Date).ToString('o'); passed = $reasons.Count -eq 0; succeeded = $succeeded; reasons = $reasons } |
            ConvertTo-Json | Set-Content $new
        Move-Item $new (Join-Path $records "$commit.json") -Force
    }

    # Until the end of the run, so that a stopped one does not leave an older pass valid.
    Save-Record 'not finished'

    $present = @(Get-Projects | Where-Object Path -like 'tests/*')
    $solution = Get-Content AiSandBox.slnx -Raw
    $reasons = @(
        foreach ($name in $required) { if ($name -notin $present.Name) { "$name is missing" } }
        foreach ($project in $present) {
            if ($project.Name -notin $required) { "$($project.Name) is not in the list of this script" }
            if (-not $solution.Contains("`"$($project.Path)`"")) { "$($project.Name) is not in the solution" }
        }
    )
    if ($reasons) { Save-Record $reasons; Assert-Passed $commit }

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
        elseif ($count.total -eq 0 -or $count.succeeded -ne $count.total) {
            "$($count.failed) of $($count.total) failed, $($count.succeeded) succeeded, $($count.skipped) skipped"
        }
        # The line of a project: <path>.dll (net11.0|x64) passed [+<passed>/x<failed>/?<skipped>] (<time>)
        foreach ($name in $required) {
            if (-not ($lines -match "[\\/]$([regex]::Escape($name))\.dll \(.*\) passed \[\+[1-9]\d*/x0/\?0\]")) { "$name has not passed with all its tests" }
        }
        if ((Invoke-Git rev-parse HEAD) -ne $commit -or (Invoke-Git status --porcelain)) { 'the working copy changed during the run' }
    )
    Save-Record $reasons $count.succeeded

    $lines | Where-Object { $_ -match '^failed ' } | Write-Host
    Write-Host "full-tests: log: $log"
    Assert-Passed $commit
    exit 0
}

if ($Action -eq 'affected') {
    $base = $Ref ? (Invoke-Git rev-parse --verify "$Ref^{commit}") : (Invoke-Git merge-base main HEAD)
    # With pwsh -File a list arrives as one string.
    $classNames = @($Classes -split ',' | ForEach-Object Trim | Where-Object { $_ } | Select-Object -Unique)
    if ($PSBoundParameters.ContainsKey('Classes') -and -not $classNames) { Stop-Gate '-Classes names no class' }
    foreach ($class in $classNames) { if ($class -notmatch '^\w+$') { Stop-Gate "'$class' is not the name of a class" } }

    $projects = @(Get-Projects)
    $testProjects = @($projects | Where-Object Path -like 'tests/*')

    # Against the working copy; new files are not in the diff. safecrlf: a warning about line ends would count as a file.
    $changes = @(
        Invoke-Git -c core.quotepath=off -c core.safecrlf=false diff --name-only --no-renames $base
        Invoke-Git -c core.quotepath=off ls-files --others --exclude-standard
    ) | Where-Object { $_ -notmatch $untested -or (Test-Linked $_ $projects) }
    if (-not $changes -and -not $classNames) { Write-Host "full-tests: nothing to test since $base"; exit 0 }

    # Per test project: the projects it uses, itself included, and the changed files that can affect it.
    $uses = @{}
    $because = @{}
    foreach ($project in $testProjects) {
        $found = [Collections.Generic.List[string]]@($project.Path)
        for ($i = 0; $i -lt $found.Count; $i++) {
            foreach ($path in ($projects | Where-Object Path -eq $found[$i]).References) { if ($path -notin $found) { $found.Add($path) } }
        }
        $uses[$project.Name] = $found
        $because[$project.Name] = [Collections.Generic.List[string]]::new()
    }
    $everything = $null
    foreach ($file in $changes) {
        $changed = @($projects | Where-Object { $file.StartsWith($_.Folder, 'OrdinalIgnoreCase') -or (Test-Linked $file $_) })
        if (-not $changed) { $everything ??= $file }
        foreach ($project in $testProjects) {
            $reached = $changed | Where-Object { $_.Path -in $uses[$project.Name] -and -not ($_.Name -eq $client -and $project.Name -like '*.IntegrationTests') }
            if ($reached -or -not $changed) { $because[$project.Name].Add($file) }
        }
    }

    dotnet build AiSandBox.slnx -nologo -v q | Out-Host
    if ($LASTEXITCODE -ne 0) { Write-Host 'full-tests: FAILED: the build'; exit 1 }

    # A class is in one of the integration projects. With the dots SeriesTests does not take OldSeriesTests too.
    $integration = @($testProjects | Where-Object Name -like '*.IntegrationTests')

    # A test class that has changed is run too when the caller has forgotten to name it.
    $added = @(
        if ($classNames) {
            foreach ($file in ($changes -match '\.cs$' | Where-Object { Test-Path -LiteralPath $_ })) {
                $owners = $integration | Where-Object { $file.StartsWith($_.Folder, 'OrdinalIgnoreCase') -or (Test-Linked $file $_) }
                $text = $owners ? (Get-Content -LiteralPath $file -Raw) : ''
                if ($text -notmatch '\[(TestClass|TestMethod)\b') { continue }
                [regex]::Matches($text, '(?m)^(?:\w+ )*class (\w+)') | ForEach-Object { $_.Groups[1].Value }
            }
        }
    ) | Where-Object { $_ -notin $classNames } | Select-Object -Unique

    $classesOf = @{}
    foreach ($class in @($classNames) + @($added)) {
        $known = $false
        foreach ($project in $integration) {
            $output = dotnet test --project $project.Path --no-build --list-tests text --filter "FullyQualifiedName~.$class."
            if ($LASTEXITCODE -eq 0) { $known = $true; $classesOf[$project.Name] = @($classesOf[$project.Name] | Where-Object { $_ }) + $class }
            elseif ($LASTEXITCODE -ne 8) { $output | Out-Host; Write-Host "full-tests: FAILED: cannot list the tests of $($project.Name)"; exit 1 }
        }
        # A changed file can also have a class without tests.
        if (-not $known -and $class -notin $added) { Write-Host "full-tests: FAILED: no integration test in a class $class"; exit 1 }
    }

    $needsIntegration = @($integration | Where-Object { $because[$_.Name].Count })
    $runs = @(foreach ($project in $testProjects) {
        $files = $because[$project.Name]
        $reason = $files.Count ? "$($files[0])$($files.Count -gt 1 ? " and $($files.Count - 1) more" : '')" : ''
        $filter = $null
        if ($project.Name -in $integration.Name -and -not $everything) {
            if ($classNames) {
                $own = $classesOf[$project.Name]
                if (-not $own) { continue }
                $filter = ($own | ForEach-Object { "FullyQualifiedName~.$_." }) -join '|'
                $reason = 'only ' + (@(
                    @($own | Where-Object { $_ -notin $added }) -join ', ' | Where-Object { $_ } | ForEach-Object { "$_, named by -Classes" }
                    @($own | Where-Object { $_ -in $added }) -join ', ' | Where-Object { $_ } | ForEach-Object { "$_, not named, but changed" }
                ) -join '; ')
            }
            elseif (-not $needsIntegration) { continue }
            else { $reason = "complete, because no class is named; changed: $($reason ? $reason : "only for $($needsIntegration[0].Name)")" }
        }
        elseif (-not $reason) { continue }
        else { $reason = "complete; changed: $reason" }
        [pscustomobject]@{ Name = $project.Name; Path = $project.Path; Filter = $filter; Reason = $reason }
    })
    Write-Host "full-tests: since ${base}$($everything ? ", everything, because $everything belongs to no project" : ''):"
    foreach ($run in $runs) { Write-Host "full-tests:   $($run.Name): $($run.Reason)" }

    # All are built and none uses another one, so they run at the same time, like the projects of a solution.
    $failed = @($runs | ForEach-Object -ThrottleLimit $runs.Count -Parallel {
        $options = @('--project', $_.Path, '--no-build') + @(if ($_.Filter) { '--filter', $_.Filter })
        $output = dotnet test @options 2>&1
        [pscustomobject]@{ Name = $_.Name; ExitCode = $LASTEXITCODE; Output = $output }
    } | ForEach-Object {
        Write-Host "full-tests: ---- $($_.Name), exit code $($_.ExitCode)"
        $_.Output | Out-Host
        if ($_.ExitCode -ne 0) { $_.Name }
    })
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
