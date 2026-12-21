#Requires -Version 7
# Prepares the credentials of the local PostgreSQL (compose.yaml): .env in the repository root for Docker Compose
# and ConnectionStrings:AiSandBox in .NET user secrets for Host and the migration runner.
# The first run generates them. A later run reuses what is stored and only creates the missing one of the two, so an
# existing database volume keeps working. Never prints the user name or the password.
# Another -UserSecretsId is only for trying the script without touching the stored values.

param([string]$UserSecretsId = 'aisandbox-local')

$ErrorActionPreference = 'Stop'

$settingName = 'ConnectionStrings:AiSandBox'
$envFile = Join-Path (Split-Path -Parent $PSScriptRoot) '.env'

function Get-StoredConnectionString {
    $output = & dotnet user-secrets list --id $UserSecretsId --json 2>&1
    if ($LASTEXITCODE -ne 0) { throw "Reading the user secrets '$UserSecretsId' failed (dotnet user-secrets list)." }
    # The JSON is printed between the lines //BEGIN and //END.
    $json = ($output | Where-Object { "$_" -notmatch '^\s*//' }) -join "`n"
    return ($json | ConvertFrom-Json -AsHashtable)[$settingName]
}

function Save-ConnectionString([string]$user, [string]$password) {
    $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
    $builder['Host'] = '127.0.0.1'
    $builder['Port'] = 15450
    $builder['Database'] = 'aisandbox'
    $builder['Username'] = $user
    $builder['Password'] = $password
    # Through stdin: as an argument the value would be printed by the tool and visible in the process list.
    @{ $settingName = $builder.ConnectionString } | ConvertTo-Json | & dotnet user-secrets set --id $UserSecretsId 2>&1 | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "Saving to the user secrets '$UserSecretsId' failed (dotnet user-secrets set)." }
}

function Save-EnvFile([string]$user, [string]$password) {
    Set-Content -LiteralPath $envFile -Value "POSTGRES_USER=$user", "POSTGRES_PASSWORD=$password"
}

# Generated values are plain. Anything else would need quoting rules that differ between .env and a connection string.
function Assert-Plain([string]$value, [string]$name, [string]$source) {
    if ($value -notmatch '^[A-Za-z0-9_.-]+$') {
        throw "$source has no usable $name (missing, or with characters other than letters, digits, '_', '.', '-'). Fix or remove it and run the script again."
    }
}

$stored = Get-StoredConnectionString
$envFileExists = Test-Path -LiteralPath $envFile

if ($stored -and $envFileExists) {
    Write-Host 'Nothing to do: .env and the stored connection string both exist.'
}
elseif ($stored) {
    $source = "The stored connection string ($settingName, user secrets '$UserSecretsId')"
    $builder = [System.Data.Common.DbConnectionStringBuilder]::new()
    # The parser's exception can quote a part of the value.
    try { $builder.set_ConnectionString($stored) } catch { throw "$source is malformed. Fix or remove it and run the script again." }
    $user = [string]$builder['Username']
    $password = [string]$builder['Password']
    Assert-Plain $user 'Username' $source
    Assert-Plain $password 'Password' $source
    Save-EnvFile $user $password
    Write-Host 'Created .env from the stored connection string.'
}
elseif ($envFileExists) {
    $values = @{}
    foreach ($line in Get-Content -LiteralPath $envFile) {
        if ($line -match '^\s*(POSTGRES_USER|POSTGRES_PASSWORD)\s*=\s*(.*?)\s*$') { $values[$Matches[1]] = $Matches[2] }
    }
    Assert-Plain $values['POSTGRES_USER'] 'POSTGRES_USER' '.env'
    Assert-Plain $values['POSTGRES_PASSWORD'] 'POSTGRES_PASSWORD' '.env'
    Save-ConnectionString $values['POSTGRES_USER'] $values['POSTGRES_PASSWORD']
    Write-Host "Stored the connection string built from the existing .env (user secrets '$UserSecretsId')."
}
else {
    $user = 'u' + [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(4)).ToLowerInvariant()
    $password = [Convert]::ToHexString([System.Security.Cryptography.RandomNumberGenerator]::GetBytes(24)).ToLowerInvariant()
    Save-ConnectionString $user $password
    Save-EnvFile $user $password
    Write-Host "Generated the credentials: created .env and stored the connection string (user secrets '$UserSecretsId')."
}
Write-Host 'Start the database: docker compose up -d --wait'
