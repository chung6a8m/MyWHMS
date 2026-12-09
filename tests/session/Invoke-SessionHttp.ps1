#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$ApplicationDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [Parameter(Mandatory)][string]$ExpectedHead,
    [System.Collections.IDictionary]$ExpectedBuildContext,
    [switch]$Baseline,
    [switch]$Browser
)

$ErrorActionPreference = 'Stop'
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'scripts/build/AcceptancePublish.ps1')
$report = [IO.Path]::GetFullPath($ReportDirectory)
$null = New-Item -ItemType Directory -Path $report
$instance = 'MyWhmsUx_' + [guid]::NewGuid().ToString('N')
$server = "(localdb)\$instance"
$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$scratch = Join-Path $temp $instance
$runtime = Join-Path $scratch 'runtime'
$source = Join-Path $scratch 'source'
$assembly = Join-Path $scratch 'fixture/SessionHttp.dll'
$receipt = [ordered]@{
    status = 'failed'
    stage = 'provenance'
    expectedHead = $ExpectedHead
    head = $null
    publishHead = if ($Baseline) { 'f5d4e8a55e888a1eee55fad20a582a969c022942' } else { $ExpectedHead }
    baseline = [bool]$Baseline
    browser = [bool]$Browser
    sqlStarted = $false
}
$registered = $false
$databaseCreated = $false
$previous = @{}

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command exited $LASTEXITCODE." }
}

function Remove-SessionFixture {
    foreach ($name in $previous.Keys) {
        [Environment]::SetEnvironmentVariable($name, $previous[$name])
    }
    if ($registered) {
        try {
            if ($databaseCreated) {
                Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-Q',
                    'ALTER DATABASE SessionQualification SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE SessionQualification;')
            }
        } finally {
            try {
                if ($receipt.sqlStarted) { Invoke-Checked SqlLocalDB @('stop', $instance) }
            } finally { Invoke-Checked SqlLocalDB @('delete', $instance) }
        }
    }
    if (Test-Path -LiteralPath $scratch) {
        $resolved = (Resolve-Path -LiteralPath $scratch).Path
        if ($resolved -cne [IO.Path]::GetFullPath($scratch) -or
            (Split-Path -Leaf $resolved) -cnotmatch '\AMyWhmsUx_[0-9a-f]{32}\z') {
            throw 'Unexpected session fixture cleanup path.'
        }
        Remove-Item -LiteralPath $resolved -Recurse -Force
    }
}

try {
    if ($ExpectedHead -cnotmatch '\A[0-9a-f]{40}\z') { throw 'ExpectedHead must be a full lowercase commit SHA.' }
    if ($Browser -and $Baseline) { throw 'Chrome journeys require the session implementation.' }
    $receipt.head = Assert-QualificationHead $root $ExpectedHead
    $candidate = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
    $null = New-Item -ItemType Directory -Path $scratch
    $receipt.publishProvenance = Copy-AcceptancePublish $root $receipt.head $candidate $runtime $receipt.publishHead $ExpectedBuildContext
    $receipt.assemblySha256 = (Get-FileHash -LiteralPath "$runtime/MyWHMS.Web.dll").Hash
    $receipt.depsSha256 = (Get-FileHash -LiteralPath "$runtime/MyWHMS.Web.deps.json").Hash
    $receipt.runtimeConfigSha256 = (Get-FileHash -LiteralPath "$runtime/MyWHMS.Web.runtimeconfig.json").Hash
    $receipt.runtime = (Get-Content -LiteralPath "$runtime/MyWHMS.Web.runtimeconfig.json" -Raw |
        ConvertFrom-Json).runtimeOptions.frameworks

    Export-QualificationSource $root $receipt.head $source
    $sessionTests = Join-Path $source 'tests/session'
    $fixtureProject = Join-Path $sessionTests 'Http/SessionHttp.csproj'
    $receipt.fixtureSourceSha256 = (Get-FileHash -LiteralPath "$sessionTests/Http/Program.cs").Hash

    $receipt.stage = 'fixture'
    foreach ($name in 'MYWHMS_SESSION_SQL', 'MYWHMS_SESSION_KEYS', 'MYWHMS_SESSION_BROWSER_SCRIPT',
        'MYWHMS_SESSION_BROWSER_REPORT', 'MYWHMS_SESSION_PLAYWRIGHT') {
        $previous[$name] = [Environment]::GetEnvironmentVariable($name)
        [Environment]::SetEnvironmentVariable($name, $null)
    }
    Push-Location -LiteralPath $source
    try {
        $receipt.sdk = Invoke-Checked dotnet @('--version')
        Invoke-Checked dotnet @('build', $fixtureProject, '-c', 'Release', '--nologo', '--tl:off',
            '--artifacts-path', (Join-Path $scratch 'fixture-artifacts'), '-o', (Split-Path -Parent $assembly),
            "-p:SmokePublishDirectory=$runtime")
        $receipt.fixtureAssemblySha256 = (Get-FileHash -LiteralPath $assembly).Hash
        if ($Browser) {
            $dependencies = Join-Path $scratch 'browser'
            $null = New-Item -ItemType Directory -Path $dependencies
            foreach ($name in 'package.json', 'package-lock.json') {
                Copy-Item -LiteralPath "$source/tests/masterdata/Browser/$name" -Destination $dependencies
            }
            $receipt.node = Invoke-Checked node @('--version')
            $receipt.npm = Invoke-Checked npm @('--version')
            $receipt.browserLockSha256 = (Get-FileHash -LiteralPath "$dependencies/package-lock.json").Hash
            Invoke-Checked npm @('ci', '--ignore-scripts', '--no-audit', '--no-fund', '--prefix', $dependencies)
            $env:MYWHMS_SESSION_BROWSER_SCRIPT = Join-Path $sessionTests 'Browser/session.mjs'
            $env:MYWHMS_SESSION_BROWSER_REPORT = Join-Path $report 'browser'
            $env:MYWHMS_SESSION_PLAYWRIGHT = Join-Path $dependencies 'node_modules/playwright/index.mjs'
        }
    } finally { Pop-Location }

    $receipt.stage = 'sql'
    Invoke-Checked SqlLocalDB @('create', $instance)
    $registered = $true
    Invoke-Checked SqlLocalDB @('start', $instance)
    $receipt.sqlStarted = $true
    $dbFiles = $scratch.Replace("'", "''")
    Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-Q', @"
CREATE DATABASE SessionQualification
ON (NAME = SessionQualification, FILENAME = N'$dbFiles\session.mdf')
LOG ON (NAME = SessionQualificationLog, FILENAME = N'$dbFiles\session.ldf');
"@)
    $databaseCreated = $true
    $receipt.sqlVersion = Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-h', '-1', '-W', '-Q',
        "SET NOCOUNT ON; SELECT CONVERT(varchar(32), SERVERPROPERTY('ProductVersion'));") |
        ForEach-Object Trim | Where-Object { $_ }
    $receipt.sqlVersion | Set-Content -LiteralPath (Join-Path $report 'sql-version.log')
    $env:MYWHMS_SESSION_SQL = "Server=$server;Database=SessionQualification;Integrated Security=true;Encrypt=false"
    $env:MYWHMS_SESSION_KEYS = Join-Path $scratch 'keys'

    $receipt.stage = 'journeys'
    Push-Location -LiteralPath $runtime
    try {
        $arguments = @('exec', '--depsfile', './MyWHMS.Web.deps.json',
            '--runtimeconfig', './MyWHMS.Web.runtimeconfig.json', $assembly)
        if ($Baseline) { $arguments += '--baseline' }
        & dotnet @arguments 2>&1 | Tee-Object -FilePath (Join-Path $report 'session-http.log')
        if ($LASTEXITCODE -ne 0) { throw "Session journeys exited $LASTEXITCODE." }
    } finally { Pop-Location }
    $receipt.stage = 'final-provenance'
    $null = Assert-QualificationHead $root $receipt.head
    $receipt.stage = 'complete'
    $receipt.status = 'passed'
} catch {
    $receipt.error = $_.Exception.Message
    throw
} finally {
    try {
        Remove-SessionFixture
        $receipt.cleanup = 'passed'
    } catch {
        $receipt.cleanup = 'failed'
        $receipt.cleanupError = $_.Exception.Message
        $receipt.status = 'failed'
        throw
    } finally {
        $receipt | ConvertTo-Json -Depth 7 | Set-Content -LiteralPath (Join-Path $report 'session-qualification.json')
    }
}
