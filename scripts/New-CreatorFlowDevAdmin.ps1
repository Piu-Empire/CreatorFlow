#Requires -Version 7.4
# Run after the local demo seed and a Debug build of CreatorFlow.Api.
# pwsh -File scripts/New-CreatorFlowDevAdmin.ps1
# The generated password is shown once. Keep it out of logs and Git.
$ErrorActionPreference = 'Stop'
$settings = Join-Path $env:APPDATA 'Microsoft\UserSecrets\CreatorFlow.Api-SCRUM-78\secrets.json'
$config = Get-Content -LiteralPath $settings -Raw | ConvertFrom-Json
$db = [System.Data.Common.DbConnectionStringBuilder]::new()
$db.set_ConnectionString($config.'ConnectionStrings:CreatorFlow')
if ($db['Host'] -notin 'localhost','127.0.0.1','::1' -or
    ($db.ContainsKey('Port') -and $db['Port'] -ne 5432)) {
    throw 'Expected local PostgreSQL on port 5432.'
}

$psql = Get-Command psql.exe -ErrorAction SilentlyContinue
if (!$psql) { $psql = Get-Command "$env:ProgramFiles\PostgreSQL\18\bin\psql.exe" }
Add-Type -Path "$PSScriptRoot\..\src\CreatorFlow.Api\bin\Debug\net10.0\BCrypt-Net-Next.dll"
$password = 'Cf!' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(12)) + '7'
$hash = [BCrypt.Net.BCrypt]::HashPassword($password)
if (![BCrypt.Net.BCrypt]::Verify($password, $hash)) { throw 'Password verification failed.' }

# Never promote an existing user or replace a password.
$sql = @"
INSERT INTO public.users (email, display_name, password_hash, email_verified_at, account_status, is_system_admin)
SELECT 'admin@creatorflow.dev', 'System Admin Demo', '$hash', CURRENT_TIMESTAMP, 'ACTIVE', TRUE
WHERE current_database() = 'creatorflow_dev'
  AND EXISTS (SELECT 1 FROM public.audit_logs WHERE action = 'CREATORFLOW_DEV_SEED_V1')
  AND NOT EXISTS (SELECT 1 FROM public.users WHERE is_system_admin)
ON CONFLICT DO NOTHING
RETURNING email;
"@
$previous = $env:PGPASSWORD
try {
    $env:PGPASSWORD = $db['Password']
    $email = $sql | & $psql.Source -X -w -qAt -v ON_ERROR_STOP=1 -h 127.0.0.1 -p 5432 -U $db['Username'] -d creatorflow_dev
    if ($LASTEXITCODE -ne 0) { throw 'Local database command failed.' }
    if ($email -ne 'admin@creatorflow.dev') { throw 'Check the demo seed, existing admins and email conflicts.' }
    [pscustomobject]@{ Email = $email; Password = $password }
} finally {
    $env:PGPASSWORD = $previous
}
