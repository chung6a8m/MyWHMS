#Requires -Version 7.0
[CmdletBinding()]
param(
    [Parameter(Mandatory)][string]$ApplicationDirectory,
    [Parameter(Mandatory)][string]$PreviousApplicationDirectory,
    [string]$PreviousHead = 'HEAD^',
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('WHMS-02A', 'WHMS-02B')][string]$Increment = 'WHMS-02A'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if (!$IsWindows) { throw 'Inventory acceptance requires Windows SQL Server Express LocalDB.' }
$Increment = $Increment.ToUpperInvariant()

$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationProvenance.ps1')
. (Join-Path $PSScriptRoot '../foundation/Remove-FoundationPractice.ps1')

$tempRoot = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$suffix = [guid]::NewGuid().ToString('N')
$scratchName = "$($Increment.ToLowerInvariant())-$suffix"
$scratch = Join-Path $tempRoot $scratchName
# Both increments run the 02A fixtures, which allowlist this instance prefix and database name.
$instance = "MyWhms02A_$suffix"
$server = "(localdb)\$instance"
$sqlArgs = @('-S', $server, '-E', '-C', '-b', '-r1', '-l', '15', '-t', '45')
$freshDb = 'InventoryFresh'
$upgradeDb = 'InventoryUpgrade'
$withReservations = $Increment -eq 'WHMS-02B'
$baselineMigration, $migration = if ($withReservations) {
    '20261207030000', '20261207040000'
} else {
    '20261207020000', '20261207030000'
}
$report = [IO.Path]::GetFullPath($ReportDirectory)
$receiptPath = Join-Path $report 'inventory-acceptance.json'
$registered = $false
$started = $false
$receipt = [ordered]@{
    status = 'failed'
    increment = $Increment
    inputsMatchHead = $false
    localDbInstance = $instance
    checks = [ordered]@{}
    cleanupDetails = [ordered]@{}
}

function Invoke-Logged([string]$Command, [string[]]$Arguments, [string]$Log, [switch]$AllowFailure) {
    $output = @(& $Command @Arguments 2>&1)
    $exit = $LASTEXITCODE
    $lines = @($output | ForEach-Object ToString)
    [IO.File]::WriteAllLines((Join-Path $report "$Log.log"), [string[]]$lines)
    if ($exit -ne 0 -and !$AllowFailure) { throw "$Command exited $exit. See $Log.log." }
    @{ exit = $exit; lines = $lines }
}

function New-TestConnection([string]$Database) {
    "Server=$server;Database=$Database;Integrated Security=true;Encrypt=false"
}

function Invoke-DotnetChild([string]$Directory, [string[]]$Arguments, [hashtable]$Environment, [string]$Log) {
    $start = [Diagnostics.ProcessStartInfo]::new('dotnet')
    $start.WorkingDirectory = $Directory
    $start.UseShellExecute = $false
    $start.CreateNoWindow = $true
    $start.RedirectStandardOutput = $true
    $start.RedirectStandardError = $true
    foreach ($argument in $Arguments) { $start.ArgumentList.Add($argument) }
    $start.Environment.Clear()
    foreach ($name in 'PATH', 'TEMP', 'TMP', 'SYSTEMROOT', 'WINDIR', 'USERPROFILE', 'LOCALAPPDATA', 'APPDATA', 'DOTNET_ROOT', 'DOTNET_ROOT_X64') {
        $value = [Environment]::GetEnvironmentVariable($name)
        if ($value) { $start.Environment[$name] = $value }
    }
    foreach ($name in $Environment.Keys) { $start.Environment[$name] = $Environment[$name] }

    $process = [Diagnostics.Process]::Start($start)
    try {
        $stdout = $process.StandardOutput.ReadToEndAsync()
        $stderr = $process.StandardError.ReadToEndAsync()
        if (!$process.WaitForExit(120000)) { throw "dotnet timed out. See $Log logs." }
        if ($process.ExitCode -ne 0) { throw "dotnet exited $($process.ExitCode). See $Log logs." }
    } finally {
        if (!$process.HasExited) { $process.Kill($true); $process.WaitForExit() }
        [IO.File]::WriteAllText((Join-Path $report "$Log.stdout.log"), $stdout.GetAwaiter().GetResult())
        [IO.File]::WriteAllText((Join-Path $report "$Log.stderr.log"), $stderr.GetAwaiter().GetResult())
        $process.Dispose()
    }
}

function Invoke-Migration([string]$Directory, [string]$Database, [string]$Stage) {
    Invoke-DotnetChild $Directory @('MyWHMS.Web.dll', 'migrate') @{
        Data__Default__ConnectionString = New-TestConnection $Database
        Data__Default__ProviderName = 'Microsoft.Data.SqlClient'
        DOTNET_ENVIRONMENT = 'Production'
        DataProtection__FolderPath = 'inventory-test-keys'
        BackgroundJobs__Enabled = 'false'
    } "$Stage-migration"
}

function Read-Database([string]$Database, [string]$Query, [string]$Log) {
    $result = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-h', '-1', '-W', '-Q', "SET NOCOUNT ON; $Query")) $Log
    $result.lines | ForEach-Object Trim | Where-Object { $_ }
}

function Read-Versions([string]$Database, [string]$Stage) {
    Read-Database $Database 'SELECT [Version] FROM dbo.VersionInfo ORDER BY [Version];' "$Stage-versions"
}

function Test-Schema([string]$Database, [string]$Stage) {
    $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $oracle)) "$Stage-sql"
    if ($withReservations) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $reservationOracle)) "$Stage-reservation-sql"
    }
    $versions = @(Read-Versions $Database $Stage)
    if (($versions -join ',') -cne (($baselineVersions + $migration) -join ',')) {
        throw "Unexpected migration history at $Stage. See $Stage-versions.log."
    }
    $compatibility = Read-Database $Database 'SELECT compatibility_level FROM sys.databases WHERE database_id = DB_ID();' "$Stage-compatibility"
    if ([int]$compatibility -lt 150) { throw "SQL compatibility level 150 or greater is required at $Stage." }
    $receipt.checks[$Stage] = @{ status = 'passed'; versions = $versions; compatibilityLevel = $compatibility; sqlLog = "$Stage-sql.log" }
    if ($withReservations) { $receipt.checks[$Stage].reservationSqlLog = "$Stage-reservation-sql.log" }
}

function Read-StockFingerprint([string]$Stage) {
    Read-Database $freshDb @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT * FROM dbo.InventoryOperation
    ORDER BY OperationId FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT * FROM dbo.InventoryLedger
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT * FROM dbo.InventoryBalance
    ORDER BY WarehouseId, ProductId FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
'@ "$Stage-stock-fingerprint"
    if ($withReservations) {
        Read-Database $freshDb @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryReservationOrder
    ORDER BY OrderId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryReservation
    ORDER BY OrderId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryNegativePolicy
    ORDER BY WarehouseId, ProductId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryNegativePolicyAudit
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
'@ "$Stage-reservation-fingerprint"
    }
}

function Add-UpgradeStockSentinel {
    $null = Read-Database $upgradeDb @'
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @WarehouseId int = (SELECT Id FROM dbo.Warehouse WHERE Name = N'WHMS-02B upgrade sentinel');
INSERT dbo.UnitMeasure (Name) VALUES (N'WHMS-02B upgrade unit');
DECLARE @UnitId int = SCOPE_IDENTITY();
INSERT dbo.ProductGroup (Name) VALUES (N'WHMS-02B upgrade group');
DECLARE @GroupId int = SCOPE_IDENTITY();
INSERT dbo.Product (Number, Name, BaseUnitMeasureId, ProductGroupId)
VALUES ('WHMS-02B-UPGRADE', N'WHMS-02B upgrade product', @UnitId, @GroupId);
DECLARE @ProductId int = SCOPE_IDENTITY();
DECLARE @OperationId uniqueidentifier = 'c8d0eb06-5541-4a86-a552-a6e5dc3d0002';
INSERT dbo.InventoryOperation (OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency)
SELECT @OperationId, 'UpgradeFixture', 1, '20261207', BaseCurrency FROM dbo.CompanySettings WHERE Id = 1;
INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta)
VALUES (@OperationId, 1, @WarehouseId, @ProductId, @UnitId, 5.000001);
INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity)
VALUES (@WarehouseId, @ProductId, @UnitId, 5.000001);
COMMIT TRANSACTION;
'@ 'upgrade-stock-sentinel-insert'
}

function Test-UpgradeStockSentinel {
    $observed = Read-Database $upgradeDb @'
SELECT COUNT(*)
FROM dbo.InventoryOperation AS op
JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = op.OperationId
JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = ledger.WarehouseId AND balance.ProductId = ledger.ProductId
JOIN dbo.Product AS product ON product.Id = ledger.ProductId
JOIN dbo.Warehouse AS warehouse ON warehouse.Id = ledger.WarehouseId
WHERE op.OperationId = 'c8d0eb06-5541-4a86-a552-a6e5dc3d0002'
  AND op.DocumentType = 'UpgradeFixture' AND op.DocumentId = 1 AND op.BusinessDate = '20261207'
  AND op.NegativeAdjustmentReason IS NULL
  AND ledger.LineId = 1 AND ledger.QuantityDelta = 5.000001
  AND ledger.ReservationOrderId IS NULL AND ledger.ReservationLineId IS NULL
  AND balance.OnHandQuantity = 5.000001 AND balance.ReservedQuantity = 0
  AND product.Number = 'WHMS-02B-UPGRADE' AND warehouse.Name = N'WHMS-02B upgrade sentinel';
'@ 'upgrade-stock-sentinel-check'
    if ($observed -cne '1') { throw 'The reservation migration lost or altered the baseline stock sentinel.' }
    $receipt.checks.upgrade.stockSentinel = 'preserved'
}

function Invoke-InventoryFixture([string]$Source, [string]$Application) {
    $fixtureProject = Join-Path $Source 'tests/inventory-core/Contracts/InventoryContracts.csproj'
    $output = Join-Path $scratch 'fixture'
    $fixture = 'InventoryContracts.dll'
    Push-Location -LiteralPath $Source
    try {
        $null = Invoke-Logged dotnet @('build', $fixtureProject, '--configuration', 'Release',
            '--artifacts-path', (Join-Path $output 'artifacts'), '--output', $output,
            "-p:SmokePublishDirectory=$Application", '--nologo', '--tl:off') 'fixture-build'
    } finally { Pop-Location }

    $destination = Join-Path $Application $fixture
    if (Test-Path -LiteralPath $destination) { throw "$fixture would overwrite a qualified publish file." }
    Copy-Item -LiteralPath (Join-Path $output $fixture) -Destination $destination
    try {
        $receipt.fixtureAssemblySha256 = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
        Invoke-DotnetChild $Application @('exec', '--depsfile', 'MyWHMS.Web.deps.json',
            '--runtimeconfig', 'MyWHMS.Web.runtimeconfig.json', $fixture) @{
            MYWHMS_INVENTORY_SQL = New-TestConnection $freshDb
        } 'fixture'
    } finally { Remove-Item -LiteralPath $destination }
    $receipt.checks.fixture = @{ status = 'passed'; outputLog = 'fixture.stdout.log' }
}

function Invoke-CleanupStep([string]$Name, [scriptblock]$Action) {
    try {
        & $Action
        $receipt.cleanupDetails[$Name] = @{ status = 'passed' }
    } catch {
        $receipt.cleanupDetails[$Name] = @{ status = 'failed'; error = $_.Exception.Message }
    }
}

if ((Test-Path -LiteralPath $report) -and (Get-ChildItem -LiteralPath $report -Force | Select-Object -First 1)) {
    throw 'The inventory report directory must be empty so previous evidence is preserved.'
}
$null = New-Item -ItemType Directory -Path $report -Force
$failure = $null
try {
    $receipt.head = Assert-QualificationHead $repository
    $receipt.inputsMatchHead = $true
    $previous = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
        "$PreviousHead^{commit}") 'previous-head').lines[0]
    if ($previous -ceq $receipt.head) { throw 'The previous publish must precede the qualification HEAD.' }
    $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $previous, $receipt.head) 'previous-ancestor'
    $receipt.previousHead = $previous

    $null = New-Item -ItemType Directory -Path $scratch
    $application = Join-Path $scratch 'candidate'
    $baseline = Join-Path $scratch 'baseline'
    $candidateInput = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
    $baselineInput = (Resolve-Path -LiteralPath $PreviousApplicationDirectory).Path
    $receipt.candidate = Copy-QualifiedPublish $candidateInput $application $receipt.head
    $receipt.baseline = Copy-QualifiedPublish $baselineInput $baseline $previous
    $receipt.candidate.applicationDirectory = $candidateInput
    $receipt.baseline.applicationDirectory = $baselineInput
    $receipt.candidate.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $application 'MyWHMS.Web.dll')).Hash
    $receipt.baseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $baseline 'MyWHMS.Web.dll')).Hash

    $source = Join-Path $scratch 'source'
    Export-QualificationSource $repository $receipt.head $source
    $oracle = Join-Path $source 'tests/inventory-core/Assert-InventorySchema.sql'
    $receipt.oracleSha256 = (Get-FileHash -LiteralPath $oracle).Hash
    if ($withReservations) {
        $reservationOracle = Join-Path $source 'tests/inventory-core/Assert-ReservationSchema.sql'
        $receipt.reservationOracleSha256 = (Get-FileHash -LiteralPath $reservationOracle).Hash
    }
    $receipt.sdk = (Invoke-Logged dotnet @('--version') 'dotnet-version').lines[0]
    $receipt.os = [Runtime.InteropServices.RuntimeInformation]::OSDescription
    $receipt.powerShell = $PSVersionTable.PSVersion.ToString()

    $null = Invoke-Logged SqlLocalDB @('create', $instance) 'localdb-create'
    $registered = $true
    $null = Invoke-Logged SqlLocalDB @('start', $instance) 'localdb-start'
    $started = $true
    $receipt.sqlVersion = Read-Database 'master' "SELECT CONVERT(varchar(40), SERVERPROPERTY('ProductVersion'));" 'sql-version'
    $receipt.sqlEdition = Read-Database 'master' "SELECT CONVERT(varchar(100), SERVERPROPERTY('Edition'));" 'sql-edition'
    if ([version]$receipt.sqlVersion -lt [version]'15.0') { throw 'SQL Server 2019 or greater is required.' }

    Invoke-Migration $baseline $upgradeDb 'baseline'
    $baselineVersions = @(Read-Versions $upgradeDb 'baseline')
    if ($baselineVersions[-1] -cne $baselineMigration -or $migration -cin $baselineVersions) {
        throw "The baseline migration history is outside the $Increment upgrade contract."
    }
    $null = Read-Database $upgradeDb "INSERT INTO dbo.Warehouse (Name, Description) VALUES (N'$Increment upgrade sentinel', N'From the baseline publish');" 'upgrade-sentinel-insert'
    if ($withReservations) {
        Add-UpgradeStockSentinel
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $oracle)) 'baseline-sql'
        $baselineOracle, $baselineLog, $expectedError, $expectedText = $reservationOracle, 'baseline-reservation-sql', 51040, 'The inventory reservation schema is missing.'
    } else {
        $baselineOracle, $baselineLog, $expectedError, $expectedText = $oracle, 'baseline-sql', 51030, 'An inventory core table is missing.'
    }
    $negative = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $baselineOracle)) $baselineLog -AllowFailure
    if ($negative.exit -eq 0 -or ($negative.lines -join "`n") -notmatch "(?s)\b$expectedError\b.*$([regex]::Escape($expectedText))") {
        throw "The previous publish did not fail the $Increment oracle for the expected reason. See $baselineLog.log."
    }
    $receipt.checks.baseline = @{ status = 'passed'; versions = $baselineVersions; oracleExit = $negative.exit; sqlError = $expectedError; sqlLog = "$baselineLog.log" }
    if ($withReservations) { $receipt.checks.baseline.coreSqlLog = 'baseline-sql.log' }

    Invoke-Migration $application $upgradeDb 'upgrade'
    Test-Schema $upgradeDb 'upgrade'
    if ((Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Warehouse WHERE Name = N'$Increment upgrade sentinel' AND Description = N'From the baseline publish';" 'upgrade-sentinel-check') -cne '1') {
        throw 'The candidate upgrade lost or altered the baseline sentinel.'
    }
    $receipt.checks.upgrade.sentinel = 'preserved'
    if ($withReservations) { Test-UpgradeStockSentinel }

    Invoke-Migration $application $freshDb 'fresh'
    Test-Schema $freshDb 'fresh'
    Invoke-InventoryFixture $source $application
    Test-Schema $freshDb 'after-fixture'
    if ([long](Read-Database $freshDb 'SELECT COUNT_BIG(*) FROM dbo.InventoryLedger;' 'repeat-sentinel-count') -lt 1) {
        throw 'The fixture did not leave any posted stock history to verify after migration repeat.'
    }

    $before = @(Read-StockFingerprint 'before-repeat')
    Invoke-Migration $application $freshDb 'repeat'
    Test-Schema $freshDb 'repeat'
    $after = @(Read-StockFingerprint 'after-repeat')
    $fingerprintCount = if ($withReservations) { 7 } else { 3 }
    if ($before.Count -ne $fingerprintCount -or @($before | Where-Object { $_ -cnotmatch '^[A-F0-9]{64}$' }).Count -ne 0) {
        throw 'The expected inventory SHA-256 fingerprints are missing. See the before-repeat fingerprint logs.'
    }
    if (($before -join ',') -cne ($after -join ',')) {
        throw 'Repeating migration changed persisted inventory. See the before-repeat and after-repeat fingerprint logs.'
    }
    $receipt.checks.repeat.stockFingerprints = 'preserved'

    $receipt.inputsMatchHead = $false
    $null = Assert-QualificationHead $repository $receipt.head
    $receipt.inputsMatchHead = $true
    $receipt.status = 'passed'
} catch {
    $failure = $_
    $receipt.error = $_.Exception.Message
} finally {
    if ($registered) {
        if ($started) {
            foreach ($database in $freshDb, $upgradeDb) {
                Invoke-CleanupStep $database {
                    $drop = "IF DB_ID(N'$database') IS NOT NULL BEGIN ALTER DATABASE [$database] SET SINGLE_USER WITH ROLLBACK IMMEDIATE; DROP DATABASE [$database]; END;"
                    $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', 'master', '-Q', $drop)) "cleanup-$database"
                    if ((Read-Database 'master' "SELECT COUNT(*) FROM sys.databases WHERE name = N'$database';" "cleanup-$database-verify") -cne '0') {
                        throw "$database remains in the disposable LocalDB instance."
                    }
                }
            }
        }
        $stop = Invoke-Logged SqlLocalDB @('stop', $instance, '-k') 'cleanup-stop' -AllowFailure
        $delete = Invoke-Logged SqlLocalDB @('delete', $instance) 'cleanup-delete' -AllowFailure
        Invoke-CleanupStep 'instanceRegistration' {
            $instances = (Invoke-Logged SqlLocalDB @('info') 'cleanup-registration').lines | ForEach-Object Trim
            if ($instances -contains $instance) { throw 'The disposable LocalDB instance remains registered.' }
            $localInstances = Join-Path ([Environment]::GetFolderPath('LocalApplicationData')) 'Microsoft/Microsoft SQL Server Local DB/Instances'
            Remove-PracticeDirectory $localInstances $instance
        }
        $receipt.cleanupDetails.instanceRegistration.stopExit = $stop.exit
        $receipt.cleanupDetails.instanceRegistration.deleteExit = $delete.exit
    }
    Invoke-CleanupStep 'scratchDirectory' { Remove-PracticeDirectory $tempRoot $scratchName }
    $cleanupFailures = @($receipt.cleanupDetails.Keys | Where-Object { $receipt.cleanupDetails[$_].status -eq 'failed' })
    $receipt.cleanup = if ($cleanupFailures.Count) { 'failed' } else { 'passed' }
    if ($cleanupFailures.Count) { $receipt.status = 'failed' }
    $receipt | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $receiptPath -Encoding utf8
}

Write-Host "Inventory acceptance evidence: $receiptPath"
if ($failure) { throw $failure }
if ($cleanupFailures.Count) { throw "Inventory cleanup failed: $($cleanupFailures -join ', ')." }
