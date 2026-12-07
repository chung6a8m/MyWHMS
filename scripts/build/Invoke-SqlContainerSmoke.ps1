param(
    [Parameter(Mandatory)][string]$PublishDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$report = [IO.Path]::GetFullPath($ReportDirectory)
[void][IO.Directory]::CreateDirectory($report)
$image = 'mcr.microsoft.com/mssql/server:2022-CU27-GDR1-ubuntu-22.04@sha256:cf8f0ab2ebe61feec2eed2629061a07d247f791c2a8ddda74a4ac9f06a291718'
$name = 'mywhms-smoke-' + [Guid]::NewGuid().ToString('N')
$password = 'Smoke-' + [Convert]::ToHexString([Security.Cryptography.RandomNumberGenerator]::GetBytes(24)) + '-a7!'
$previousSqlPassword = $env:MSSQL_SA_PASSWORD
$previousCmdPassword = $env:SQLCMDPASSWORD
$previousSmokePassword = $env:MYWHMS_SMOKE_SQL_PASSWORD
$container = $null
$receipt = [ordered]@{
    head = $null
    image = $image
    status = 'failed'
    phase = 'start-container'
    containerRemoved = $false
}

try {
    $receipt.head = git -C (Join-Path $PSScriptRoot '../..') rev-parse HEAD
    if ($LASTEXITCODE -ne 0) { throw 'Git HEAD unavailable.' }
    if ($env:GITHUB_ACTIONS -eq 'true') {
        Write-Output "::add-mask::$password"
    }
    $env:MSSQL_SA_PASSWORD = $password
    $runArgs = @('--detach', '--rm', '--name', $name, '--publish', '127.0.0.1::1433',
        '-e', 'ACCEPT_EULA=Y', '-e', 'MSSQL_PID=Developer', '-e', 'MSSQL_SA_PASSWORD', $image)
    $container = docker run @runArgs
    if ($LASTEXITCODE -ne 0 -or $container -notmatch '^[0-9a-f]{64}$') {
        throw 'SQL Server container did not start.'
    }
    $receipt.phase = 'waiting-for-sql'
    $binding = docker port $container 1433/tcp
    if ($LASTEXITCODE -ne 0 -or $binding -notmatch '^127\.0\.0\.1:(\d+)$') {
        throw 'SQL Server must have a loopback-only port binding.'
    }
    $port = $Matches[1]
    $env:SQLCMDPASSWORD = $password
    $ready = $false
    $deadline = [DateTimeOffset]::UtcNow.AddMinutes(2)
    do {
        $sqlcmdArgs = @('-S', '127.0.0.1', '-U', 'sa', '-C', '-l', '2', '-b', '-Q', 'SET NOCOUNT ON; SELECT 1;')
        docker exec -e SQLCMDPASSWORD $container /opt/mssql-tools18/bin/sqlcmd @sqlcmdArgs *> $null
        $ready = $LASTEXITCODE -eq 0
        if (-not $ready) { Start-Sleep -Seconds 2 }
    } until ($ready -or [DateTimeOffset]::UtcNow -ge $deadline)
    if (-not $ready) { throw 'SQL Server did not become ready within two minutes.' }

    $receipt.phase = 'application-smoke'
    $env:MYWHMS_SMOKE_SQL_PASSWORD = $password
    $smokeArgs = @{ PublishDirectory = $PublishDirectory; ReportDirectory = $report; SqlServer = "127.0.0.1,$port" }
    & (Join-Path $PSScriptRoot 'runtime/Invoke-RuntimeSmoke.ps1') @smokeArgs
    $receipt.phase = 'complete'
    $receipt.status = 'passed'
} finally {
    if ($container -match '^[0-9a-f]{64}$') {
        docker rm -f $container *> $null
        $receipt.containerRemoved = $LASTEXITCODE -eq 0
    }
    $env:MSSQL_SA_PASSWORD = $previousSqlPassword
    $env:SQLCMDPASSWORD = $previousCmdPassword
    $env:MYWHMS_SMOKE_SQL_PASSWORD = $previousSmokePassword
    $receipt | ConvertTo-Json | Set-Content -LiteralPath (Join-Path $report 'sql-container.json')
    if ($receipt.status -eq 'passed' -and -not $receipt.containerRemoved) {
        throw 'SQL Server smoke container cleanup failed.'
    }
}
