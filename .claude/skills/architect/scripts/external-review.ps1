# Runs one external review (codex-review.md) in a new Codex session that can only read. Requires PowerShell 7 (pwsh).
#   external-review.ps1 <id> [-TimeoutSeconds <n>]
# Reads .review/<id>-request.md, writes .review/<id>-response.md only when the answer is complete.
# .review/<id>-events.jsonl and .review/<id>-errors.log show what Codex did; a new start replaces them.
# Exit code: 0 the answer is there, 1 it is not (the reason is printed).

param(
    [Parameter(Position = 0)][string]$Id,
    [int]$TimeoutSeconds = 1800
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$temporary = $null
$process = $null

function Stop-Review([string]$reason) { throw [System.OperationCanceledException]::new($reason) }

# Model, effort and limits from the session file. Information only: a missing value never fails the review.
function Write-Usage([string]$eventsFile) {
    $model = $effort = $short = $weekly = 'unknown'
    try {
        $started = Get-Content -LiteralPath $eventsFile -Encoding utf8 | Where-Object { $_ -match '"thread\.started"' } | Select-Object -First 1
        $thread = ($started | ConvertFrom-Json).thread_id
        $codexHome = if ($env:CODEX_HOME) { $env:CODEX_HOME } else { Join-Path $HOME '.codex' }
        $session = if ($thread) { Get-ChildItem -LiteralPath (Join-Path $codexHome 'sessions') -Recurse -File -Filter "*$thread.jsonl" | Select-Object -First 1 }
        if ($session) {
            Write-Output "session: $($session.FullName)"
            foreach ($line in Get-Content -LiteralPath $session.FullName -Encoding utf8) {
                if ($line -match '"type":"turn_context"') {
                    $context = ($line | ConvertFrom-Json).payload
                    if ($context.model) { $model = $context.model }
                    if ($context.effort) { $effort = $context.effort }
                }
                elseif ($line -match '"type":"token_count"') {
                    $limits = ($line | ConvertFrom-Json).payload.rate_limits
                    foreach ($window in $limits.primary, $limits.secondary) {
                        if ($window.window_minutes -eq 300) { $short = "$($window.used_percent)%" }
                        elseif ($window.window_minutes -eq 10080) { $weekly = "$($window.used_percent)%" }
                    }
                }
            }
        }
    }
    catch { Write-Output "usage: not readable ($($_.Exception.Message))" }
    Write-Output "model: $model, effort: $effort, used: $short of the 5-hour limit, $weekly of the weekly limit"
}

try {
    # -cnotmatch and \z: no capital letters, no line break at the end.
    if ($Id -cnotmatch '\A[a-z0-9-]{1,60}\z') { Stop-Review 'the id must have 1 to 60 characters of a-z, 0-9 and -' }
    if ($TimeoutSeconds -lt 1) { Stop-Review 'the time limit must be at least 1 second' }

    $root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../../../..')).Path
    $folder = Join-Path $root '.review'
    $request = Join-Path $folder "$Id-request.md"
    $response = Join-Path $folder "$Id-response.md"
    $events = Join-Path $folder "$Id-events.jsonl"
    $errors = Join-Path $folder "$Id-errors.log"

    if (-not (Test-Path -LiteralPath $request -PathType Leaf)) { Stop-Review "no request $request" }
    $bytes = [IO.File]::ReadAllBytes($request)
    if ([string]::IsNullOrWhiteSpace([Text.Encoding]::UTF8.GetString($bytes).Trim([char]0xFEFF))) { Stop-Review "the request $request is empty" }
    if (Test-Path -LiteralPath $response) { Stop-Review "there is already an answer $response" }
    $codex = Get-Command codex -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    if (-not $codex) { Stop-Review 'codex is not on the PATH' }

    $temporary = Join-Path $folder "$Id-response.$([guid]::NewGuid().ToString('N')).tmp"
    $start = [Diagnostics.ProcessStartInfo]::new($codex.Source)
    foreach ($argument in 'exec', '--json', '-C', $root, '-s', 'read-only', '-c', 'approval_policy=never', '-o', $temporary, '-') { $start.ArgumentList.Add($argument) }
    $start.WorkingDirectory = $root
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardInput = $start.RedirectStandardOutput = $start.RedirectStandardError = $true

    $limit = [Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds($TimeoutSeconds))
    $eventStream = [IO.File]::Create($events)
    $errorStream = [IO.File]::Create($errors)
    try {
        $process = [Diagnostics.Process]::Start($start)
        $output = $process.StandardOutput.BaseStream.CopyToAsync($eventStream, $limit.Token)
        $failure = $process.StandardError.BaseStream.CopyToAsync($errorStream, $limit.Token)
        # Codex may end before it has read everything; its exit code then says what happened.
        try {
            $null = $process.StandardInput.BaseStream.WriteAsync($bytes, 0, $bytes.Length, $limit.Token).GetAwaiter().GetResult()
            $process.StandardInput.Close()
        }
        catch [IO.IOException] { }
        $null = $process.WaitForExitAsync($limit.Token).GetAwaiter().GetResult()
        # A child process that outlives Codex can keep the output open; the answer does not depend on it.
        $null = [Threading.Tasks.Task]::WaitAny([Threading.Tasks.Task]::WhenAll($output, $failure), [Threading.Tasks.Task]::Delay(5000))
    }
    catch {
        if ($limit.IsCancellationRequested) { Stop-Review "no answer after $TimeoutSeconds seconds, Codex was ended" }
        throw
    }
    finally {
        # The whole tree, also when this script fails for another reason.
        if ($process -and -not $process.HasExited) { $process.Kill($true); $null = $process.WaitForExit(10000) }
        $eventStream.Dispose()
        $errorStream.Dispose()
    }

    Write-Usage $events
    if ($process.ExitCode -ne 0) { Stop-Review "codex ended with $($process.ExitCode), see $events and $errors" }
    if (-not (Test-Path -LiteralPath $temporary)) { Stop-Review "codex wrote no answer, see $events" }
    $lines = [IO.File]::ReadAllLines($temporary)
    if (-not $lines -or -not $lines[0].StartsWith('Reviewed by:', [StringComparison]::Ordinal)) { Stop-Review 'the answer does not begin with "Reviewed by:"' }
    $last = $lines | Where-Object { $_.Trim() } | Select-Object -Last 1
    if ($last.Trim() -cne 'End of review') { Stop-Review 'the answer is not complete: its last line is not "End of review"' }

    [IO.File]::Move($temporary, $response)
    Write-Output "external-review: answer in $response"
    exit 0
}
catch {
    Write-Output "external-review: no answer: $($_.Exception.Message)"
    exit 1
}
finally {
    if ($temporary -and (Test-Path -LiteralPath $temporary)) { Remove-Item -LiteralPath $temporary -Force -ErrorAction SilentlyContinue }
}
