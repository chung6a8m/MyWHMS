#Requires -Version 7.4
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$Workspace,
    [Parameter(Mandatory)][string]$EvidenceDirectory,
    [Parameter(Mandatory)][string]$NodeDirectory,
    [Parameter(Mandatory)][string]$CacheRoot,
    [Parameter(Mandatory)][string]$ScratchRoot
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $true
$ProgressPreference = 'SilentlyContinue'
$repo = (Resolve-Path (Join-Path $PSScriptRoot '../..')).Path
$dev = Join-Path $repo 'scripts/dev'
$app = Join-Path $repo 'src/MyWHMS.Web'
$quick = [IO.Path]::GetFullPath("$Workspace-quick")
if (!$IsWindows -or (Test-Path -LiteralPath $Workspace) -or (Test-Path -LiteralPath $quick) -or
    (Test-Path -LiteralPath $EvidenceDirectory) -or (git -C $repo status --porcelain)) {
    throw 'Use a clean disposable Windows source export and fresh workspace and report paths.'
}
. (Join-Path $repo 'scripts/build/QualificationCache.ps1')
$head = git -C $repo rev-parse --verify HEAD
$tree = git -C $repo rev-parse "$head^{tree}"
$env:PATH = "$NodeDirectory;$env:PATH"
$pins = Get-WhmsToolchainPins $repo
$instance = 'Trial_' + [guid]::NewGuid().ToString('N')
$quickInstance = 'Quick_' + [guid]::NewGuid().ToString('N')
$quickDatabase = 'WhmsDevQuickLoop'
$mdf = Join-Path $quick 'quick-data.mdf'
$ldf = Join-Path $quick 'quick-log.ldf'
$report = [ordered]@{ testedSha = $head; testedTree = $tree; status = 'FAIL'; pins = $pins
    quickInstance = $quickInstance; quickDatabase = $quickDatabase; trialInstance = $instance; restart = @() }
$null = New-Item -ItemType Directory -Path $EvidenceDirectory, $quick
$source = Join-Path $app 'Initialization/Startup.cs'
$original = [IO.File]::ReadAllBytes($source)
$edited = $null
$created = $false
$databaseCreated = $false
$process = $null
$bodyPassed = $false

function Get-FreeLoopbackPort {
    $listener = [Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback, 0)
    try { $listener.Start(); $listener.LocalEndpoint.Port } finally { $listener.Stop() }
}

function Assert-FrameHeader([int]$Port, [string]$Expected, [Diagnostics.Process]$Application) {
    $timer = [Diagnostics.Stopwatch]::StartNew()
    do {
        if ($Application -and $Application.HasExited) { throw 'Quick-loop application exited before HTTP readiness.' }
        $response = try { Invoke-WebRequest "http://127.0.0.1:$Port/Account/Login/" -NoProxy -TimeoutSec 2 -MaximumRedirection 0 }
            catch [System.Net.Http.HttpRequestException] { $null }
            catch [System.Threading.Tasks.TaskCanceledException] { $null }
        if ($response) {
            $actual = $response.Headers['X-Frame-Options'] -join ','
            if ($response.StatusCode -ne 200 -or $actual -cne $Expected) {
                throw "HTTP login returned $($response.StatusCode) and frame policy '$actual'; expected 200 and '$Expected'."
            }
            return @{ statusCode = $response.StatusCode; framePolicy = $actual; port = $Port }
        }
        Start-Sleep -Milliseconds 250
    } while ($timer.Elapsed.TotalSeconds -lt 45)
    throw 'Application did not serve the loopback login page.'
}

try {
    $trialPort = Get-FreeLoopbackPort
    & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Instance $instance -Port $trialPort `
        -NodeDirectory $NodeDirectory -CacheRoot $CacheRoot -ScratchRoot $ScratchRoot *> (Join-Path $EvidenceDirectory 'initialize.log')
    $initial = & "$dev/Get-DevStatus.ps1" -Workspace $Workspace
    if ($initial.Status -cne 'STOPPED') { throw 'The disposable verified trial did not finish initialization stopped.' }
    $releaseRoot = Join-Path $Workspace "runtime/$($initial.Release)"
    $publication = Join-Path $releaseRoot 'published'
    $releasePath = Join-Path $releaseRoot 'release.json'
    $release = Get-Content -LiteralPath $releasePath -Raw | ConvertFrom-Json -AsHashtable
    $qualified = Read-QualifiedPublish $publication $head $release.BuildContext
    $releaseHash = (Get-FileHash -LiteralPath $releasePath).Hash
    $report.qualified = @{ release = $initial.Release; effectiveKey = $release.BuildContext.key
        manifestSha256 = $qualified.manifestSha256; releaseSha256 = $releaseHash; fileCount = $qualified.fileCount
        cacheDisposition = $release.Source.CacheDisposition }
    Copy-Item -LiteralPath $qualified.manifestPath -Destination $EvidenceDirectory

    Push-Location -LiteralPath $repo
    try {
        dotnet restore MyWHMS.slnx --locked-mode *> (Join-Path $EvidenceDirectory 'quick-restore.log')
        dotnet build MyWHMS.slnx -c Debug --no-restore *> (Join-Path $EvidenceDirectory 'quick-build-before.log')
        $quickOutput = Join-Path $app 'bin/Debug/net10.0'
        $assembly = Join-Path $quickOutput 'MyWHMS.Web.dll'
        $before = (Get-FileHash -LiteralPath $assembly).Hash
        $old = 'context.Response.Headers.XFrameOptions = "SAMEORIGIN";'
        $text = [Text.Encoding]::UTF8.GetString($original)
        if (!$text.Contains($old)) { throw 'Expected frame-policy fixture was missing from the committed source.' }
        $edited = [Text.Encoding]::UTF8.GetBytes($text.Replace($old, 'context.Response.Headers.XFrameOptions = "DENY";'))
        [IO.File]::WriteAllBytes($source, $edited)
        dotnet build MyWHMS.slnx -c Debug --no-restore *> (Join-Path $EvidenceDirectory 'quick-build-after.log')
        $after = (Get-FileHash -LiteralPath $assembly).Hash
        if ($before -ceq $after) { throw 'The quick rebuild did not consume the dirty C# source.' }
        $report.quickBuild = @{ configuration = 'Debug'; beforeAssemblySha256 = $before; afterAssemblySha256 = $after
            dirtySourceSha256 = (Get-FileHash -LiteralPath $source).Hash }
    } finally { Pop-Location }

    $negative = try { Read-QualifiedPublish $quickOutput $head $release.BuildContext | Out-Null; $null } catch { $_.Exception.Message }
    if ($negative -notmatch 'Qualification publish manifest is missing') { throw "Unqualified quick build was not rejected: $negative" }
    $report.quickQualificationRejection = $negative
    $negative = try { & "$dev/Initialize-Dev.ps1" -Workspace $Workspace -Update -CacheRoot $CacheRoot -ScratchRoot $ScratchRoot | Out-Null; $null }
        catch { $_.Exception.Message }
    if ($negative -notmatch 'Commit source changes') { throw "Dirty quick edit was not rejected by trial Update: $negative" }
    $report.quickActivationRejection = $negative

    if (@(SqlLocalDB info) -contains $quickInstance) { throw 'The disposable quick-loop LocalDB name is already in use.' }
    SqlLocalDB create $quickInstance -s *> (Join-Path $EvidenceDirectory 'quick-localdb.log')
    $created = $true
    $sql = @('-S', "(localdb)\$quickInstance", '-E', '-C', '-b')
    $mdfLiteral = $mdf.Replace("'", "''")
    $ldfLiteral = $ldf.Replace("'", "''")
    $create = "CREATE DATABASE [$quickDatabase] ON (NAME=N'QuickData', FILENAME=N'$mdfLiteral') LOG ON (NAME=N'QuickLog', FILENAME=N'$ldfLiteral')"
    sqlcmd @sql -d master -Q $create *> (Join-Path $EvidenceDirectory 'quick-create-sql.log')
    $databaseCreated = $true
    $observedFiles = @(sqlcmd @sql -d $quickDatabase -h -1 -W -Q 'SET NOCOUNT ON; SELECT physical_name FROM sys.database_files' |
        Where-Object { $_.Trim() })
    if ($observedFiles.Count -ne 2 -or $mdf -cnotin $observedFiles -or $ldf -cnotin $observedFiles) {
        throw 'The quick-loop database files are outside its owned workspace.'
    }
    $report.quickSqlFiles = $observedFiles
    $runEnvironment = @{}
    foreach ($name in [Environment]::GetEnvironmentVariables().Keys) {
        if ($name -match '^(ASPNETCORE_|DOTNET_|COREHOST_|CORECLR_|Data[:_]|ConnectionStrings[:_]|Kestrel[:_]|URLS$|HTTP_PORTS$|HTTPS_PORTS$|LaptopTrial[:_]|StartNodeScripts$|ClamAV[:_]|SmtpSettings[:_]|UploadSettings[:_]|DataProtection[:_]|UseForwardedHeaders$|BackgroundJobs[:_])') {
            $runEnvironment[$name] = $null
        }
    }
    $runEnvironment['DOTNET_ENVIRONMENT'] = 'Development'
    $runEnvironment['ASPNETCORE_ENVIRONMENT'] = 'Development'
    $runEnvironment['Data__Default__ConnectionString'] = "Server=(localdb)\$quickInstance;Database=$quickDatabase;Integrated Security=true;Encrypt=false;TrustServerCertificate=true"
    $runEnvironment['Data__Default__ProviderName'] = 'Microsoft.Data.SqlClient'
    $runEnvironment['UploadSettings__Path'] = Join-Path $quick 'upload'
    $runEnvironment['SmtpSettings__PickupPath'] = Join-Path $quick 'mail'
    $runEnvironment['DataProtection__FolderPath'] = Join-Path $quick 'keys'
    $runEnvironment['ClamAV__Enabled'] = 'false'
    $runEnvironment['BackgroundJobs__Enabled'] = 'false'
    $runEnvironment['StartNodeScripts'] = ''
    $port = Get-FreeLoopbackPort
    $launch = @{ FilePath = (Get-Command dotnet -CommandType Application -TotalCount 1).Source
        WorkingDirectory = $app; Environment = $runEnvironment; WindowStyle = 'Hidden'; PassThru = $true }
    $files = @{ RedirectStandardOutput = (Join-Path $EvidenceDirectory 'quick-migrate.log')
        RedirectStandardError = (Join-Path $EvidenceDirectory 'quick-migrate-error.log') }
    $runtimeArgs = @('"' + $assembly + '"')
    $migration = Start-Process @launch @files -ArgumentList ($runtimeArgs + 'migrate')
    try {
        if (!$migration.WaitForExit(90000) -or $migration.ExitCode -ne 0) { throw 'Disposable quick-loop migrations failed.' }
    } finally { if (!$migration.HasExited) { $migration.Kill(); $migration.WaitForExit() }; $migration.Dispose() }
    sqlcmd @sql -d $quickDatabase -Q 'SELECT DB_NAME() AS database_name, COUNT(*) AS applied_migrations FROM dbo.VersionInfo' *> (Join-Path $EvidenceDirectory 'quick-sql.log')
    $files.RedirectStandardOutput = Join-Path $EvidenceDirectory 'quick-app.log'
    $files.RedirectStandardError = Join-Path $EvidenceDirectory 'quick-app-error.log'
    $process = Start-Process @launch @files -ArgumentList ($runtimeArgs + @('--urls', "http://127.0.0.1:$port"))
    $report.quickHttp = Assert-FrameHeader $port 'DENY' $process

    for ($cycle = 1; $cycle -le 2; $cycle++) {
        $startLog = Join-Path $EvidenceDirectory "trial-start-$cycle.log"
        & "$dev/Start-Dev.ps1" -Workspace $Workspace -NoBrowser *> $startLog
        if (Select-String -LiteralPath $startLog -Pattern 'Building .* through the verified publish cache') {
            throw 'Trial Start attempted to prepare a publish.'
        }
        $running = & "$dev/Get-DevStatus.ps1" -Workspace $Workspace
        if ($running.Status -cne 'READY' -or $running.Release -cne $initial.Release) { throw 'Restart did not run the original qualified trial release.' }
        $http = Assert-FrameHeader $trialPort 'SAMEORIGIN'
        & "$dev/Stop-Dev.ps1" -Workspace $Workspace *> (Join-Path $EvidenceDirectory "trial-stop-$cycle.log")
        if ((& "$dev/Get-DevStatus.ps1" -Workspace $Workspace).Status -cne 'STOPPED') { throw 'The disposable trial did not stop.' }
        $report.restart += @{ cycle = $cycle; release = $running.Release; processId = $running.Pid; http = $http }
    }
    $verified = Read-QualifiedPublish $publication $head $release.BuildContext
    $releaseFolders = @(Get-ChildItem -LiteralPath (Join-Path $Workspace 'runtime') -Directory)
    if ($releaseFolders.Count -ne 1 -or (Get-FileHash -LiteralPath $releasePath).Hash -cne $releaseHash -or
        $verified.manifestSha256 -cne $qualified.manifestSha256) { throw 'Quick build or restart changed the qualified trial inventory.' }
    $bodyPassed = $true
} catch {
    $report.error = $_.Exception.Message
    throw
} finally {
    try {
        try {
            if ($process) {
                if (!$process.HasExited) { $process.Kill(); $process.WaitForExit() }
                $process.Dispose()
            }
            if ($created) {
                try {
                    if ($databaseCreated) {
                        sqlcmd @sql -d master -Q "DROP DATABASE [$quickDatabase]" *> (Join-Path $EvidenceDirectory 'quick-drop-sql.log')
                        if ([IO.File]::Exists($mdf) -or [IO.File]::Exists($ldf)) { throw 'The owned quick-loop database files remain.' }
                        $report.quickDatabaseRemoved = $true
                    }
                } finally {
                    SqlLocalDB stop $quickInstance -i *> (Join-Path $EvidenceDirectory 'quick-localdb-stop.log')
                    SqlLocalDB delete $quickInstance *> (Join-Path $EvidenceDirectory 'quick-localdb-delete.log')
                }
                if (@(SqlLocalDB info) -contains $quickInstance) { throw 'The quick-loop LocalDB instance still exists.' }
                $report.quickInstanceRemoved = $true
            }
        } finally {
            if ($edited) { [IO.File]::WriteAllBytes($source, $original) }
            & "$dev/Stop-Dev.ps1" -Workspace $Workspace | Out-Null
        }
        if ($bodyPassed) { $report.status = 'PASS' }
    } catch {
        $report.cleanupError = $_.Exception.Message
        throw
    } finally {
        $report | ConvertTo-Json -Depth 10 | Set-Content -LiteralPath (Join-Path $EvidenceDirectory 'quick-loop.json') -Encoding utf8
    }
}
