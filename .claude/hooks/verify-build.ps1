# SubagentStop (implementer): run dotnet build and dotnet test.
# Requires PowerShell 7 (pwsh).
# On failure, exit 2 keeps the implementer running and returns the errors to it.
# Skips when there is no solution yet, and on a repeated stop (stop_hook_active) to avoid loops.

$ErrorActionPreference = 'Stop'
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
if ($payload.agent_type -and $payload.agent_type -ne 'implementer') { exit 0 }
if ($payload.stop_hook_active) { exit 0 }

$root = if ($env:CLAUDE_PROJECT_DIR) { $env:CLAUDE_PROJECT_DIR } else { $payload.cwd }
Set-Location -LiteralPath $root

$solution = Get-ChildItem -Path (Join-Path $root '*') -File -Include *.sln, *.slnx -Name -ErrorAction SilentlyContinue | Select-Object -First 1
if (-not $solution) { exit 0 }

function Invoke-Step([string]$name, [string[]]$arguments) {
    $output = & dotnet @arguments 2>&1 | Out-String
    if ($LASTEXITCODE -ne 0) {
        $tail = ($output -split "`n" | Select-Object -Last 60) -join "`n"
        [Console]::Error.WriteLine("verify-build: '$name' failed. Fix it before reporting done.`n$tail")
        exit 2
    }
}

Invoke-Step 'dotnet build' @('build', $solution, '-nologo', '-v', 'q')
Invoke-Step 'dotnet test' @('test', $solution, '--no-build', '-nologo', '-v', 'q')
exit 0
