# Checks the direct ProjectReference items of every project under src/ and tests/ against the allowlist below.
# Requires PowerShell 7 (pwsh). Reads the .csproj files as XML; needs no build.
# Prints one line per violation. Exit code 0: no violations, 1: violations or the check could not run.
# A new project is added to the table deliberately, together with docs/architecture/overview.md.
# The table lists what is allowed; a listed reference does not have to exist.

$ErrorActionPreference = 'Stop'

$allowed = @{
    'AiSandBox.SharedKernel'         = @()
    'AiSandBox.Simulation'           = @('AiSandBox.SharedKernel')
    'AiSandBox.Decision'             = @('AiSandBox.Simulation', 'AiSandBox.SharedKernel')
    'AiSandBox.Statistics'           = @('AiSandBox.Simulation', 'AiSandBox.SharedKernel')
    'AiSandBox.Api.Dtos'             = @('AiSandBox.SharedKernel')
    'AiSandBox.Integrations.AI'      = @('AiSandBox.Simulation', 'AiSandBox.Decision', 'AiSandBox.SharedKernel')
    'AiSandBox.Host'                 = @('AiSandBox.Simulation', 'AiSandBox.Decision', 'AiSandBox.Statistics', 'AiSandBox.Integrations.AI', 'AiSandBox.Api.Dtos', 'AiSandBox.SharedKernel', 'AiSandBox.UI.Web')
    'AiSandBox.UI.Web'               = @('AiSandBox.Api.Dtos')
    'AiSandBox.Migrations'           = @('AiSandBox.Simulation', 'AiSandBox.Decision', 'AiSandBox.Statistics', 'AiSandBox.SharedKernel')
    'AiSandBox.Host.UnitTests'       = @('AiSandBox.Host', 'AiSandBox.Integrations.AI', 'AiSandBox.Api.Dtos', 'AiSandBox.SharedKernel')
    'AiSandBox.Simulation.UnitTests' = @('AiSandBox.Simulation', 'AiSandBox.SharedKernel')
    'AiSandBox.Decision.UnitTests'   = @('AiSandBox.Decision', 'AiSandBox.SharedKernel')
    'AiSandBox.Statistics.UnitTests' = @('AiSandBox.Statistics', 'AiSandBox.SharedKernel')
    'AiSandBox.Integrations.AI.UnitTests' = @('AiSandBox.Integrations.AI', 'AiSandBox.Decision', 'AiSandBox.Simulation', 'AiSandBox.SharedKernel')
    'AiSandBox.UI.Web.UnitTests'     = @('AiSandBox.UI.Web', 'AiSandBox.Api.Dtos', 'AiSandBox.SharedKernel')
    'AiSandBox.IntegrationTests'     = @('AiSandBox.Host', 'AiSandBox.Integrations.AI', 'AiSandBox.Migrations', 'AiSandBox.Api.Dtos', 'AiSandBox.SharedKernel')
    'AiSandBox.Heavy.IntegrationTests' = @('AiSandBox.Host', 'AiSandBox.Integrations.AI', 'AiSandBox.Migrations', 'AiSandBox.Api.Dtos', 'AiSandBox.SharedKernel')
}

$root = Split-Path -Parent $PSScriptRoot
$projects = Get-ChildItem -Path (Join-Path $root 'src'), (Join-Path $root 'tests') -Recurse -File -Filter '*.csproj' | Sort-Object FullName

$violations = foreach ($project in $projects) {
    $name = $project.BaseName
    if (-not $allowed.ContainsKey($name)) {
        "${name}: project is not in the allowed table"
        continue
    }

    $xml = [xml](Get-Content -LiteralPath $project.FullName -Raw)
    foreach ($node in $xml.SelectNodes("//*[local-name()='ProjectReference']/@Include")) {
        # One Include can list several projects separated by semicolons.
        foreach ($path in $node.Value.Split(';', [StringSplitOptions]'RemoveEmptyEntries, TrimEntries')) {
            $reference = [System.IO.Path]::GetFileNameWithoutExtension($path.Replace('\', '/'))
            if ($reference -notin $allowed[$name]) {
                "${name}: unexpected reference to $reference"
            }
        }
    }
}

if ($violations) {
    $violations
    exit 1
}
exit 0
