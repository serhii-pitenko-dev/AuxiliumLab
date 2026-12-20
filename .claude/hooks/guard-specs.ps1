# PreToolUse (Edit|Write|MultiEdit): block changes to an approved specs/<feature>/spec.md.
# Requires PowerShell 7 (pwsh).
# A spec is approved when its front matter contains "status: approved".
# Exit 2 blocks the tool call; stderr is returned to the model.

$ErrorActionPreference = 'Stop'
$payload = [Console]::In.ReadToEnd() | ConvertFrom-Json
$path = $payload.tool_input.file_path
if (-not $path) { exit 0 }

$normalized = $path -replace '\\', '/'
if ($normalized -notmatch '(^|/)specs/[^/]+/spec\.md$') { exit 0 }
if (-not (Test-Path -LiteralPath $path)) { exit 0 }

$head = Get-Content -LiteralPath $path -TotalCount 20 -Encoding UTF8
if ($head -match '^\s*status:\s*approved\b') {
    [Console]::Error.WriteLine("Blocked: $path is approved and read-only. Do not change the spec to fit the code. If a requirement is wrong or unclear, stop and report it; the user decides whether to reopen the spec (set status back to draft).")
    exit 2
}
exit 0
