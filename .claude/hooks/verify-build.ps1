# SubagentStop (implementer): run dotnet build, the project reference checker (engineering/check-references.ps1) and the unit tests (tests/**/*.UnitTests.csproj, the same set as the preflight baseline).
# Requires PowerShell 7 (pwsh).
# On failure, exit 2 keeps the implementer running and returns the errors to it.
# stop_hook_active is not used to skip: it is already true on the second stop, which would let a red build through.
# Instead, failures are counted per implementer run (agent_id); after $MaxBlocks failed checks the hook lets it stop,
# and the architect re-runs the build itself (stages/implement.md).
# Integration and Playwright tests are not run here: they need Docker, the database or browsers and belong to the tester.
# Skips when there is no solution yet.

$ErrorActionPreference = 'Stop'
$MaxBlocks = 3

$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
if ($payload.agent_type -and $payload.agent_type -ne 'implementer') { exit 0 }

$root = if ($env:CLAUDE_PROJECT_DIR) { $env:CLAUDE_PROJECT_DIR } else { $payload.cwd }
Set-Location -LiteralPath $root

$solution = Get-ChildItem -Path (Join-Path $root '*') -File -Include *.sln, *.slnx -Name -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $solution) { exit 0 }

$runId = if ($payload.agent_id) { $payload.agent_id } else { $payload.session_id }
$counterDir = Join-Path ([System.IO.Path]::GetTempPath()) 'claude-verify-build'
$counterFile = Join-Path $counterDir (($runId -replace '[^\w-]', '_') + '.count')
$blocks = if (Test-Path -LiteralPath $counterFile) { [int](Get-Content -LiteralPath $counterFile -Raw) } else { 0 }

function Invoke-Step([string]$name, [string[]]$arguments, [string]$command = 'dotnet') {
    $output = & $command @arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        $tail = ($output -split "`n" | Select-Object -Last 60) -join "`n"
        if ($script:blocks -ge $MaxBlocks) {
            # Limit reached: let the implementer stop; it must report the red build, the architect re-checks.
            Remove-Item -LiteralPath $counterFile -ErrorAction SilentlyContinue
            exit 0
        }
        New-Item -ItemType Directory -Force -Path $counterDir | Out-Null
        Set-Content -LiteralPath $counterFile -Value ($script:blocks + 1)
        [Console]::Error.WriteLine("verify-build: '$name' failed (check $($script:blocks + 1) of $MaxBlocks). Fix it before reporting done. If you cannot, say in your report that the build is red.`n$tail")
        exit 2
    }
}

Invoke-Step 'dotnet build' @('build', $solution, '-nologo', '-v', 'q')
Invoke-Step 'check-references' @('-NoProfile', '-File', (Join-Path $root 'engineering/check-references.ps1')) 'pwsh'
$unitProjects = Get-ChildItem -Path (Join-Path $root 'tests') -Recurse -Filter '*.UnitTests.csproj' -ErrorAction SilentlyContinue
# global.json "test": { "runner": "Microsoft.Testing.Platform" } switches dotnet test to MTP mode, which takes --project instead of a positional path
$mtp = try { (Get-Content -LiteralPath (Join-Path $root 'global.json') -Raw -ErrorAction Stop | ConvertFrom-Json).test.runner -eq 'Microsoft.Testing.Platform' } catch { $false }
foreach ($p in $unitProjects) {
    $testArgs = if ($mtp) { @('test', '--project', $p.FullName, '--no-build', '-v', 'q') } else { @('test', $p.FullName, '--no-build', '-nologo', '-v', 'q') }
    Invoke-Step "dotnet test $($p.BaseName)" $testArgs
}
Remove-Item -LiteralPath $counterFile -ErrorAction SilentlyContinue
exit 0
