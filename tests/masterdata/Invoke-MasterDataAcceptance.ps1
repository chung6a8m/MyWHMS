#Requires -Version 7.0
[CmdletBinding(DefaultParameterSetName = 'Full')]
param(
    [Parameter(Mandatory, ParameterSetName = 'Full')][string]$ApplicationDirectory,
    [Parameter(Mandatory, ParameterSetName = 'Baseline')][switch]$BaselineOnly,
    [switch]$WarehouseSecurity,
    [Parameter(ParameterSetName = 'Full')][switch]$Browser,
    [Parameter(ParameterSetName = 'Full')][switch]$Purchasing,
    [Parameter(ParameterSetName = 'Full')][switch]$Sales,
    [Parameter(ParameterSetName = 'Full')][switch]$Transfers,
    [Parameter(ParameterSetName = 'Full')][switch]$Adjustments,
    [Parameter(ParameterSetName = 'Full')][switch]$Counts,
    [Parameter(ParameterSetName = 'Full')][switch]$Returns,
    [Parameter(ParameterSetName = 'Full')][switch]$Reports,
    [Parameter(ParameterSetName = 'Full')][switch]$Attachments,
    [Parameter(ParameterSetName = 'Full')][switch]$Todo,
    [Parameter(ParameterSetName = 'Full')][switch]$ParityCompletion,
    [Parameter(ParameterSetName = 'Full')][switch]$CommercialHardeningBaseline,
    [Parameter(ParameterSetName = 'Full')][switch]$CommercialReviewBaseline,
    [Parameter(ParameterSetName = 'Full')][long[]]$AdditionalMigration = @(),
    [Parameter(ParameterSetName = 'Full')][System.Collections.IDictionary]$ExpectedBuildContext,
    [string]$BaselineApplicationDirectory,
    [System.Collections.IDictionary]$ExpectedBaselineBuildContext,
    [string]$CacheRoot,
    [string]$ScratchRoot,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('full', 'current-business')][string]$Scope = 'full'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$root = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $root 'scripts/build/CurrentBusinessContract.ps1')
$Scope = $Scope.ToLowerInvariant()
$currentBusiness = $Scope -ceq 'current-business'
if ($currentBusiness) { Assert-CurrentBusinessOptions masterdata $PSBoundParameters }
if (!$IsWindows) { throw 'Master data and warehouse security acceptance require Windows SQL Server Express LocalDB.' }
if (($CommercialHardeningBaseline -or $CommercialReviewBaseline) -and !($Browser -and $Purchasing -and $Sales)) {
    throw 'The reviewed commercial baseline requires both commercial browser suites.'
}
if ($CommercialHardeningBaseline -and $CommercialReviewBaseline) { throw 'Choose one commercial baseline.' }

$temp = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$report = [IO.Path]::GetFullPath($ReportDirectory)
$suffix = [guid]::NewGuid().ToString('N')
$scratchName = "mywhms-masterdata-$suffix"
$scratch = Join-Path $temp $scratchName
$instance = "MyWhms01B_$suffix"
$baseline = if ($WarehouseSecurity) { '05896fed439755dc45aa844f7d13783eb97f2d9d' } else { '33a68093f378f78f305023c89fa421d115cd26ac' }
$migration = if ($WarehouseSecurity) { '20261207020000' } else { '20261207010000' }
$upgradeDb = 'MasterDataUpgrade'
$freshDb = 'MasterDataFresh'
$sqlServer = "(localdb)\$instance"
$sqlArgs = @('-S', $sqlServer, '-E', '-C', '-b', '-l', '15')
$expectedBaselineError = if ($WarehouseSecurity) { 51020 } else { 51010 }
$expectedBaselineMessage = if ($WarehouseSecurity) { 'The warehouse scope grant table is missing.' } else { 'A master data table is missing.' }
$registered = $false
$started = $false
$receiptPath = Join-Path $report 'master-data-acceptance.json'
$receipt = [ordered]@{
    status = 'failed'
    mode = if ($currentBusiness) { 'CurrentBusiness' } else { $PSCmdlet.ParameterSetName }
    scope = $Scope
    historicalUpgrade = if ($currentBusiness) { 'NOT_EXECUTED' } else { 'INCLUDED' }
    inputsMatchHead = $false
    warehouseSecurity = [bool]$WarehouseSecurity
    browser = [bool]$Browser
    purchasing = [bool]$Purchasing
    sales = [bool]$Sales
    transfers = [bool]$Transfers
    adjustments = [bool]$Adjustments
    counts = [bool]$Counts
    returns = [bool]$Returns
    reports = [bool]$Reports
    attachments = [bool]$Attachments
    todo = [bool]$Todo
    parityCompletion = [bool]$ParityCompletion
    localDbInstance = $instance
    checks = [ordered]@{}
    cleanupDetails = [ordered]@{}
}
if (!$currentBusiness) { $receipt.baseline = $baseline }

. (Join-Path $PSScriptRoot '../foundation/Remove-FoundationPractice.ps1')
. (Join-Path $root 'scripts/build/AcceptancePublish.ps1')

function Invoke-Checked([string]$Command, [string[]]$Arguments) {
    & $Command @Arguments
    if ($LASTEXITCODE -ne 0) { throw "$Command exited $LASTEXITCODE." }
}

function Get-TestConnection([string]$Database) {
    "Server=$sqlServer;Database=$Database;Integrated Security=true;Encrypt=false"
}

function Invoke-Migration([string]$Directory, [string]$Database, [string]$Stage) {
    $start = [Diagnostics.ProcessStartInfo]::new('dotnet')
    $start.WorkingDirectory = $Directory
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    $start.ArgumentList.Add('MyWHMS.Web.dll')
    $start.ArgumentList.Add('migrate')
    $start.Environment.Clear()
    foreach ($name in 'PATH', 'TEMP', 'TMP', 'SYSTEMROOT', 'WINDIR', 'USERPROFILE', 'LOCALAPPDATA', 'APPDATA', 'DOTNET_ROOT', 'DOTNET_ROOT_X64') {
        $value = [Environment]::GetEnvironmentVariable($name)
        if ($value) { $start.Environment[$name] = $value }
    }
    $start.Environment['Data__Default__ConnectionString'] = Get-TestConnection $Database
    $start.Environment['Data__Default__ProviderName'] = 'Microsoft.Data.SqlClient'
    $start.Environment['DOTNET_ENVIRONMENT'] = 'Production'
    $start.Environment['DataProtection__FolderPath'] = 'master-data-test-keys'
    $start.Environment['BackgroundJobs__Enabled'] = 'false'

    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        $completed = $process.WaitForExit(90000)
        if (!$completed) {
            $process.Kill($true)
            $process.WaitForExit()
        }
        $stdout.GetAwaiter().GetResult() | Set-Content -LiteralPath (Join-Path $report "$Stage-migration.stdout.log")
        $stderr.GetAwaiter().GetResult() | Set-Content -LiteralPath (Join-Path $report "$Stage-migration.stderr.log")
        if (!$completed) { throw "Migration timed out for $Database. See the $Stage migration logs." }
        if ($process.ExitCode -ne 0) {
            throw "Migration failed for $Database (exit $($process.ExitCode)). See the $Stage migration logs."
        }
    } finally {
        if (!$process.HasExited) { $process.Kill($true); $process.WaitForExit() }
        $process.Dispose()
    }
}

function Read-Database([string]$Database, [string]$Query) {
    Invoke-Checked sqlcmd ($sqlArgs + @('-d', $Database, '-h', '-1', '-W', '-Q', "SET NOCOUNT ON; $Query")) |
        ForEach-Object Trim | Where-Object { $_ }
}

function Test-Schema([string]$Database, [string]$Stage) {
    Invoke-Checked sqlcmd ($sqlArgs + @('-d', $Database, '-i', $oracle)) |
        Tee-Object -FilePath (Join-Path $report "$Stage-sql.log") | Out-Host
    if ($WarehouseSecurity) {
        Invoke-Checked sqlcmd ($sqlArgs + @('-d', $Database, '-i', $warehouseOracle)) |
            Tee-Object -FilePath (Join-Path $report "$Stage-warehouse-sql.log") | Out-Host
        if ((Read-Database $Database 'SELECT COUNT(*) FROM dbo.UserWarehouseGrant;') -cne '0') {
            throw "Unexpected automatic warehouse access in $Stage."
        }
    }
    if ($ParityCompletion) {
        Invoke-Checked sqlcmd ($sqlArgs + @('-d', $Database, '-i', (Join-Path $masterDataTests 'Assert-PersonalProfile.sql'))) |
            Tee-Object -FilePath (Join-Path $report "$Stage-profile-sql.log") | Out-Host
    }
    $versions = @(Read-Database $Database 'SELECT [Version] FROM dbo.VersionInfo ORDER BY [Version];')
    $expectedVersions = if ($currentBusiness) { (Get-CurrentBusinessContract masterdata).versions }
        else { $baselineVersions + $migration + $AdditionalMigration }
    if (($versions -join ',') -cne ($expectedVersions -join ',')) {
        throw "Unexpected VersionInfo sequence in $Stage."
    }
    $receipt.checks[$Stage] = @{ status = 'passed'; versions = $versions }
}

function Invoke-Fixture([string]$Name, [string]$Project, [string]$OutputAssembly) {
    $output = Join-Path $scratch $Name
    $arguments = @('build', $Project, '--configuration', 'Release', '--artifacts-path', (Join-Path $output 'artifacts'),
        '--output', $output, "-p:SmokePublishDirectory=$app", '--nologo', '--tl:off')
    if ($Attachments -and $Name -eq 'master-data-http') { $arguments += '-p:EnablePdfAdmissionFixture=true' }
    Invoke-Checked dotnet $arguments | Out-Host
    $fixture = Join-Path $output $OutputAssembly
    $destination = Join-Path $app $OutputAssembly
    if (Test-Path -LiteralPath $destination) {
        throw "The fixture $OutputAssembly would overwrite a qualified publish file."
    }
    Copy-Item -LiteralPath $fixture -Destination $destination
    Push-Location $app
    try {
        $launch = @('exec', '--depsfile', './MyWHMS.Web.deps.json', '--runtimeconfig', './MyWHMS.Web.runtimeconfig.json', $destination)
        & dotnet @launch 2>&1 | Tee-Object -FilePath (Join-Path $report "$Name.log") | Out-Host
        if ($LASTEXITCODE -ne 0) { throw "$Name exited $LASTEXITCODE." }
    } finally { Pop-Location }
}

$null = New-Item -ItemType Directory -Path $report -Force
$null = New-Item -ItemType Directory -Path $scratch
$usingQualificationSource = $false
try {
    $receipt.head = Assert-QualificationHead $root
    $receipt.inputsMatchHead = $true
    if (!$BaselineOnly) {
        $candidate = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
        $app = Join-Path $scratch 'candidate'
        $publishHead = if ($CommercialHardeningBaseline) { 'f64f199ec3286f21bceede72b3b7b4a09c039ee7' }
            elseif ($CommercialReviewBaseline) { 'c9c1306b55bea91181090efc71b2389927f59d8b' }
            else { $receipt.head }
        $receipt.commercialHardeningBaseline = [bool]$CommercialHardeningBaseline
        $receipt.commercialReviewBaseline = [bool]$CommercialReviewBaseline
        $receipt.publishProvenance = Copy-AcceptancePublish $root $receipt.head $candidate $app $publishHead $ExpectedBuildContext
        $receipt.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $app 'MyWHMS.Web.dll')).Hash
    }

    if (!$currentBusiness) {
    $baselineApp = Join-Path $scratch 'baseline'
    $baselineArtifact = $null
    try {
        if (!$BaselineApplicationDirectory) {
            if ($ExpectedBaselineBuildContext) { throw 'ExpectedBaselineBuildContext requires BaselineApplicationDirectory.' }
            . (Join-Path $root 'scripts/build/QualificationCache.ps1')
            if (!$CacheRoot) { $CacheRoot = "$report.build-cache" }
            if (!$ScratchRoot) { $ScratchRoot = Join-Path $temp 'wq' }
            $request = @{ Repository = $root; SourceRef = $baseline; ToolchainSourceRef = $receipt.head; Configuration = 'Release' }
            $baselineArtifact = Get-VerifiedQualificationPublish $request $CacheRoot $ScratchRoot -ReportDirectory (Join-Path $report 'baseline-preparation')
            $BaselineApplicationDirectory = $baselineArtifact.publishPath
            $ExpectedBaselineBuildContext = $baselineArtifact.identity
            $receipt.baselineCacheDisposition = $baselineArtifact.disposition
        }
        $baselineInput = (Resolve-Path -LiteralPath $BaselineApplicationDirectory).Path
        $receipt.baselinePublishProvenance = Copy-AcceptancePublish $root $receipt.head $baselineInput $baselineApp $baseline $ExpectedBaselineBuildContext
        $manifestCopy = Join-Path $report 'baseline-publish-provenance.json'
        [IO.File]::Copy($receipt.baselinePublishProvenance.manifestPath, $manifestCopy)
        if ((Get-FileHash -LiteralPath $manifestCopy).Hash -cne $receipt.baselinePublishProvenance.manifestSha256) {
            throw 'Baseline publish manifest changed during evidence capture.'
        }
        $receipt.baselinePublishProvenance.reportManifest = 'baseline-publish-provenance.json'
        $receipt.baselineAssemblySha256 = (Get-FileHash -LiteralPath (Join-Path $baselineApp 'MyWHMS.Web.dll')).Hash
    } finally {
        if ($baselineArtifact) { $baselineArtifact.lease.Dispose() }
    }

    }

    $inputRoot = Join-Path $scratch 'source'
    Export-QualificationSource $root $receipt.head $inputRoot
    Push-Location -LiteralPath $inputRoot
    $usingQualificationSource = $true
    $masterDataTests = Join-Path $inputRoot 'tests/masterdata'
    $warehouseTests = Join-Path $inputRoot 'tests/warehouse-security'
    $oracle = Join-Path $masterDataTests 'Assert-MasterData.sql'
    $warehouseOracle = Join-Path $warehouseTests 'Assert-WarehouseAccess.sql'
    $activeOracle = if ($WarehouseSecurity) { $warehouseOracle } else { $oracle }
    $receipt.sdk = Invoke-Checked dotnet @('--version')
    $receipt.os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
    $receipt.powerShell = $PSVersionTable.PSVersion.ToString()
    $receipt.oracleSha256 = (Get-FileHash -LiteralPath $oracle).Hash
    if ($WarehouseSecurity) { $receipt.warehouseOracleSha256 = (Get-FileHash -LiteralPath $warehouseOracle).Hash }

    Invoke-Checked SqlLocalDB @('create', $instance) | Out-Host
    $registered = $true
    Invoke-Checked SqlLocalDB @('start', $instance) | Out-Host
    $started = $true
    $receipt.sqlVersion = Read-Database 'master' "SELECT CONVERT(varchar(32), SERVERPROPERTY('ProductVersion'));"

    if (!$currentBusiness) {
    Invoke-Migration $baselineApp $upgradeDb baseline
    $baselineVersions = @(Read-Database $upgradeDb 'SELECT [Version] FROM dbo.VersionInfo ORDER BY [Version];')
    if (!$baselineVersions.Count -or $migration -cin $baselineVersions) { throw 'Invalid baseline migration history.' }
    $negative = & sqlcmd @sqlArgs -d $upgradeDb -i $activeOracle 2>&1
    $negativeExit = $LASTEXITCODE
    $negative | Set-Content -LiteralPath (Join-Path $report 'baseline-sql.log') -Encoding utf8
    $expectedFailure = "(?s)\b$expectedBaselineError\b.*" + [regex]::Escape($expectedBaselineMessage)
    if ($negativeExit -eq 0 -or ($negative -join "`n") -notmatch $expectedFailure) {
        throw "The baseline did not fail for the expected reason. $expectedBaselineMessage"
    }
    $receipt.checks.baseline = @{ status = 'passed'; oracleExit = $negativeExit; sqlError = $expectedBaselineError; versions = $baselineVersions }

    }

    if (!$BaselineOnly) {
        if (!$currentBusiness) {
        $null = Read-Database $upgradeDb "INSERT INTO dbo.Languages (LanguageId, LanguageName) VALUES (N'zz-01b', N'WHMS-01B upgrade sentinel');"
        if ($ParityCompletion) {
            $null = Read-Database $upgradeDb "UPDATE dbo.Users SET DisplayName = N'Existing profile account' WHERE Username = N'admin';"
        }
        if ($WarehouseSecurity) {
            $null = Read-Database $upgradeDb "INSERT INTO dbo.Warehouse (Name) VALUES (N'WHMS-01C upgrade warehouse');"
        }
        Invoke-Migration $app $upgradeDb upgrade
        Test-Schema $upgradeDb 'upgrade'
        if ((Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Languages WHERE LanguageId = N'zz-01b' AND LanguageName = N'WHMS-01B upgrade sentinel';") -cne '1') {
            throw 'The upgrade lost the baseline sentinel.'
        }
        if ($WarehouseSecurity -and (Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Warehouse WHERE Name = N'WHMS-01C upgrade warehouse';") -cne '1') {
            throw 'The scope migration lost the existing warehouse.'
        }
        $receipt.checks.upgrade.sentinel = 'preserved'
        if ($ParityCompletion) {
            if ((Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Users WHERE Username = N'admin' AND DisplayName = N'Existing profile account';") -cne '1' -or
                (Read-Database $upgradeDb 'SELECT COUNT(*) FROM dbo.PersonalProfile;') -cne '0') {
                throw 'The profile migration changed the existing account or seeded profile data.'
            }
            $receipt.checks.upgrade.profileAccount = 'preserved'
        }

        }

        Invoke-Migration $app $freshDb fresh
        Test-Schema $freshDb 'fresh'
        $null = Read-Database $freshDb "INSERT INTO dbo.Warehouse (Name) VALUES (N'WHMS-01B repeat sentinel');"
        if ($ParityCompletion) {
            $null = Read-Database $freshDb @'
INSERT dbo.PersonalProfile (UserId, FirstName, LastName, CompanyLabel)
SELECT UserId, N'Existing', N'Profile', N'Repeat sentinel' FROM dbo.Users WHERE Username = N'admin';
'@
        }
        Invoke-Migration $app $freshDb repeat
        Test-Schema $freshDb 'repeat'
        if ((Read-Database $freshDb "SELECT COUNT(*) FROM dbo.Warehouse WHERE Name = N'WHMS-01B repeat sentinel';") -cne '1') {
            throw 'Repeated migration lost or duplicated the warehouse sentinel.'
        }
        $receipt.checks.repeat.sentinel = 'preserved'
        if ($ParityCompletion) {
            if ((Read-Database $freshDb @'
SELECT COUNT(*) FROM dbo.PersonalProfile AS profile JOIN dbo.Users AS account ON account.UserId = profile.UserId
WHERE account.Username = N'admin' AND profile.FirstName = N'Existing'
    AND profile.LastName = N'Profile' AND profile.CompanyLabel = N'Repeat sentinel';
'@) -cne '1') { throw 'Migration repeat changed the profile sentinel.' }
            $null = Read-Database $freshDb @'
DELETE profile FROM dbo.PersonalProfile AS profile JOIN dbo.Users AS account ON account.UserId = profile.UserId
WHERE account.Username = N'admin' AND profile.CompanyLabel = N'Repeat sentinel';
'@
            $receipt.checks.repeat.profileSentinel = 'preserved'
        }

        $previousConnection = $env:MYWHMS_MASTERDATA_SQL
        $previousMode = $env:MYWHMS_WAREHOUSE_SECURITY
        $browserEnvironment = [ordered]@{
            MYWHMS_BROWSER_SCRIPT = $null
            MYWHMS_BROWSER_REPORT = $null
            MYWHMS_BROWSER_PLAYWRIGHT = $null
            MYWHMS_PURCHASING = if ($Purchasing) { '1' } else { '0' }
            MYWHMS_PURCHASING_BROWSER_SCRIPT = $null
            MYWHMS_SALES = if ($Sales) { '1' } else { '0' }
            MYWHMS_SALES_BROWSER_SCRIPT = $null
            MYWHMS_TRANSFERS = if ($Transfers) { '1' } else { '0' }
            MYWHMS_TRANSFERS_BROWSER_SCRIPT = $null
            MYWHMS_ADJUSTMENTS = if ($Adjustments) { '1' } else { '0' }
            MYWHMS_ADJUSTMENTS_BROWSER_SCRIPT = $null
            MYWHMS_COUNTS = if ($Counts) { '1' } else { '0' }
            MYWHMS_COUNTS_BROWSER_SCRIPT = $null
            MYWHMS_RETURNS = if ($Returns) { '1' } else { '0' }
            MYWHMS_RETURNS_BROWSER_SCRIPT = $null
            MYWHMS_REPORTS = if ($Reports) { '1' } else { '0' }
            MYWHMS_REPORTS_BROWSER_SCRIPT = $null
            MYWHMS_ATTACHMENTS = if ($Attachments) { '1' } else { '0' }
            MYWHMS_ATTACHMENTS_BROWSER_SCRIPT = $null
            MYWHMS_TODO = if ($Todo) { '1' } else { '0' }
            MYWHMS_TODO_BROWSER_SCRIPT = $null
            MYWHMS_PARITY_COMPLETION = if ($ParityCompletion) { '1' } else { '0' }
            MYWHMS_DOCUMENT_XLSX = if ($ParityCompletion -and $Purchasing -and $Sales -and $Transfers -and $Adjustments -and $Counts -and $Returns) { '1' } else { '0' }
            MYWHMS_MASTER_XLSX_BROWSER_SCRIPT = $null
            MYWHMS_PROFILE_BROWSER_SCRIPT = $null
            MYWHMS_COMMERCIAL_HARDENING_BASELINE = if ($CommercialHardeningBaseline) { '1' } else { '0' }
            MYWHMS_COMMERCIAL_REVIEW_BASELINE = if ($CommercialReviewBaseline) { '1' } else { '0' }
        }
        $previousBrowser = @{}
        foreach ($name in $browserEnvironment.Keys) {
            $previousBrowser[$name] = [Environment]::GetEnvironmentVariable($name)
        }
        try {
            if ($Browser) {
                $browserTests = Join-Path $masterDataTests 'Browser'
                $browserDependencies = Join-Path $scratch 'browser'
                $browserReport = Join-Path $report 'browser'
                $null = New-Item -ItemType Directory -Path $browserDependencies, $browserReport
                foreach ($name in 'package.json', 'package-lock.json') {
                    Copy-Item -LiteralPath (Join-Path $browserTests $name) -Destination $browserDependencies
                }
                $receipt.node = Invoke-Checked node @('--version')
                $receipt.npm = Invoke-Checked npm @('--version')
                Invoke-Checked npm @('ci', '--ignore-scripts', '--no-audit', '--no-fund', '--prefix', $browserDependencies) |
                    Tee-Object -FilePath (Join-Path $report 'browser-install.log') | Out-Host
                $browserEnvironment['MYWHMS_BROWSER_SCRIPT'] = Join-Path $browserTests 'exact-decimal.mjs'
                if ($Purchasing) { $browserEnvironment['MYWHMS_PURCHASING_BROWSER_SCRIPT'] = Join-Path $browserTests 'purchasing.mjs' }
                if ($Sales) { $browserEnvironment['MYWHMS_SALES_BROWSER_SCRIPT'] = Join-Path $browserTests 'sales.mjs' }
                if ($Transfers) { $browserEnvironment['MYWHMS_TRANSFERS_BROWSER_SCRIPT'] = Join-Path $browserTests 'transfers.mjs' }
                if ($Adjustments) { $browserEnvironment['MYWHMS_ADJUSTMENTS_BROWSER_SCRIPT'] = Join-Path $browserTests 'adjustments.mjs' }
                if ($Counts) { $browserEnvironment['MYWHMS_COUNTS_BROWSER_SCRIPT'] = Join-Path $browserTests 'counts.mjs' }
                if ($Returns) { $browserEnvironment['MYWHMS_RETURNS_BROWSER_SCRIPT'] = Join-Path $browserTests 'returns.mjs' }
                if ($Reports) { $browserEnvironment['MYWHMS_REPORTS_BROWSER_SCRIPT'] = Join-Path $browserTests 'reports.mjs' }
                if ($Attachments) { $browserEnvironment['MYWHMS_ATTACHMENTS_BROWSER_SCRIPT'] = Join-Path $browserTests 'attachments.mjs' }
                if ($Todo) { $browserEnvironment['MYWHMS_TODO_BROWSER_SCRIPT'] = Join-Path $browserTests 'todo.mjs' }
                if ($ParityCompletion) {
                    $browserEnvironment['MYWHMS_MASTER_XLSX_BROWSER_SCRIPT'] = Join-Path $browserTests 'master-grid-excel.mjs'
                    $browserEnvironment['MYWHMS_PROFILE_BROWSER_SCRIPT'] = Join-Path $browserTests 'profile.mjs'
                }
                $browserEnvironment['MYWHMS_BROWSER_REPORT'] = $browserReport
                $browserEnvironment['MYWHMS_BROWSER_PLAYWRIGHT'] = Join-Path $browserDependencies 'node_modules/playwright/index.mjs'
            }
            foreach ($name in $browserEnvironment.Keys) {
                Set-Item -LiteralPath "Env:$name" -Value $browserEnvironment[$name]
            }
            $env:MYWHMS_MASTERDATA_SQL = Get-TestConnection $freshDb
            $env:MYWHMS_WAREHOUSE_SECURITY = if ($WarehouseSecurity) { '1' } else { '0' }
            Invoke-Fixture 'master-data-http' (Join-Path $masterDataTests 'Http/MasterDataHttp.csproj') 'MasterDataHttp.dll'
            $receipt.checks.http = 'passed'
            if ($Browser) { $receipt.checks.browser = 'passed' }
            Invoke-Fixture 'master-data-contracts' (Join-Path $masterDataTests 'Contracts/Contracts.csproj') 'MasterDataContracts.dll'
            $receipt.checks.contracts = 'passed'
            if ($WarehouseSecurity) {
                Invoke-Fixture 'warehouse-security-contracts' (Join-Path $warehouseTests 'Contracts/WarehouseSecurityContracts.csproj') 'WarehouseSecurityContracts.dll'
                $receipt.checks.warehouseContracts = 'passed'
            }
        } finally {
            $env:MYWHMS_MASTERDATA_SQL = $previousConnection
            $env:MYWHMS_WAREHOUSE_SECURITY = $previousMode
            foreach ($name in $previousBrowser.Keys) {
                Set-Item -LiteralPath "Env:$name" -Value $previousBrowser[$name]
            }
        }
    }
    $receipt.inputsMatchHead = $false
    $null = Assert-QualificationHead $root $receipt.head
    $receipt.inputsMatchHead = $true
    $receipt.status = 'passed'
} catch {
    $receipt.error = $_.Exception.Message
    throw
} finally {
    try {
        if ($usingQualificationSource) { Pop-Location }
        if ($registered) {
            $dropFailures = @()
            if ($started) {
                $databases = if ($currentBusiness) { @($freshDb) } else { @($freshDb, $upgradeDb) }
                foreach ($database in $databases) {
                    $drop = "IF DB_ID(N'$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]; END;"
                    & sqlcmd @sqlArgs -d master -Q $drop *> $null
                    if ($LASTEXITCODE -ne 0) {
                        $dropFailures += $database
                        $receipt.cleanupDetails[$database] = 'DROP failed'
                    } else {
                        $receipt.cleanupDetails[$database] = 'dropped or already absent'
                    }
                }
            }
            & SqlLocalDB stop $instance -k *> $null
            & SqlLocalDB delete $instance *> $null
            $instances = Invoke-Checked SqlLocalDB @('info') | ForEach-Object Trim
            if ($instances -contains $instance) { throw 'The disposable LocalDB instance remains registered.' }
            $receipt.cleanupDetails.instanceRegistration = 'absent'
            $localInstances = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Microsoft/Microsoft SQL Server Local DB/Instances'
            Remove-PracticeDirectory $localInstances $instance
        }
        Remove-PracticeDirectory $temp $scratchName
        $receipt.cleanupDetails.scratchDirectory = 'absent'
        if ($dropFailures) { throw "Could not explicitly drop test databases: $($dropFailures -join ', ')." }
        $receipt.cleanup = 'passed'
    } catch {
        $receipt.status = 'failed'
        $receipt.cleanup = $_.Exception.Message
        if (!$receipt.error) { throw }
    } finally {
        $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
    }
}
Write-Host "Master data acceptance evidence: $receiptPath"
