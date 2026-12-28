#Requires -Version 5.1
param([switch]$Verify)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$api = $null
$client = $null
$stage = 'Check the local development configuration.'

function New-CreatorFlowStartInfo([string]$project, [string]$target) {
    $folder = Join-Path $root "src\$project"
    $info = New-Object System.Diagnostics.ProcessStartInfo
    $info.WorkingDirectory = $folder
    $info.FileName = Join-Path $folder "bin\LocalDev\Debug\$target\$project.exe"
    $info.Arguments = '--dev-local'
    $info.UseShellExecute = $false
    $info.CreateNoWindow = $true
    $info.RedirectStandardInput = $true
    foreach ($key in @($info.EnvironmentVariables.Keys)) {
        if ($key -match '^(ConnectionStrings__|Jwt__|PGPASSWORD|CREATORFLOW_TEST_|Api__|ASPNETCORE_URLS|DOTNET_URLS)') {
            $info.EnvironmentVariables.Remove($key)
        }
    }
    return $info
}

function New-CreatorFlowServerInfo {
    $info = New-CreatorFlowStartInfo 'CreatorFlow.Api' 'net10.0'
    $info.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['DOTNET_ENVIRONMENT'] = 'Development'
    $info.EnvironmentVariables['CREATORFLOW_LOCAL_STDIN'] = '1'
    $info.RedirectStandardOutput = $true
    $info.RedirectStandardError = $true
    return $info
}

function Write-CreatorFlowValue($process, [string]$value) {
    $process.StandardInput.WriteLine([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($value)))
}

function Start-CreatorFlowServer($info, [pscredential]$login) {
    $child = [Diagnostics.Process]::Start($info)
    try {
        $child.BeginErrorReadLine()
        Write-CreatorFlowValue $child $login.UserName
        Write-CreatorFlowValue $child $login.GetNetworkCredential().Password
        return $child
    }
    catch {
        Stop-CreatorFlowServer $child
        throw
    }
}

function Stop-CreatorFlowServer($child) {
    if (!$child) { return }
    try { $child.StandardInput.Close() } catch {}
    if (!$child.WaitForExit(5000)) { $child.Kill() }
    $child.Dispose()
}

function Read-CreatorFlowStatus($child) {
    $line = $child.StandardOutput.ReadLineAsync()
    if (!$line.Wait(120000)) { throw 'Timeout' }
    $result = $line.Result
    if ($result -cmatch '^ERROR ([A-Za-z0-9_.]+)$') {
        $script:stage = switch ($Matches[1]) {
            'FILES' { 'Missing SQL scripts. Check database/01 and 04-11.' }
            'CONNECT' { 'Check PostgreSQL at 127.0.0.1:5432, username, password and concurrent setup.' }
            'UNSAFE' { 'Unrecognized or incomplete creatorflow_dev. Check schema, data and demo memberships. No automatic repair.' }
            'CREATE' { 'Check CREATE DATABASE permission and whether creatorflow_dev already exists.' }
            'PASSWORD' { 'Check the existing demo password and account status. Saved credentials were not replaced.' }
            'SEED' { 'Seed failed. Check permissions and schema before retrying.' }
            default { "Setup stopped at $_. Check earlier migrations before retrying. No automatic reset." }
        }
        throw 'Setup failed'
    }
    return $result
}

function Get-CreatorFlowDatabaseLogin {
    if (Test-Path -LiteralPath $dbPath) { return Import-Clixml -LiteralPath $dbPath }
    $settings = Join-Path $env:APPDATA 'Microsoft\UserSecrets\CreatorFlow.Api-SCRUM-78\secrets.json'
    if (Test-Path -LiteralPath $settings) {
        $config = Get-Content -LiteralPath $settings -Raw -Encoding UTF8 | ConvertFrom-Json
        $value = $config.'ConnectionStrings:CreatorFlow'
        if (!$value) { $value = $config.ConnectionStrings.CreatorFlow }
        if ($value) {
            $db = New-Object System.Data.Common.DbConnectionStringBuilder
            $db.set_ConnectionString($value)
            if ($db['Host'] -notin 'localhost','127.0.0.1','::1' -or
                ($db.ContainsKey('Port') -and $db['Port'] -ne '5432')) {
                throw 'Invalid target'
            }
            $user = $null
            foreach ($key in 'Username','User ID','UserId','UID') {
                if ($db.ContainsKey($key)) { $user = $db[$key]; break }
            }
            if ($user -and $db.ContainsKey('Password') -and $db['Password']) {
                return [pscredential]::new($user, (ConvertTo-SecureString $db['Password'] -AsPlainText -Force))
            }
        }
    }
    if ($Verify) { throw 'Missing PostgreSQL login' }
    $user = Read-Host 'PostgreSQL username at 127.0.0.1:5432'
    if ([string]::IsNullOrWhiteSpace($user)) { throw 'Missing username' }
    $password = Read-Host 'PostgreSQL password' -AsSecureString
    if (!$password.Length) { throw 'Missing password' }
    $script:saveDbLogin = $true
    return [pscredential]::new($user, $password)
}

function New-CreatorFlowDemoLogin {
    $bytes = New-Object byte[] 32
    $rng = [Security.Cryptography.RandomNumberGenerator]::Create()
    try { $rng.GetBytes($bytes) } finally { $rng.Dispose() }
    $value = 'Aa1!' + [Convert]::ToBase64String($bytes)
    return [pscredential]::new('owner@creatorflow.dev', (ConvertTo-SecureString $value -AsPlainText -Force))
}

$setup = $null
$saveDbLogin = $false
$directory = Join-Path $env:LOCALAPPDATA 'CreatorFlow'
$dbPath = Join-Path $directory 'postgres_dev.clixml'
$loginPath = Join-Path $directory 'creatorflow_dev.clixml'
$pendingPath = Join-Path $directory 'creatorflow_dev.pending.clixml'
$mutex = [Threading.Mutex]::new($false, 'Local\CreatorFlowDevLauncher')
$locked = $false
try {
    $stage = 'CreatorFlow Dev is already running. Close it before starting another session.'
    try { $locked = $mutex.WaitOne(0) } catch [Threading.AbandonedMutexException] { $locked = $true }
    if (!$locked) { throw 'Busy' }
    $stage = 'Port 5187 is busy. Close the existing CreatorFlow Dev session or check the port.'
    if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 5187) {
        throw 'Port occupied'
    }
    $stage = 'Use Windows and install the .NET 10 SDK.'
    if ($env:OS -ne 'Windows_NT' -or !(& dotnet --list-sdks | Select-String '^10\.')) { throw 'SDK missing' }
    $stage = 'Build failed. Check NuGet connectivity and the .NET 10 SDK.'
    foreach ($project in 'CreatorFlow.Api','CreatorFlow') {
        & dotnet build (Join-Path $root "src\$project\$project.csproj") -c Debug -m:1 -p:BaseOutputPath=bin/LocalDev/ -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    }

    $stage = 'Check local PostgreSQL credentials and API User Secrets. Only loopback on port 5432 is supported.'
    $login = Get-CreatorFlowDatabaseLogin
    if (!$login.UserName -or !$login.Password.Length) { throw 'Invalid login' }
    $stage = 'Check PostgreSQL and the local setup command.'
    $info = New-CreatorFlowServerInfo
    $info.Arguments = '--setup-local'
    $setup = Start-CreatorFlowServer $info $login
    $state = Read-CreatorFlowStatus $setup
    $action = switch -CaseSensitive ($state) {
        'CREATE' { 'Create database, apply SQL 01 and 04-11, seed demo data' }
        'SCHEMA' { 'Apply SQL 01 and 04-11 to empty database, seed demo data' }
        'SEED' { 'Seed demo data on existing schema' }
        'READY' { $null }
        'LEGACY' { Write-Warning 'Migration 11 missing. Project platform settings unavailable. No changes applied.' }
        default { throw 'Unknown response' }
    }
    if ($action) {
        $stage = 'Run Start-CreatorFlowDev.ps1 without -Verify to set up this machine first.'
        if ($Verify) { throw 'Setup required' }
        Write-Host "127.0.0.1:5432/creatorflow_dev (public) - $action"
        if ((Read-Host 'Confirm this is a private local database without a tunnel. Type YES to continue') -cne 'YES') {
            Write-Host 'Cancelled. No database changes.'
            return
        }
    }

    $stage = 'Check Windows credentials in LocalAppData\CreatorFlow. Existing files are never overwritten.'
    $pending = Test-Path -LiteralPath $pendingPath
    $saved = Test-Path -LiteralPath $loginPath
    if ($saved -and $pending) { throw 'Conflicting credentials' }
    if ($saved) { $credential = Import-Clixml -LiteralPath $loginPath }
    elseif ($Verify) { throw 'Setup required' }
    elseif ($pending) { $credential = Import-Clixml -LiteralPath $pendingPath }
    elseif ($action) {
        $credential = New-CreatorFlowDemoLogin
        [void][IO.Directory]::CreateDirectory($directory)
        $credential | Export-Clixml -LiteralPath $pendingPath -NoClobber
        $pending = $true
    }
    else {
        $password = Read-Host 'Existing shared password for the three local demo accounts' -AsSecureString
        $credential = [pscredential]::new('owner@creatorflow.dev', $password)
    }
    if ($credential.UserName -ne 'owner@creatorflow.dev' -or !$credential.Password.Length) { throw 'Invalid login' }
    $stage = 'Setup interrupted. Check creatorflow_dev and any pending credential before retrying.'
    if ($action) { $setup.StandardInput.WriteLine("CONFIRM $state") }
    Write-CreatorFlowValue $setup $credential.GetNetworkCredential().Password
    if ((Read-CreatorFlowStatus $setup) -cne 'OK' -or !$setup.WaitForExit(5000) -or $setup.ExitCode -ne 0) {
        throw 'Setup failed'
    }
    $setup.Dispose()
    $setup = $null

    $stage = 'Cannot save encrypted credentials. Check LocalAppData\CreatorFlow and Windows account.'
    if (!$Verify) {
        [void][IO.Directory]::CreateDirectory($directory)
        if ($pending) { [IO.File]::Move($pendingPath, $loginPath) }
        elseif (!$saved) { $credential | Export-Clixml -LiteralPath $loginPath -NoClobber }
        if ($saveDbLogin) { $login | Export-Clixml -LiteralPath $dbPath -NoClobber }
    }

    $stage = 'Check PostgreSQL, creatorflow_dev seed, JWT settings and port 5187.'
    $server = New-CreatorFlowServerInfo
    $api = Start-CreatorFlowServer $server $login
    $ready = $api.StandardOutput.ReadLineAsync()
    if (!$ready.Wait(30000) -or $ready.Result -cnotmatch '^READY ([A-F0-9]{64})$' -or $api.HasExited) {
        throw 'API not ready'
    }
    $pin = $Matches[1]
    if ($Verify) {
        $stage = 'Local integration checks failed.'
        $env:CREATORFLOW_TEST_LOCAL_PIN = $pin
        try {
            & dotnet test (Join-Path $root 'tests\CreatorFlow.IntegrationTests\CreatorFlow.IntegrationTests.csproj') -m:1 -p:BaseOutputPath=bin/LocalDev/ --filter 'FullyQualifiedName~LocalDevSession'
            if ($LASTEXITCODE -ne 0) { throw 'Local tests failed' }
        }
        finally { Remove-Item Env:CREATORFLOW_TEST_LOCAL_PIN }
        return
    }
    $stage = 'Cannot start CreatorFlow Dev. Close the session and start it again.'
    $client = [Diagnostics.Process]::Start((New-CreatorFlowStartInfo 'CreatorFlow' 'net10.0-windows'))
    $client.StandardInput.WriteLine($pin)
    $client.StandardInput.WriteLine([Convert]::ToBase64String([Text.Encoding]::UTF8.GetBytes($credential.GetNetworkCredential().Password)))
    $client.StandardInput.Close()
    $client.WaitForExit()
}
catch {
    if ($Verify) { throw $stage }
    Add-Type -AssemblyName System.Windows.Forms
    [void][Windows.Forms.MessageBox]::Show($stage, 'CreatorFlow Dev')
    exit 1
}
finally {
    if ($client) { $client.Dispose() }
    Stop-CreatorFlowServer $setup
    Stop-CreatorFlowServer $api
    if ($locked) { $mutex.ReleaseMutex() }
    $mutex.Dispose()
}
