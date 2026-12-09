#Requires -Version 7.0
param(
    [Parameter(Mandatory)][string]$ApplicationDirectory,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [switch]$Baseline,
    [switch]$Browser
)

$ErrorActionPreference = 'Stop'
$application = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
$report = [IO.Path]::GetFullPath($ReportDirectory)
$null = [IO.Directory]::CreateDirectory($report)
$instance = 'MyWhmsUx_' + [guid]::NewGuid().ToString('N')
$server = "(localdb)\$instance"
$assembly = Join-Path $report 'fixture/SessionHttp.dll'
$created = $false
$scratch = Join-Path ([IO.Path]::GetTempPath()) $instance
$previous = @{}
if ($Browser -and $Baseline) { throw 'Chrome journeys require the session implementation.' }
foreach ($name in 'MYWHMS_SESSION_SQL', 'MYWHMS_SESSION_KEYS', 'MYWHMS_SESSION_BROWSER_SCRIPT',
    'MYWHMS_SESSION_BROWSER_REPORT', 'MYWHMS_SESSION_PLAYWRIGHT') {
    $previous[$name] = [Environment]::GetEnvironmentVariable($name)
    Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
}

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command exited $LASTEXITCODE" }
}

try {
    Invoke-Checked SqlLocalDB @('create', $instance)
    $created = $true
    Invoke-Checked SqlLocalDB @('start', $instance)
    Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-Q',
        'CREATE DATABASE SessionQualification;')
    Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-Q',
        "SELECT SERVERPROPERTY('ProductVersion') AS sql_version;") |
        Set-Content -LiteralPath (Join-Path $report 'sql-version.log')

    Invoke-Checked dotnet @('build', (Join-Path $PSScriptRoot 'Http/SessionHttp.csproj'),
        '-c', 'Release', '--nologo', '--tl:off', '--artifacts-path', (Join-Path $report 'fixture-artifacts'),
        '-o', (Split-Path $assembly), "-p:SmokePublishDirectory=$application")

    $env:MYWHMS_SESSION_SQL = "Server=$server;Database=SessionQualification;Integrated Security=true;Encrypt=false"
    $env:MYWHMS_SESSION_KEYS = Join-Path $scratch 'keys'
    if ($Browser) {
        $dependencies = Join-Path $scratch 'browser'
        $null = [IO.Directory]::CreateDirectory($dependencies)
        $masterBrowser = Join-Path $PSScriptRoot '../masterdata/Browser'
        foreach ($name in 'package.json', 'package-lock.json') {
            Copy-Item -LiteralPath (Join-Path $masterBrowser $name) -Destination $dependencies
        }
        Invoke-Checked npm @('ci', '--ignore-scripts', '--no-audit', '--no-fund', '--prefix', $dependencies)
        $env:MYWHMS_SESSION_BROWSER_SCRIPT = Join-Path $PSScriptRoot 'Browser/session.mjs'
        $env:MYWHMS_SESSION_BROWSER_REPORT = Join-Path $report 'browser'
        $env:MYWHMS_SESSION_PLAYWRIGHT = Join-Path $dependencies 'node_modules/playwright/index.mjs'
    }
    $runtime = Join-Path $scratch 'runtime'
    $null = [IO.Directory]::CreateDirectory($runtime)
    foreach ($item in Get-ChildItem -LiteralPath $application -Force) {
        Copy-Item -LiteralPath $item.FullName -Destination $runtime -Recurse -Force
    }
    Push-Location -LiteralPath $runtime
    try {
        $arguments = @('exec', '--depsfile', './MyWHMS.Web.deps.json',
            '--runtimeconfig', './MyWHMS.Web.runtimeconfig.json', $assembly)
        if ($Baseline) { $arguments += '--baseline' }
        Invoke-Checked dotnet $arguments | Tee-Object -FilePath (Join-Path $report 'session-http.log')
    }
    finally {
        Pop-Location
    }
}
finally {
    foreach ($name in $previous.Keys) {
        if ($null -eq $previous[$name]) {
            Remove-Item -LiteralPath "Env:$name" -ErrorAction SilentlyContinue
        } else {
            [Environment]::SetEnvironmentVariable($name, $previous[$name])
        }
    }
    if (Test-Path -LiteralPath $scratch) {
        $resolved = (Resolve-Path -LiteralPath $scratch).Path
        if ($resolved -ceq [IO.Path]::GetFullPath($scratch) -and
            (Split-Path -Leaf $resolved) -cmatch '^MyWhmsUx_[0-9a-f]{32}$') {
            Remove-Item -LiteralPath $resolved -Recurse -Force
        }
    }
    if ($created) {
        try {
            Invoke-Checked sqlcmd @('-S', $server, '-E', '-C', '-b', '-Q',
                'ALTER DATABASE SessionQualification SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE SessionQualification;')
        }
        finally {
            Invoke-Checked SqlLocalDB @('stop', $instance)
            Invoke-Checked SqlLocalDB @('delete', $instance)
        }
    }
}
