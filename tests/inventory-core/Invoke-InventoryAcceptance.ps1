#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$ApplicationDirectory,
    [Parameter(Mandatory)][string]$PreviousApplicationDirectory,
    [string]$PreviousHead = 'HEAD^',
    [string]$DocumentBaselineDirectory,
    [string]$DocumentBaselineHead = 'b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0',
    [string]$BindingBaselineDirectory,
    [string]$BindingBaselineHead = '999c322e92d60999ed76a4de28092d4c0266603d',
    [switch]$BaselineOnly,
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('WHMS-02A', 'WHMS-02B', 'WHMS-02C', 'WHMS-02D', 'WHMS-02R')][string]$Increment = 'WHMS-02A'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
if (!$IsWindows) { throw 'Inventory acceptance requires Windows SQL Server Express LocalDB.' }
$Increment = $Increment.ToUpperInvariant()
$withHardening = $Increment -eq 'WHMS-02R'
if ($BaselineOnly -and !$withHardening) { throw 'BaselineOnly is available for WHMS-02R.' }
if (!$BaselineOnly -and !$ApplicationDirectory) { throw 'Provide the qualified candidate publish.' }
if ($withHardening -and !$DocumentBaselineDirectory) { throw 'Provide the qualified WHMS-02D baseline publish.' }
if ($withHardening -and !$BaselineOnly -and !$BindingBaselineDirectory) { throw 'Provide the qualified WHMS-02R 0700 baseline publish.' }

$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/QualificationProvenance.ps1')
. (Join-Path $PSScriptRoot '../foundation/Remove-FoundationPractice.ps1')

$tempRoot = (Resolve-Path -LiteralPath ([IO.Path]::GetTempPath())).Path
$suffix = [guid]::NewGuid().ToString('N')
$scratchName = "$($Increment.ToLowerInvariant())-$suffix"
$scratch = Join-Path $tempRoot $scratchName
# The inherited fixtures allowlist this instance prefix and database name.
$instance = "MyWhms02A_$suffix"
$server = "(localdb)\$instance"
$sqlArgs = @('-S', $server, '-E', '-C', '-I', '-b', '-r1', '-l', '15', '-t', '45')
$freshDb = 'InventoryFresh'
$upgradeDb = 'InventoryUpgrade'
$directUpgradeDb = 'InventoryDirectUpgrade'
$withReservations = $Increment -ne 'WHMS-02A'
$withValuation = $Increment -in 'WHMS-02C', 'WHMS-02D', 'WHMS-02R'
$withDocuments = $Increment -in 'WHMS-02D', 'WHMS-02R'
$baselineMigration, $migration = switch ($Increment) {
    'WHMS-02A' { '20261207020000', '20261207030000' }
    'WHMS-02B' { '20261207030000', '20261207040000' }
    'WHMS-02C' { '20261207040000', '20261207050000' }
    'WHMS-02D' { '20261207050000', '20261207060000' }
    'WHMS-02R' { '20261207050000', '20261207080000' }
}
$fingerprintCount = switch ($Increment) {
    'WHMS-02A' { 3 }
    'WHMS-02B' { 7 }
    'WHMS-02C' { 9 }
    'WHMS-02D' { 11 }
    'WHMS-02R' { 11 }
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
    if ($withValuation) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $valuationOracle)) "$Stage-valuation-sql"
    }
    if ($withDocuments) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $documentOracle)) "$Stage-document-sql"
    }
    if ($withHardening) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $hardeningOracle)) "$Stage-hardening-sql"
    }
    $versions = @(Read-Versions $Database $Stage)
    if (($versions -join ',') -cne (($baselineVersions + $migration) -join ',')) {
        throw "Unexpected migration history at $Stage. See $Stage-versions.log."
    }
    $compatibility = Read-Database $Database 'SELECT compatibility_level FROM sys.databases WHERE database_id = DB_ID();' "$Stage-compatibility"
    if ([int]$compatibility -lt 150) { throw "SQL compatibility level 150 or greater is required at $Stage." }
    $receipt.checks[$Stage] = @{ status = 'passed'; versions = $versions; compatibilityLevel = $compatibility; sqlLog = "$Stage-sql.log" }
    if ($withReservations) { $receipt.checks[$Stage].reservationSqlLog = "$Stage-reservation-sql.log" }
    if ($withValuation) { $receipt.checks[$Stage].valuationSqlLog = "$Stage-valuation-sql.log" }
    if ($withDocuments) { $receipt.checks[$Stage].documentSqlLog = "$Stage-document-sql.log" }
    if ($withHardening) { $receipt.checks[$Stage].hardeningSqlLog = "$Stage-hardening-sql.log" }
}

function Read-StockFingerprint([string]$Stage, [string]$Database = $freshDb, [switch]$LegacyShape) {
    $operationFields = if ($LegacyShape) {
        'OperationId, DocumentType, DocumentId, BusinessDate, PostedAtUtc, CompanySettingsId, BaseCurrency, NegativeAdjustmentReason, DocumentDate, ReversesOperationId, ReversalReason'
    } else { '*' }
    Read-Database $Database @"
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT $operationFields FROM dbo.InventoryOperation
    ORDER BY OperationId FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT * FROM dbo.InventoryLedger
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', (SELECT * FROM dbo.InventoryBalance
    ORDER BY WarehouseId, ProductId FOR JSON PATH, INCLUDE_NULL_VALUES)), 2);
"@ "$Stage-stock-fingerprint"
    if ($withReservations) {
        Read-Database $Database @'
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
    if ($withValuation) {
        Read-Database $Database @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryDeficit
    ORDER BY IssueLedgerId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryValueAdjustment
    ORDER BY ReceiptLedgerId, IssueLedgerId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
'@ "$Stage-valuation-fingerprint"
    }
    if ($withDocuments) {
        Read-Database $Database @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryDocument
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryDocumentLine
    ORDER BY DocumentId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
'@ "$Stage-document-fingerprint"
    }
}

function Assert-StockFingerprint([string[]]$Before, [string[]]$After, [string]$Stage) {
    if ($Before.Count -ne $fingerprintCount -or @($Before | Where-Object { $_ -cnotmatch '^[A-F0-9]{64}$' }).Count -ne 0) {
        throw "The expected inventory SHA-256 fingerprints are missing. See the before-$Stage fingerprint logs."
    }
    if (($Before -join ',') -cne ($After -join ',')) {
        throw "The $Stage changed persisted inventory. See the before-$Stage and after-$Stage fingerprint logs."
    }
}

function Test-DocumentOracleMutations {
    $before = @(Read-StockFingerprint 'before-oracle-mutations')
    $documentQuery = Get-Content -Raw -LiteralPath $documentOracle
    $cases = [ordered]@{
        'signed-movement' = @'
UPDATE l SET QuantityDelta = -QuantityDelta, ValueDelta = -ValueDelta
FROM dbo.InventoryLedger AS l JOIN dbo.InventoryDocument AS d ON d.PostedOperationId = l.OperationId
WHERE d.DocumentType = 'Issue';
'@
        'acquisition-cost' = @'
UPDATE l SET AcquisitionUnitCost = AcquisitionUnitCost + 1
FROM dbo.InventoryLedger AS l JOIN dbo.InventoryDocument AS d ON d.PostedOperationId = l.OperationId
WHERE l.ProductId = (SELECT Id FROM dbo.Product WHERE Number = '02R-HEADER');
'@
    }
    foreach ($name in $cases.Keys) {
        # A transaction in the disposable database isolates the injected corruption, including the trigger state.
        $mutation = @"
SET NOCOUNT ON;
BEGIN TRANSACTION;
DISABLE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger;
$($cases[$name])
IF @@ROWCOUNT = 0 THROW 51079, 'The oracle mutation found no target rows.', 1;
GO
$documentQuery
ROLLBACK TRANSACTION;
"@
        $path = Join-Path $scratch "$name.sql"
        Set-Content -LiteralPath $path -Value $mutation -Encoding utf8
        $result = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $path)) "oracle-mutation-$name" -AllowFailure
        if ($result.exit -eq 0 -or ($result.lines -join "`n") -notmatch '\b51068\b') {
            throw "Document oracle failed to detect $name corruption. See oracle-mutation-$name.log."
        }
    }
    $after = @(Read-StockFingerprint 'after-oracle-mutations')
    Assert-StockFingerprint $before $after 'oracle-mutations'
    $receipt.checks.oracleMutations = @{ status = 'passed'; cases = @($cases.Keys); fingerprints = 'preserved' }
}

function Add-UpgradeStockSentinel([string]$Database = $upgradeDb) {
    $sourceType = if ($withHardening) { 'GoodsReceive' } else { 'UpgradeFixture' }
    $setup = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @WarehouseId int = (SELECT Id FROM dbo.Warehouse WHERE Name = N'$Increment upgrade sentinel');
INSERT dbo.UnitMeasure (Name) VALUES (N'$Increment upgrade unit');
DECLARE @UnitId int = SCOPE_IDENTITY();
INSERT dbo.ProductGroup (Name) VALUES (N'$Increment upgrade group');
DECLARE @GroupId int = SCOPE_IDENTITY();
INSERT dbo.Product (Number, Name, BaseUnitMeasureId, ProductGroupId)
VALUES ('$($Increment)-UPGRADE', N'$Increment upgrade product', @UnitId, @GroupId);
DECLARE @ProductId int = SCOPE_IDENTITY();
DECLARE @OperationId uniqueidentifier = 'c8d0eb06-5541-4a86-a552-a6e5dc3d0002';
"@
    $posting = if ($withDocuments) {
        @"
INSERT dbo.InventoryOperation (OperationId, DocumentType, DocumentId, BusinessDate, DocumentDate, PostedAtUtc, BaseCurrency)
SELECT @OperationId, '$sourceType', 1, '20261207', '20261206', '2026-12-07T01:22:44', BaseCurrency
FROM dbo.CompanySettings WHERE Id = 1;
INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
    QuantityDelta, AcquisitionUnitCost, UnitCost, ValueDelta)
VALUES (@OperationId, 1, @WarehouseId, @ProductId, @UnitId, 5.000001, 2, 2, 10.000002);
INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity,
    InventoryValue, BasisQuantity, BasisValue)
VALUES (@WarehouseId, @ProductId, @UnitId, 5.000001, 10.000002, 5.000001, 10.000002);
"@
    } else {
        @'
INSERT dbo.InventoryOperation (OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency)
SELECT @OperationId, 'UpgradeFixture', 1, '20261207', BaseCurrency FROM dbo.CompanySettings WHERE Id = 1;
INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta)
VALUES (@OperationId, 1, @WarehouseId, @ProductId, @UnitId, 5.000001);
INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity)
VALUES (@WarehouseId, @ProductId, @UnitId, 5.000001);
'@
    }
    $null = Read-Database $Database ($setup, $posting, 'COMMIT TRANSACTION;' -join "`n") "$Database-stock-sentinel-insert"
}

function Add-UpgradeReservationSentinel([string]$Database = $upgradeDb) {
    $null = Read-Database $Database @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @OrderId bigint = 825436281965174077;
INSERT dbo.InventoryReservationOrder (OrderId) VALUES (@OrderId);
INSERT dbo.InventoryReservation (OrderId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, OriginalQuantity, RemainingQuantity)
SELECT @OrderId, 1, balance.WarehouseId, balance.ProductId, balance.BaseUnitMeasureId, 1.000001, 1.000001
FROM dbo.InventoryBalance AS balance
JOIN dbo.Product AS product ON product.Id = balance.ProductId
JOIN dbo.Warehouse AS warehouse ON warehouse.Id = balance.WarehouseId
WHERE product.Number = '$($Increment)-UPGRADE' AND warehouse.Name = N'$Increment upgrade sentinel';
UPDATE balance SET ReservedQuantity = 1.000001
FROM dbo.InventoryBalance AS balance
JOIN dbo.InventoryReservation AS reservation
    ON reservation.WarehouseId = balance.WarehouseId AND reservation.ProductId = balance.ProductId
WHERE reservation.OrderId = @OrderId;
COMMIT TRANSACTION;
"@ "$Database-reservation-sentinel-insert"
}

function Test-UpgradeStockSentinel([string]$Database = $upgradeDb) {
    $expectedReserved = if ($withValuation) { '1.000001' } else { '0' }
    $sourceType = if ($withHardening) { 'GoodsReceive' } else { 'UpgradeFixture' }
    $query = @"
SELECT COUNT(*)
FROM dbo.InventoryOperation AS op
JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = op.OperationId
JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = ledger.WarehouseId AND balance.ProductId = ledger.ProductId
JOIN dbo.Product AS product ON product.Id = ledger.ProductId
JOIN dbo.Warehouse AS warehouse ON warehouse.Id = ledger.WarehouseId
WHERE op.OperationId = 'c8d0eb06-5541-4a86-a552-a6e5dc3d0002'
  AND op.DocumentType = '$sourceType' AND op.DocumentId = 1 AND op.BusinessDate = '20261207'
  AND op.NegativeAdjustmentReason IS NULL
  AND ledger.LineId = 1 AND ledger.QuantityDelta = 5.000001
  AND ledger.ReservationOrderId IS NULL AND ledger.ReservationLineId IS NULL
  AND balance.OnHandQuantity = 5.000001 AND balance.ReservedQuantity = $expectedReserved
  AND product.Number = '$($Increment)-UPGRADE' AND warehouse.Name = N'$Increment upgrade sentinel'
"@
    if ($withValuation) {
        $query += @'

  AND EXISTS (
      SELECT 1
      FROM dbo.InventoryReservation AS reservation
      JOIN dbo.InventoryReservationOrder AS reservationOrder ON reservationOrder.OrderId = reservation.OrderId
      WHERE reservation.OrderId = 825436281965174077 AND reservation.LineId = 1 AND reservationOrder.ReleaseAction IS NULL
        AND reservation.WarehouseId = balance.WarehouseId AND reservation.ProductId = balance.ProductId
        AND reservation.BaseUnitMeasureId = balance.BaseUnitMeasureId
        AND reservation.OriginalQuantity = 1.000001 AND reservation.RemainingQuantity = 1.000001 AND reservation.ReleasedQuantity = 0
  )
'@
    }
    if ($withDocuments) {
        $query += @'

  AND op.DocumentDate = '20261206' AND op.PostedAtUtc = '2026-12-07T01:22:44'
  AND op.ReversesOperationId IS NULL AND op.ReversalReason IS NULL
  AND ledger.AcquisitionUnitCost = 2 AND ledger.UnitCost = 2 AND ledger.ValueDelta = 10.000002
  AND ledger.OriginalLedgerId IS NULL AND ledger.ReversesLedgerId IS NULL
  AND ledger.PriorBasisQuantity IS NULL AND ledger.PriorBasisValue IS NULL
  AND balance.InventoryValue = 10.000002 AND balance.BasisQuantity = 5.000001 AND balance.BasisValue = 10.000002
'@
    } elseif ($withValuation) {
        $query += @'

  AND op.DocumentDate IS NULL
  AND ledger.AcquisitionUnitCost IS NULL AND ledger.OriginalLedgerId IS NULL
  AND ledger.UnitCost IS NULL AND ledger.ValueDelta IS NULL
  AND ledger.PriorBasisQuantity IS NULL AND ledger.PriorBasisValue IS NULL
  AND balance.InventoryValue IS NULL AND balance.BasisQuantity IS NULL AND balance.BasisValue IS NULL
'@
    }
    $observed = Read-Database $Database $query "$Database-stock-sentinel-check"
    if ($observed -cne '1') { throw 'The candidate migration lost or altered the baseline stock sentinel.' }
}

function Invoke-InventoryFixture([string]$Source, [string]$Application, [string]$Mode = '') {
    $fixtureProject = Join-Path $Source 'tests/inventory-core/Contracts/InventoryContracts.csproj'
    $database = switch ($Mode) {
        { $_ -in 'baseline', 'upgrade', 'binding-baseline', 'binding-upgrade' } { $upgradeDb }
        'direct-upgrade' { $directUpgradeDb }
        default { $freshDb }
    }
    $log = if ($database -eq $freshDb) { 'fixture' } else { "fixture-$Mode" }
    $output = Join-Path $scratch $log
    $fixture = 'InventoryContracts.dll'
    Push-Location -LiteralPath $Source
    try {
        $null = Invoke-Logged dotnet @('build', $fixtureProject, '--configuration', 'Release',
            '--artifacts-path', (Join-Path $output 'artifacts'), '--output', $output,
            "-p:SmokePublishDirectory=$Application", '--nologo', '--tl:off') "$log-build"
    } finally { Pop-Location }

    $destination = Join-Path $Application $fixture
    if (Test-Path -LiteralPath $destination) { throw "$fixture would overwrite a qualified publish file." }
    Copy-Item -LiteralPath (Join-Path $output $fixture) -Destination $destination
    try {
        $fixtureHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
        if ($database -eq $freshDb) { $receipt.fixtureAssemblySha256 = $fixtureHash }
        $launchArguments = @('exec', '--depsfile', 'MyWHMS.Web.deps.json', '--runtimeconfig', 'MyWHMS.Web.runtimeconfig.json', $fixture)
        Invoke-DotnetChild $Application $launchArguments @{
            MYWHMS_INVENTORY_SQL = New-TestConnection $database
            MYWHMS_INVENTORY_HARDENING = $Mode
        } $log
        $receipt.checks[$log] = @{ status = 'passed'; outputLog = "$log.stdout.log"; assemblySha256 = $fixtureHash }
        if ($withDocuments -and $database -eq $freshDb) {
            $before = @(Read-StockFingerprint 'before-restart')
            Invoke-DotnetChild $Application $launchArguments @{
                MYWHMS_INVENTORY_SQL = New-TestConnection $freshDb
                MYWHMS_INVENTORY_RESTART = '1'
            } 'fixture-restart'
            $after = @(Read-StockFingerprint 'after-restart')
            Assert-StockFingerprint $before $after 'restart'
            $receipt.checks.restart = @{ status = 'passed'; outputLog = 'fixture-restart.stdout.log'; stockFingerprints = 'preserved' }
        }
    } finally { Remove-Item -LiteralPath $destination }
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
    $baselineInput = (Resolve-Path -LiteralPath $PreviousApplicationDirectory).Path
    if (!$BaselineOnly) {
        $candidateInput = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
        $receipt.candidate = Copy-QualifiedPublish $candidateInput $application $receipt.head
        $receipt.candidate.applicationDirectory = $candidateInput
        $receipt.candidate.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $application 'MyWHMS.Web.dll')).Hash
    }
    $receipt.baseline = Copy-QualifiedPublish $baselineInput $baseline $previous
    $receipt.baseline.applicationDirectory = $baselineInput
    $receipt.baseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $baseline 'MyWHMS.Web.dll')).Hash
    if ($withHardening) {
        $documentBaseline = Join-Path $scratch 'document-baseline'
        $documentHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
            "$DocumentBaselineHead^{commit}") 'document-baseline-head').lines[0]
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $previous, $documentHead) 'baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $documentHead, $receipt.head) 'document-baseline-ancestor'
        $receipt.documentBaseline = Copy-QualifiedPublish (Resolve-Path -LiteralPath $DocumentBaselineDirectory).Path $documentBaseline $documentHead
        $receipt.documentBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $documentBaseline 'MyWHMS.Web.dll')).Hash
        if ($BindingBaselineDirectory) {
            $bindingBaseline = Join-Path $scratch 'binding-baseline'
            $bindingHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
                "$BindingBaselineHead^{commit}") 'binding-baseline-head').lines[0]
            $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $documentHead, $bindingHead) 'binding-baseline-chain'
            $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $bindingHead, $receipt.head) 'binding-baseline-ancestor'
            $receipt.bindingBaseline = Copy-QualifiedPublish (Resolve-Path -LiteralPath $BindingBaselineDirectory).Path $bindingBaseline $bindingHead
            $receipt.bindingBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $bindingBaseline 'MyWHMS.Web.dll')).Hash
        }
    }

    $source = Join-Path $scratch 'source'
    Export-QualificationSource $repository $receipt.head $source
    $oracle = Join-Path $source 'tests/inventory-core/Assert-InventorySchema.sql'
    $receipt.oracleSha256 = (Get-FileHash -LiteralPath $oracle).Hash
    if ($withReservations) {
        $reservationOracle = Join-Path $source 'tests/inventory-core/Assert-ReservationSchema.sql'
        $receipt.reservationOracleSha256 = (Get-FileHash -LiteralPath $reservationOracle).Hash
    }
    if ($withValuation) {
        $valuationOracle = Join-Path $source 'tests/inventory-core/Assert-ValuationSchema.sql'
        $receipt.valuationOracleSha256 = (Get-FileHash -LiteralPath $valuationOracle).Hash
    }
    if ($withDocuments) {
        $documentOracle = Join-Path $source 'tests/inventory-core/Assert-DocumentSchema.sql'
        $receipt.documentOracleSha256 = (Get-FileHash -LiteralPath $documentOracle).Hash
    }
    if ($withHardening) {
        $hardeningOracle = Join-Path $source 'tests/inventory-core/Assert-DocumentHardeningSchema.sql'
        $receipt.hardeningOracleSha256 = (Get-FileHash -LiteralPath $hardeningOracle).Hash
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
    $coreBaselineVersions = $baselineVersions
    if ($baselineVersions[-1] -cne $baselineMigration -or $migration -cin $baselineVersions) {
        throw "The baseline migration history is outside the $Increment upgrade contract."
    }
    $null = Read-Database $upgradeDb "INSERT INTO dbo.Warehouse (Name, Description) VALUES (N'$Increment upgrade sentinel', N'From the baseline publish');" 'upgrade-sentinel-insert'
    if ($withReservations) {
        Add-UpgradeStockSentinel
        if ($withValuation) { Add-UpgradeReservationSentinel }
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $oracle)) 'baseline-sql'
    }
    if ($withValuation) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $reservationOracle)) 'baseline-reservation-sql'
    }
    if ($withDocuments) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $valuationOracle)) 'baseline-valuation-sql'
        $baselineOracle, $baselineLog, $expectedError, $expectedText = $documentOracle, 'baseline-document-sql', 51060, 'The inventory document schema is missing.'
    } elseif ($withValuation) {
        $baselineOracle, $baselineLog, $expectedError, $expectedText = $valuationOracle, 'baseline-valuation-sql', 51050, 'The inventory valuation schema is missing.'
    } elseif ($withReservations) {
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
    if ($withValuation) { $receipt.checks.baseline.reservationSqlLog = 'baseline-reservation-sql.log' }
    if ($withDocuments) { $receipt.checks.baseline.valuationSqlLog = 'baseline-valuation-sql.log' }

    if ($withHardening) {
        Invoke-Migration $documentBaseline $upgradeDb 'baseline-document'
        $documentVersions = @(Read-Versions $upgradeDb 'baseline-document')
        if (($documentVersions -join ',') -cne (($baselineVersions + '20261207060000') -join ',')) {
            throw 'The WHMS-02D publish did not apply exactly the document migration.'
        }
        $baselineVersions = $documentVersions
        Invoke-InventoryFixture $source $documentBaseline 'baseline'
        if ($bindingBaseline) {
            $beforeNamespaceUpgrade = @(Read-StockFingerprint 'before-namespace-upgrade' $upgradeDb -LegacyShape)
            Invoke-Migration $bindingBaseline $upgradeDb 'baseline-binding'
            $bindingVersions = @(Read-Versions $upgradeDb 'baseline-binding')
            if (($bindingVersions -join ',') -cne (($baselineVersions + '20261207070000') -join ',')) {
                throw 'The WHMS-02R baseline publish did not apply exactly the inventory hardening migration.'
            }
            $baselineVersions = $bindingVersions
            $afterNamespaceUpgrade = @(Read-StockFingerprint 'after-namespace-upgrade' $upgradeDb -LegacyShape)
            Assert-StockFingerprint $beforeNamespaceUpgrade $afterNamespaceUpgrade 'namespace-upgrade'
            $receipt.checks.namespaceUpgrade = @{ status = 'passed'; versions = $bindingVersions; stockFingerprints = 'preserved on pre-migration columns' }
            Invoke-InventoryFixture $source $bindingBaseline 'binding-baseline'
        }
        if ($BaselineOnly) {
            $null = Assert-QualificationHead $repository $receipt.head
            $receipt.status = 'baseline-counterexamples-verified'
            Write-Host "Inventory baseline evidence: $receiptPath"
            return
        }
        $beforeUpgrade = @(Read-StockFingerprint 'before-upgrade' $upgradeDb)
    }
    Invoke-Migration $application $upgradeDb 'upgrade'
    Test-Schema $upgradeDb 'upgrade'
    if ((Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Warehouse WHERE Name = N'$Increment upgrade sentinel' AND Description = N'From the baseline publish';" 'upgrade-sentinel-check') -cne '1') {
        throw 'The candidate upgrade lost or altered the baseline sentinel.'
    }
    $receipt.checks.upgrade.sentinel = 'preserved'
    if ($withReservations) {
        Test-UpgradeStockSentinel
        $receipt.checks.upgrade.stockSentinel = 'preserved'
        if ($withValuation) { $receipt.checks.upgrade.legacyValuation = if ($withDocuments) { 'preserved' } else { 'unvalued' } }
    }
    if ($withHardening) {
        $afterUpgrade = @(Read-StockFingerprint 'after-upgrade' $upgradeDb)
        Assert-StockFingerprint $beforeUpgrade $afterUpgrade 'upgrade'
        $receipt.checks.upgrade.stockFingerprints = 'preserved'
        Invoke-InventoryFixture $source $application 'binding-upgrade'
        $afterBindingReplay = @(Read-StockFingerprint 'after-binding-replay' $upgradeDb)
        Assert-StockFingerprint $afterUpgrade $afterBindingReplay 'binding-replay'
        $receipt.checks['fixture-binding-upgrade'].stockFingerprints = 'preserved'
        Invoke-InventoryFixture $source $application 'upgrade'
        Test-Schema $upgradeDb 'after-upgrade-fixture'

        Invoke-Migration $baseline $directUpgradeDb 'direct-baseline'
        $directVersions = @(Read-Versions $directUpgradeDb 'direct-baseline')
        if (($directVersions -join ',') -cne ($coreBaselineVersions -join ',')) {
            throw 'The direct upgrade did not start from the WHMS-02C baseline.'
        }
        $null = Read-Database $directUpgradeDb "INSERT dbo.Warehouse (Name, Description) VALUES (N'$Increment upgrade sentinel', N'From the baseline publish');" 'direct-sentinel-insert'
        Add-UpgradeStockSentinel $directUpgradeDb
        Add-UpgradeReservationSentinel $directUpgradeDb
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $directUpgradeDb, '-i', $valuationOracle)) 'direct-baseline-valuation-sql'
        Invoke-Migration $application $directUpgradeDb 'direct-upgrade'
        Invoke-InventoryFixture $source $application 'direct-upgrade'
        Test-UpgradeStockSentinel $directUpgradeDb
        Test-Schema $directUpgradeDb 'after-direct-upgrade'
        $receipt.checks['after-direct-upgrade'].stockSentinel = 'preserved'
    }

    Invoke-Migration $application $freshDb 'fresh'
    Test-Schema $freshDb 'fresh'
    Invoke-InventoryFixture $source $application $(if ($withHardening) { 'fresh' } else { '' })
    Test-Schema $freshDb 'after-fixture'
    if ($withHardening) { Test-DocumentOracleMutations }
    if ([long](Read-Database $freshDb 'SELECT COUNT_BIG(*) FROM dbo.InventoryLedger;' 'repeat-sentinel-count') -lt 1) {
        throw 'The fixture did not leave any posted stock history to verify after migration repeat.'
    }
    if ($withValuation) {
        $valuationsExist = Read-Database $freshDb @'
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE ValueDelta IS NOT NULL)
    AND EXISTS (SELECT 1 FROM dbo.InventoryDeficit)
    AND EXISTS (SELECT 1 FROM dbo.InventoryValueAdjustment) THEN 1 ELSE 0 END;
'@ 'repeat-valuation-sentinel-count'
        if ($valuationsExist -cne '1') {
            throw 'The fixture did not leave valued stock, a deficit layer and a value adjustment for migration repeat.'
        }
    }
    if ($withDocuments) {
        $reversedDocumentExists = Read-Database $freshDb @'
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.InventoryDocument WHERE State = 5 AND ReversalOperationId IS NOT NULL)
    AND EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE ReversesLedgerId IS NOT NULL) THEN 1 ELSE 0 END;
'@ 'repeat-document-sentinel-count'
        if ($reversedDocumentExists -cne '1') {
            throw 'The fixture did not leave a reversed document and linked compensation for migration repeat.'
        }
    }

    $before = @(Read-StockFingerprint 'before-repeat')
    Invoke-Migration $application $freshDb 'repeat'
    Test-Schema $freshDb 'repeat'
    $after = @(Read-StockFingerprint 'after-repeat')
    Assert-StockFingerprint $before $after 'repeat'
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
            $databases = @($freshDb, $upgradeDb)
            if ($withHardening -and !$BaselineOnly) { $databases += $directUpgradeDb }
            foreach ($database in $databases) {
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
    if ($BaselineOnly -and !$failure -and $cleanupFailures.Count) {
        throw "Inventory cleanup failed: $($cleanupFailures -join ', ')."
    }
}

Write-Host "Inventory acceptance evidence: $receiptPath"
if ($failure) { throw $failure }
if ($cleanupFailures.Count) { throw "Inventory cleanup failed: $($cleanupFailures -join ', ')." }
