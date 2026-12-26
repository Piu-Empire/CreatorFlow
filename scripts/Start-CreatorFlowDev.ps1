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

try {
    $stage = 'Port 5187 is busy. Close the existing CreatorFlow Dev session or check the port.'
    if ([Net.NetworkInformation.IPGlobalProperties]::GetIPGlobalProperties().GetActiveTcpListeners().Port -contains 5187) {
        throw 'Port occupied'
    }
    $stage = 'Check the saved Windows credential in LocalAppData\CreatorFlow\creatorflow_dev.clixml.'
    $credential = Import-Clixml -LiteralPath (Join-Path $env:LOCALAPPDATA 'CreatorFlow\creatorflow_dev.clixml')
    if ($credential.UserName -ne 'owner@creatorflow.dev' -or !$credential.Password.Length) { throw 'Missing credential' }

    $stage = 'Check the local PostgreSQL connection in CreatorFlow.Api User Secrets.'
    $settings = Join-Path $env:APPDATA 'Microsoft\UserSecrets\CreatorFlow.Api-SCRUM-78\secrets.json'
    $config = Get-Content -LiteralPath $settings -Raw -Encoding UTF8 | ConvertFrom-Json
    $db = New-Object System.Data.Common.DbConnectionStringBuilder
    $db.set_ConnectionString($config.'ConnectionStrings:CreatorFlow')
    if ($db['Host'] -notin 'localhost','127.0.0.1','::1' -or ($db.ContainsKey('Port') -and $db['Port'] -ne 5432)) {
        throw 'Expected loopback PostgreSQL on port 5432'
    }
    $db['Host'] = '127.0.0.1'
    $db['Port'] = '5432'
    $db['Database'] = 'creatorflow_dev'
    $db['Search Path'] = 'public'

    $stage = 'Build failed. Check the .NET 10 SDK and restore dependencies first.'
    foreach ($project in 'CreatorFlow.Api','CreatorFlow') {
        & dotnet build (Join-Path $root "src\$project\$project.csproj") -c Debug --no-restore -m:1 -p:BaseOutputPath=bin/LocalDev/ -v:q
        if ($LASTEXITCODE -ne 0) { throw 'Build failed' }
    }

    $stage = 'Check PostgreSQL, creatorflow_dev seed, JWT settings and port 5187.'
    $server = New-CreatorFlowStartInfo 'CreatorFlow.Api' 'net10.0'
    $server.EnvironmentVariables['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $server.EnvironmentVariables['DOTNET_ENVIRONMENT'] = 'Development'
    $server.EnvironmentVariables['ConnectionStrings__CreatorFlow'] = $db.get_ConnectionString()
    $server.RedirectStandardOutput = $true
    $server.RedirectStandardError = $true
    $api = [Diagnostics.Process]::Start($server)
    $api.BeginErrorReadLine()
    $ready = $api.StandardOutput.ReadLineAsync()
    if (!$ready.Wait(30000) -or $ready.Result -cnotmatch '^READY ([A-F0-9]{64})$' -or $api.HasExited) {
        throw 'API not ready'
    }
    $pin = $Matches[1]
    if ($Verify) {
        $stage = 'Local integration checks failed.'
        $env:CREATORFLOW_TEST_LOCAL_PIN = $pin
        try {
            & dotnet test (Join-Path $root 'tests\CreatorFlow.IntegrationTests\CreatorFlow.IntegrationTests.csproj') --no-restore -m:1 -p:BaseOutputPath=bin/LocalDev/ --filter 'FullyQualifiedName~LocalDevSession'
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
    if ($api) {
        $api.StandardInput.Close()
        if (!$api.WaitForExit(5000)) { $api.Kill() }
        $api.Dispose()
    }
}
