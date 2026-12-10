#Requires -Version 7.0
[CmdletBinding()]
param(
    [string]$ApplicationDirectory,
    [string]$PreviousApplicationDirectory,
    [string]$PreviousHead = 'HEAD^',
    [string]$DocumentBaselineDirectory,
    [string]$DocumentBaselineHead = 'b754950d4d03dec69b7fc19fc64f0a5d6ef77fe0',
    [string]$BindingBaselineDirectory,
    [string]$BindingBaselineHead = '999c322e92d60999ed76a4de28092d4c0266603d',
    [string]$PurchasingBaselineDirectory,
    [string]$PurchasingBaselineHead = '3ff2d936a36dd2f2fae10a46e6164bc488be6950',
    [string]$SalesBaselineDirectory,
    [string]$SalesBaselineHead = '1e4f9807ca9256ac0cd880da4e2c8a8a7790fc43',
    [string]$CommercialBaselineDirectory,
    [string]$TransferBaselineDirectory,
    [string]$AdjustmentBaselineDirectory,
    [string]$CountBaselineDirectory,
    [string]$WarehouseBaselineDirectory,
    [string]$ReturnBaselineDirectory,
    [string]$ReturnHistoryBaselineDirectory,
    [string]$CollaborationBaselineDirectory,
    [switch]$BaselineOnly,
    [switch]$TerminalGuardBaseline,
    [switch]$UpgradeSealBaseline,
    [System.Collections.IDictionary]$ExpectedBuildContexts = @{},
    [Parameter(Mandatory)][string]$ReportDirectory,
    [ValidateSet('WHMS-02A', 'WHMS-02B', 'WHMS-02C', 'WHMS-02D', 'WHMS-02R', 'WHMS-03A', 'WHMS-03B', 'WHMS-03R', 'WHMS-04A', 'WHMS-04B', 'WHMS-04C', 'WHMS-04R', 'WHMS-05A', 'WHMS-05R', 'WHMS-06A')][string]$Increment = 'WHMS-02A',
    [ValidateSet('full', 'current-business')][string]$Scope = 'full'
)

$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
$repository = (Resolve-Path -LiteralPath (Join-Path $PSScriptRoot '../..')).Path
. (Join-Path $repository 'scripts/build/CurrentBusinessContract.ps1')
$Scope = $Scope.ToLowerInvariant()
$currentBusiness = $Scope -ceq 'current-business'
if ($currentBusiness) { Assert-CurrentBusinessOptions inventory $PSBoundParameters }
if (!$IsWindows) { throw 'Inventory acceptance requires Windows SQL Server Express LocalDB.' }
$Increment = $Increment.ToUpperInvariant()
$withGolden = $Increment -eq 'WHMS-06A'
$withCollaboration = $Increment -eq 'WHMS-05R' -or $withGolden
$withReturns = $Increment -eq 'WHMS-05A' -or $withCollaboration
$withWarehouseHardening = $Increment -eq 'WHMS-04R' -or $withReturns
$withCount = $Increment -eq 'WHMS-04C' -or $withWarehouseHardening
$withAdjustment = $Increment -eq 'WHMS-04B' -or $withCount
$withTransfer = $Increment -eq 'WHMS-04A' -or $withAdjustment
$withCommercialHardening = $Increment -eq 'WHMS-03R' -or $withTransfer
$withSales = $Increment -eq 'WHMS-03B' -or $withCommercialHardening
$withPurchasing = $Increment -eq 'WHMS-03A' -or $withSales
$withHardening = $Increment -eq 'WHMS-02R' -or $withPurchasing
if ($BaselineOnly -and $Increment -ne 'WHMS-02R') { throw 'BaselineOnly is available for WHMS-02R.' }
if (!$BaselineOnly -and !$TerminalGuardBaseline -and !$ApplicationDirectory) { throw 'Provide the qualified candidate publish.' }
if (!$currentBusiness) {
if (!$PreviousApplicationDirectory) { throw 'Provide the qualified previous baseline publish.' }
if ($withHardening -and !$DocumentBaselineDirectory) { throw 'Provide the qualified WHMS-02D baseline publish.' }
if ($withHardening -and !$BaselineOnly -and !$BindingBaselineDirectory) { throw 'Provide the qualified WHMS-02R 0700 baseline publish.' }
if ($withPurchasing -and !$PurchasingBaselineDirectory) { throw 'Provide the qualified WHMS-02R 0800 baseline publish.' }
if ($withSales -and !$SalesBaselineDirectory) { throw 'Provide the qualified WHMS-03A baseline publish.' }
if ($withCommercialHardening -and !$CommercialBaselineDirectory) { throw 'Provide the reviewed WHMS-03B baseline publish.' }
if ($withTransfer -and !$TransferBaselineDirectory) { throw 'Provide the qualified WHMS-03R baseline publish.' }
if ($withAdjustment -and !$AdjustmentBaselineDirectory) { throw 'Provide the qualified WHMS-04A baseline publish.' }
if ($withCount -and !$CountBaselineDirectory) { throw 'Provide the qualified WHMS-04B baseline publish.' }
if ($withWarehouseHardening -and !$WarehouseBaselineDirectory) { throw 'Provide the qualified WHMS-04C reviewed baseline publish.' }
if ($withReturns -and !$ReturnBaselineDirectory) { throw 'Provide the qualified WHMS-04R closed baseline publish.' }
if ($withCollaboration -and !$ReturnHistoryBaselineDirectory) { throw 'Provide the qualified WHMS-05B baseline publish.' }
if ($withCollaboration -and !$CollaborationBaselineDirectory) { throw 'Provide the qualified WHMS-05C baseline publish.' }
}
if ($UpgradeSealBaseline -and ($TerminalGuardBaseline -or $BaselineOnly -or $Increment -ne 'WHMS-02A')) {
    throw 'Use UpgradeSealBaseline as a standalone probe with the 1100 publish and the reviewed candidate.'
}
$commercialBaselineHead = 'f64f199ec3286f21bceede72b3b7b4a09c039ee7'
$transferBaselineHead = '713290100ca9c558908f69cac315bebc49fa90c2'
$adjustmentBaselineHead = 'e49719d5f5b4e67fb72d3b3df1ab4618545b1b1a'
$countBaselineHead = '9565e97e7c99f4890f5e4e73194cf42d06770ee0'
$warehouseBaselineHead = '9a25af1ee5513d07414bb5245d186e03b2462e95'
$returnBaselineHead = '61dc492ca130965227488af281c6c2f890c43ba7'
$returnHistoryBaselineHead = 'e4853082c30ae82293109528b882a7d6b2413c4a'
$collaborationBaselineHead = '4785f8ca2d2fb6867b29680bb3688e3b7273b831'

. (Join-Path $repository 'scripts/build/AcceptancePublish.ps1')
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
$collaborationUpgradeDb = 'InventoryCollaborationUpgrade'
$withReservations = $Increment -ne 'WHMS-02A'
$withValuation = $Increment -in 'WHMS-02C', 'WHMS-02D' -or $withHardening
$withDocuments = $Increment -eq 'WHMS-02D' -or $withHardening
$sentinelIncrement = if ($withPurchasing) { 'WHMS-02R' } else { $Increment }
$baselineMigration, $migration = switch ($Increment) {
    'WHMS-02A' { '20261207020000', '20261207030000' }
    'WHMS-02B' { '20261207030000', '20261207040000' }
    'WHMS-02C' { '20261207040000', '20261207050000' }
    'WHMS-02D' { '20261207050000', '20261207060000' }
    'WHMS-02R' { '20261207050000', '20261207080000' }
    'WHMS-03A' { '20261207050000', '20261207100000' }
    'WHMS-03B' { '20261207050000', '20261207110000' }
    'WHMS-03R' { '20261207050000', '20261207120000' }
    'WHMS-04A' { '20261207050000', '20261207140000' }
    'WHMS-04B' { '20261207050000', '20261207160000' }
    'WHMS-04C' { '20261207050000', '20261207180000' }
    'WHMS-04R' { '20261207050000', '20261207190000' }
    'WHMS-05A' { '20261207050000', '20261207200000' }
    'WHMS-05R' { '20261207050000', '20261207220000' }
    'WHMS-06A' { '20261207050000', '20261207230000' }
}
$candidateMigrations = if ($withGolden) { '20261207200000', '20261207210000', '20261207220000', $migration }
    elseif ($withCollaboration) { '20261207200000', '20261207210000', $migration }
    elseif ($withWarehouseHardening) { $migration }
    elseif ($withCount) { '20261207170000', $migration }
    elseif ($withAdjustment) { '20261207150000', $migration }
    elseif ($withTransfer) { '20261207130000', $migration }
    elseif ($withPurchasing -and !$withSales) { '20261207090000', $migration } else { $migration }
$fingerprintCount = switch ($Increment) {
    'WHMS-02A' { 3 }
    'WHMS-02B' { 7 }
    'WHMS-02C' { 9 }
    'WHMS-02D' { 11 }
    'WHMS-02R' { 11 }
    'WHMS-03A' { 11 }
    'WHMS-03B' { 11 }
    'WHMS-03R' { 11 }
    'WHMS-04A' { 11 }
    'WHMS-04B' { 11 }
    'WHMS-04C' { 11 }
    'WHMS-04R' { 11 }
    'WHMS-05A' { 11 }
    { $_ -in 'WHMS-05R', 'WHMS-06A' } { 11 }
}
$latestWarehouseFacts = if (!$withWarehouseHardening) { 0 } else { 1800 }
$returnHistoryFacts = if ($withCollaboration) { 2200 } else { 2000 }
$report = [IO.Path]::GetFullPath($ReportDirectory)
$receiptPath = Join-Path $report 'inventory-acceptance.json'
$registered = $false
$started = $false
$receipt = [ordered]@{
    status = 'failed'
    scope = $Scope
    historicalUpgrade = if ($currentBusiness) { 'NOT_EXECUTED' } else { 'INCLUDED' }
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

function Test-Schema([string]$Database, [string]$Stage, [string[]]$ExpectedVersions = $(
    if ($currentBusiness) { (Get-CurrentBusinessContract inventory).versions } else { $baselineVersions + $candidateMigrations })) {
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
    if ($withPurchasing) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $purchasingOracle)) "$Stage-purchasing-sql"
    }
    if ($withSales) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $salesOracle)) "$Stage-sales-sql"
    }
    if ($withTransfer) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $transferOracle)) "$Stage-transfer-sql"
    }
    if ($withAdjustment) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $adjustmentOracle)) "$Stage-adjustment-sql"
    }
    if ($withCount) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $countOracle)) "$Stage-count-sql"
    }
    if ($withWarehouseHardening) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-Q', @'
IF NOT EXISTS (SELECT 1 FROM sys.triggers WHERE object_id = OBJECT_ID('dbo.TR_StockCount_PostingWatermark', 'TR')
    AND parent_id = OBJECT_ID('dbo.StockCount', 'U') AND is_disabled = 0)
    THROW 51978, 'Missing enabled WHMS-04R stock count posting watermark guard.', 1;
IF (SELECT COUNT(*) FROM dbo.NumberSequence
    WHERE SequenceKey IN ('WarehouseTransfer', 'PositiveAdjustment', 'NegativeAdjustment', 'Scrapping', 'StockCount')) <> 5
    THROW 51978, 'Missing historical WHMS-04 number sequence entries.', 1;
PRINT '04R-SCHEMA PASS: enabled count watermark trigger';
'@)) "$Stage-warehouse-hardening-sql"
    }
    if ($withReturns) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $returnOracle)) "$Stage-returns-sql"
    }
    if ($withCollaboration) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $attachmentOracle)) "$Stage-attachment-sql"
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $Database, '-i', $todoOracle)) "$Stage-todo-sql"
    }
    $versions = @(Read-Versions $Database $Stage)
    if (($versions -join ',') -cne ($ExpectedVersions -join ',')) {
        throw "Unexpected migration history at $Stage. See $Stage-versions.log."
    }
    $compatibility = Read-Database $Database 'SELECT compatibility_level FROM sys.databases WHERE database_id = DB_ID();' "$Stage-compatibility"
    if ([int]$compatibility -lt 150) { throw "SQL compatibility level 150 or greater is required at $Stage." }
    $receipt.checks[$Stage] = @{ status = 'passed'; versions = $versions; compatibilityLevel = $compatibility; sqlLog = "$Stage-sql.log" }
    if ($withReservations) { $receipt.checks[$Stage].reservationSqlLog = "$Stage-reservation-sql.log" }
    if ($withValuation) { $receipt.checks[$Stage].valuationSqlLog = "$Stage-valuation-sql.log" }
    if ($withDocuments) { $receipt.checks[$Stage].documentSqlLog = "$Stage-document-sql.log" }
    if ($withHardening) { $receipt.checks[$Stage].hardeningSqlLog = "$Stage-hardening-sql.log" }
    if ($withPurchasing) { $receipt.checks[$Stage].purchasingSqlLog = "$Stage-purchasing-sql.log" }
    if ($withSales) { $receipt.checks[$Stage].salesSqlLog = "$Stage-sales-sql.log" }
    if ($withTransfer) { $receipt.checks[$Stage].transferSqlLog = "$Stage-transfer-sql.log" }
    if ($withAdjustment) { $receipt.checks[$Stage].adjustmentSqlLog = "$Stage-adjustment-sql.log" }
    if ($withCount) { $receipt.checks[$Stage].countSqlLog = "$Stage-count-sql.log" }
    if ($withReturns) { $receipt.checks[$Stage].returnSqlLog = "$Stage-returns-sql.log" }
    if ($withCollaboration) {
        $receipt.checks[$Stage].attachmentSqlLog = "$Stage-attachment-sql.log"
        $receipt.checks[$Stage].todoSqlLog = "$Stage-todo-sql.log"
    }
}

function Get-WarehouseFingerprintGroups([int]$Version) {
    $groups = [ordered]@{}
    if ($Version -ge 1400) {
        $groups.WarehouseTransfer = 'dbo.WarehouseTransfer ORDER BY Id'
        $groups.WarehouseTransferCommand = 'dbo.WarehouseTransferCommand ORDER BY OperationId'
        $groups['NumberSequence.WarehouseTransfer'] = "dbo.NumberSequence WHERE SequenceKey = 'WarehouseTransfer' ORDER BY Id"
    }
    if ($Version -ge 1600) {
        $groups.StockAdjustment = 'dbo.StockAdjustment ORDER BY DocumentId'
        $groups.StockAdjustmentAudit = 'dbo.StockAdjustmentAudit ORDER BY DocumentId, Revision'
        $groups['NumberSequence.StockAdjustment'] = "dbo.NumberSequence WHERE SequenceKey IN ('PositiveAdjustment', 'NegativeAdjustment', 'Scrapping') ORDER BY Id"
    }
    if ($Version -ge 1800) {
        $groups.StockCount = 'dbo.StockCount ORDER BY Id'
        $groups.StockCountLine = 'dbo.StockCountLine ORDER BY CountId, LineId'
        $groups.StockCountAudit = 'dbo.StockCountAudit ORDER BY CountId, Revision'
        $groups.InventoryDocumentCountVariance = 'dbo.InventoryDocumentCountVariance ORDER BY DocumentId, LineId'
        $groups['NumberSequence.StockCount'] = "dbo.NumberSequence WHERE SequenceKey = 'StockCount' ORDER BY Id"
    }
    if ($Version -ge 2000) {
        $groups.CommercialReturn = 'dbo.CommercialReturn ORDER BY DocumentId'
        $groups['NumberSequence.CommercialReturn'] = "dbo.NumberSequence WHERE SequenceKey = 'CommercialReturn' ORDER BY Id"
    }
    if ($Version -ge 2200) {
        $groups.UserWarehouseGrant = 'dbo.UserWarehouseGrant ORDER BY Id'
        $groups.WarehouseAttachment = 'dbo.WarehouseAttachment ORDER BY Id'
        $groups.PersonalTodo = 'dbo.PersonalTodo ORDER BY Id'
        $groups.PersonalTodoItem = 'dbo.PersonalTodoItem ORDER BY TodoId, Position'
    }
    return $groups
}

function Read-StockFingerprint([string]$Stage, [string]$Database = $freshDb, [switch]$LegacyShape,
    [switch]$BeforeReceiptAmounts, [switch]$IncludePurchasing, [switch]$IncludeSales,
    [int]$WarehouseVersion = $(if ($Database -eq $freshDb) { $latestWarehouseFacts } else { 0 })) {
    $operationFields = if ($LegacyShape) {
        'OperationId, DocumentType, DocumentId, BusinessDate, PostedAtUtc, CompanySettingsId, BaseCurrency, NegativeAdjustmentReason, DocumentDate, ReversesOperationId, ReversalReason'
    } else { '*' }
    Read-Database $Database @"
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT $operationFields FROM dbo.InventoryOperation
    ORDER BY OperationId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryLedger
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryBalance
    ORDER BY WarehouseId, ProductId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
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
        $documentFields = if ($BeforeReceiptAmounts) {
            'Id, DocumentType, DocumentDate, State, Revision, DependsOnDocumentId, NegativeAdjustmentReason, ConfirmedCurrency, PostedOperationId, ReversalOperationId'
        } else { '*' }
        Read-Database $Database @"
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT $documentFields FROM dbo.InventoryDocument
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryDocumentLine
    ORDER BY DocumentId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
"@ "$Stage-document-fingerprint"
    }
    if ($IncludePurchasing) {
        Read-Database $Database @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.InventoryDocumentReceiptAmount
    ORDER BY DocumentId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.PurchaseOrder
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.PurchaseOrderLine
    ORDER BY PurchaseOrderId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.PurchaseReceipt
    ORDER BY DocumentId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.PurchaseReceiptLine
    ORDER BY DocumentId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.NumberSequence
    WHERE SequenceKey IN ('PurchaseOrder', 'PurchaseReceipt') ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
'@ "$Stage-purchasing-fingerprint"
    }
    if ($IncludeSales) {
        Read-Database $Database @'
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.SalesOrder
    ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.SalesOrderLine
    ORDER BY SalesOrderId, LineId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.SalesDelivery
    ORDER BY DocumentId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.SalesReservationClaim
    ORDER BY ReservationOrderId FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM dbo.NumberSequence
    WHERE SequenceKey IN ('SalesOrder', 'SalesDelivery') ORDER BY Id FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
SELECT CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT CONVERT(bigint, current_value) AS CurrentValue,
    CONVERT(bigint, last_used_value) AS LastUsedValue FROM sys.sequences WHERE object_id = OBJECT_ID('dbo.SalesReservationOrderKey')
    FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);
'@ "$Stage-sales-fingerprint"
    }
    $groups = Get-WarehouseFingerprintGroups $WarehouseVersion
    if ($groups.Count) {
        $queries = foreach ($name in $groups.Keys) {
            "SELECT '$name=' + CONVERT(char(64), HASHBYTES('SHA2_256', COALESCE((SELECT * FROM $($groups[$name]) FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2);"
        }
        Read-Database $Database ($queries -join "`n") "$Stage-warehouse-fingerprint"
    }
}

function Assert-StockFingerprint([string[]]$Before, [string[]]$After, [string]$Stage, [switch]$IncludePurchasing, [switch]$IncludeSales,
    [int]$WarehouseVersion = 0) {
    $expectedCount = $fingerprintCount + $(if ($IncludePurchasing) { 6 } else { 0 })
    if ($IncludeSales) { $expectedCount += 6 }
    $groups = Get-WarehouseFingerprintGroups $WarehouseVersion
    $patterns = @(@('^[A-F0-9]{64}$') * $expectedCount) + @(foreach ($name in $groups.Keys) { '^' + [regex]::Escape($name) + '=[A-F0-9]{64}$' })
    foreach ($snapshot in @(@{ name = 'before'; data = $Before }, @{ name = 'after'; data = $After })) {
        if ($snapshot.data.Count -ne $patterns.Count) { throw "Missing $($snapshot.name) fingerprints at $Stage." }
        for ($index = 0; $index -lt $patterns.Count; $index++) {
            if ($snapshot.data[$index] -cnotmatch $patterns[$index]) {
                throw "Missing or malformed $($snapshot.name) fingerprint at $Stage. Expected $($patterns[$index])."
            }
        }
    }
    if (($Before -join ',') -cne ($After -join ',')) {
        throw "The $Stage changed persisted inventory. See the before-$Stage and after-$Stage fingerprint logs."
    }
}

function Test-DocumentOracleMutations {
    $before = @(Read-StockFingerprint 'before-oracle-mutations' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales)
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
    $after = @(Read-StockFingerprint 'after-oracle-mutations' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales)
    Assert-StockFingerprint $before $after 'oracle-mutations' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales -WarehouseVersion $latestWarehouseFacts
    $receipt.checks.oracleMutations = @{ status = 'passed'; cases = @($cases.Keys); fingerprints = 'preserved' }
}

function Test-CommercialOracleMutations([string]$Area, [string]$InputStem, [string]$OraclePath, [System.Collections.IDictionary]$Cases,
    [string]$SharedProbe, [int]$WarehouseVersion = $latestWarehouseFacts) {
    $before = @(Read-StockFingerprint "before-$Area-mutations" -IncludePurchasing -IncludeSales:$withSales -WarehouseVersion $WarehouseVersion)
    $query = Get-Content -Raw -LiteralPath $OraclePath
    $results = [ordered]@{}
    foreach ($name in $cases.Keys) {
        $probe = Join-Path $source "tests/inventory-core/Mutate-${InputStem}Oracle$(if ($SharedProbe) { $SharedProbe } else { $name }).sql"
        $path = Join-Path $scratch "$Area-$name.sql"
        $mutation = Get-Content -Raw -LiteralPath $probe
        $script = @"
SET NOCOUNT ON;
BEGIN TRANSACTION;
$mutation
GO
$query
ROLLBACK TRANSACTION;
"@
        Set-Content -LiteralPath $path -Value $script -Encoding utf8
        $log = "$Area-mutation-$($name.ToLowerInvariant())"
        $result = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-v', "ProbeCase=$name", '-i', $path)) $log -AllowFailure
        $expectedError = $cases[$name]
        if ($result.exit -eq 0 -or ($result.lines -join "`n") -notmatch "\b$expectedError\b") {
            throw "$Area oracle failed to detect $name corruption. See $log.log."
        }
        $results[$name] = @{ sqlError = $expectedError; log = "$log.log"; sourceSha256 = (Get-FileHash -LiteralPath $probe).Hash }
    }
    $after = @(Read-StockFingerprint "after-$Area-mutations" -IncludePurchasing -IncludeSales:$withSales -WarehouseVersion $WarehouseVersion)
    Assert-StockFingerprint $before $after "$Area-mutations" -IncludePurchasing -IncludeSales:$withSales -WarehouseVersion $WarehouseVersion
    $receipt.checks["${Area}OracleMutations"] = @{ status = 'passed'; cases = $results; fingerprints = 'preserved' }
}

function Add-UpgradeStockSentinel([string]$Database = $upgradeDb) {
    $sourceType = if ($withHardening) { 'GoodsReceive' } else { 'UpgradeFixture' }
    $setup = @"
SET XACT_ABORT ON;
BEGIN TRANSACTION;
DECLARE @WarehouseId int = (SELECT Id FROM dbo.Warehouse WHERE Name = N'$sentinelIncrement upgrade sentinel');
INSERT dbo.UnitMeasure (Name) VALUES (N'$sentinelIncrement upgrade unit');
DECLARE @UnitId int = SCOPE_IDENTITY();
INSERT dbo.ProductGroup (Name) VALUES (N'$sentinelIncrement upgrade group');
DECLARE @GroupId int = SCOPE_IDENTITY();
INSERT dbo.Product (Number, Name, BaseUnitMeasureId, ProductGroupId)
VALUES ('$sentinelIncrement-UPGRADE', N'$sentinelIncrement upgrade product', @UnitId, @GroupId);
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
WHERE product.Number = '$sentinelIncrement-UPGRADE' AND warehouse.Name = N'$sentinelIncrement upgrade sentinel';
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
  AND product.Number = '$sentinelIncrement-UPGRADE' AND warehouse.Name = N'$sentinelIncrement upgrade sentinel'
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

function Invoke-InventoryFixture([string]$Source, [string]$Application, [string]$Mode = '',
    [switch]$LegacyApplication, [switch]$BeforeSalesApplication, [string]$LogName) {
    $fixtureProject = Join-Path $Source 'tests/inventory-core/Contracts/InventoryContracts.csproj'
    $database = switch ($Mode) {
        { $_ -in 'baseline', 'upgrade', 'binding-baseline', 'binding-upgrade', 'purchasing-upgrade-baseline', 'terminal-guard-upgrade', 'transfer-upgrade', 'transfer-upgrade-replay', 'adjustment-upgrade', 'count-upgrade', 'count-upgrade-replay', 'returns-upgrade', 'returns-upgrade-replay' } { $upgradeDb }
        'direct-upgrade' { $directUpgradeDb }
        { $_ -in 'returns-05c', 'returns-05c-replay' } { $collaborationUpgradeDb }
        default { $freshDb }
    }
    $log = if ($LogName) { $LogName } elseif ($database -eq $freshDb) { 'fixture' } else { "fixture-$Mode" }
    $output = Join-Path $scratch $log
    $fixture = 'InventoryContracts.dll'
    Push-Location -LiteralPath $Source
    try {
        $buildArgs = @('build', $fixtureProject, '--configuration', 'Release',
            '--artifacts-path', (Join-Path $output 'artifacts'), '--output', $output,
            "-p:SmokePublishDirectory=$Application", '--nologo', '--tl:off')
        if ($LegacyApplication) { $buildArgs += '-p:IncludePurchasingContracts=false' }
        if ($LegacyApplication -or $BeforeSalesApplication) { $buildArgs += '-p:IncludeSalesContracts=false' }
        if ($withTransfer -and $Mode -in 'fresh', 'transfer-upgrade', 'transfer-upgrade-replay') { $buildArgs += '-p:IncludeTransferContracts=true' }
        if ($withAdjustment -and $Mode -in 'fresh', 'adjustment-upgrade') { $buildArgs += '-p:IncludeAdjustmentContracts=true' }
        if ($withCount -and $Mode -in 'fresh', 'count-upgrade', 'count-upgrade-replay', 'count-hardening') { $buildArgs += '-p:IncludeCountContracts=true' }
        if ($withReturns -and $Mode -like 'returns*') { $buildArgs += '-p:IncludeCommercialReturnContracts=true' }
        if ($withGolden -and $Mode -in 'golden', 'golden-replay') { $buildArgs += '-p:IncludeGoldenBusinessContracts=true' }
        $null = Invoke-Logged dotnet $buildArgs "$log-build"
    } finally { Pop-Location }

    $destination = Join-Path $Application $fixture
    if (Test-Path -LiteralPath $destination) { throw "$fixture would overwrite a qualified publish file." }
    Copy-Item -LiteralPath (Join-Path $output $fixture) -Destination $destination
    try {
        $fixtureHash = (Get-FileHash -LiteralPath $destination -Algorithm SHA256).Hash
        if ($database -eq $freshDb -and $Mode -in '', 'fresh', 'count-hardening') { $receipt.fixtureAssemblySha256 = $fixtureHash }
        $launchArguments = @('exec', '--depsfile', 'MyWHMS.Web.deps.json', '--runtimeconfig', 'MyWHMS.Web.runtimeconfig.json', $fixture)
        Invoke-DotnetChild $Application $launchArguments @{
            MYWHMS_INVENTORY_SQL = New-TestConnection $database
            MYWHMS_INVENTORY_HARDENING = $Mode
        } $log
        $receipt.checks[$log] = @{ status = 'passed'; outputLog = "$log.stdout.log"; assemblySha256 = $fixtureHash }
        if ($withDocuments -and $database -eq $freshDb -and $Mode -in '', 'fresh') {
            $before = @(Read-StockFingerprint 'before-restart' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales)
            Invoke-DotnetChild $Application $launchArguments @{
                MYWHMS_INVENTORY_SQL = New-TestConnection $freshDb
                MYWHMS_INVENTORY_RESTART = '1'
            } 'fixture-restart'
            $after = @(Read-StockFingerprint 'after-restart' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales)
            Assert-StockFingerprint $before $after 'restart' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales -WarehouseVersion $latestWarehouseFacts
            $receipt.checks.restart = @{ status = 'passed'; outputLog = 'fixture-restart.stdout.log'; stockFingerprints = 'preserved' }
        }
    } finally { Remove-Item -LiteralPath $destination }
}

function Invoke-ReturnFixture([string]$Database, [string]$Mode) {
    Invoke-InventoryFixture $source $application $Mode -LogName "fixture-$Mode"
    $replay = "$Mode-replay"
    $before = @(Read-StockFingerprint "before-$replay" $Database -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts)
    Invoke-InventoryFixture $source $application $replay -LogName "fixture-$replay"
    $after = @(Read-StockFingerprint "after-$replay" $Database -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts)
    Assert-StockFingerprint $before $after $replay -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts
    $receipt.checks["fixture-$replay"].stockFingerprints = 'preserved'
}

function Invoke-CleanupStep([string]$Name, [scriptblock]$Action) {
    try {
        & $Action
        $receipt.cleanupDetails[$Name] = @{ status = 'passed' }
    } catch {
        $receipt.cleanupDetails[$Name] = @{ status = 'failed'; error = $_.Exception.Message }
    }
}

function Copy-InventoryPublish([string]$Candidate, [string]$Destination, [string]$SourceHead) {
    Copy-AcceptancePublish $repository $receipt.head $Candidate $Destination $SourceHead $ExpectedBuildContexts[$SourceHead]
}

if ((Test-Path -LiteralPath $report) -and (Get-ChildItem -LiteralPath $report -Force | Select-Object -First 1)) {
    throw 'The inventory report directory must be empty so previous evidence is preserved.'
}
$null = New-Item -ItemType Directory -Path $report -Force
$failure = $null
try {
    $receipt.head = Assert-QualificationHead $repository
    $receipt.inputsMatchHead = $true
    if ($TerminalGuardBaseline -or $UpgradeSealBaseline) {
        $null = New-Item -ItemType Directory -Path $scratch
        $baselineApplication = Join-Path $scratch 'baseline-1100'
        $receipt.baseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $PreviousApplicationDirectory).Path $baselineApplication $commercialBaselineHead
        $source = Join-Path $scratch 'source'
        Export-QualificationSource $repository $receipt.head $source
        $null = Invoke-Logged SqlLocalDB @('create', $instance) 'localdb-create'
        $registered = $true
        $null = Invoke-Logged SqlLocalDB @('start', $instance) 'localdb-start'
        $started = $true
        Invoke-Migration $baselineApplication $freshDb 'baseline-1100'
        $versions = @(Read-Versions $freshDb 'baseline-1100')
        if ($versions[-1] -cne '20261207110000') { throw 'The guard baseline must end at migration 1100.' }
        Invoke-InventoryFixture $source $baselineApplication 'terminal-guard-baseline'
        if ($UpgradeSealBaseline) {
            $reviewed = Join-Path $scratch 'reviewed-1200'
            $receipt.reviewedCandidate = Copy-InventoryPublish (Resolve-Path -LiteralPath $ApplicationDirectory).Path $reviewed 'c9c1306b55bea91181090efc71b2389927f59d8b'
            $probe = Join-Path $source 'tests/inventory-core/Mutate-TerminalReleaseUpgrade.sql'
            $oracle = Join-Path $source 'tests/inventory-core/Assert-SalesSchema.sql'
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $probe, '-v', 'ReleaseDelta=-1')) 'upgrade-seal-drift'
            Invoke-Migration $reviewed $freshDb 'upgrade-seal-reviewed'
            $reviewedVersions = @(Read-Versions $freshDb 'upgrade-seal-reviewed')
            $negative = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $oracle)) 'upgrade-seal-oracle' -AllowFailure
            if ($reviewedVersions[-1] -cne '20261207120000' -or $negative.exit -eq 0 -or
                ($negative.lines -join [Environment]::NewLine) -notmatch '\b51926\b') {
                throw 'Expected the reviewed 1200 migration to seal release-only drift detected by the independent oracle.'
            }
            $null = Assert-QualificationHead $repository $receipt.head
            $receipt.checks.upgradeSeal = @{ status = 'baseline-counterexample-verified'; versions = $reviewedVersions; oracleError = 51926 }
            $receipt.status = 'baseline-counterexamples-verified'
            return
        }
        $guard = Join-Path $source 'tests/inventory-core/Assert-TerminalSalesReservations.sql'
        $counterexample = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $guard)) 'baseline-terminal-guard' -AllowFailure
        if ($counterexample.exit -eq 0 -or @($counterexample.lines -match '^RED SQL terminal guard case ').Count -ne 5 -or
            ($counterexample.lines -join [Environment]::NewLine) -notmatch '\b51929\b') {
            throw 'The reviewed baseline did not reproduce all five enabled-trigger counterexamples.'
        }
        $null = Assert-QualificationHead $repository $receipt.head
        $receipt.checks.terminalGuard = @{ status = 'baseline-counterexamples-verified'; versions = $versions; sqlLog = 'baseline-terminal-guard.log' }
        $receipt.status = 'baseline-counterexamples-verified'
        return
    }
    if (!$currentBusiness) {
    $previous = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
        "$PreviousHead^{commit}") 'previous-head').lines[0]
    if ($previous -ceq $receipt.head) { throw 'The previous publish must precede the qualification HEAD.' }
    $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $previous, $receipt.head) 'previous-ancestor'
    $receipt.previousHead = $previous
    }

    $null = New-Item -ItemType Directory -Path $scratch
    $application = Join-Path $scratch 'candidate'
    $baseline = Join-Path $scratch 'baseline'
    if (!$BaselineOnly) {
        $candidateInput = (Resolve-Path -LiteralPath $ApplicationDirectory).Path
        $receipt.candidate = Copy-InventoryPublish $candidateInput $application $receipt.head
        $receipt.candidate.applicationDirectory = $candidateInput
        $receipt.candidate.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $application 'MyWHMS.Web.dll')).Hash
    }
    if (!$currentBusiness) {
    $baselineInput = (Resolve-Path -LiteralPath $PreviousApplicationDirectory).Path
    $receipt.baseline = Copy-InventoryPublish $baselineInput $baseline $previous
    $receipt.baseline.applicationDirectory = $baselineInput
    $receipt.baseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $baseline 'MyWHMS.Web.dll')).Hash
    if ($withHardening) {
        $documentBaseline = Join-Path $scratch 'document-baseline'
        $documentHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
            "$DocumentBaselineHead^{commit}") 'document-baseline-head').lines[0]
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $previous, $documentHead) 'baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $documentHead, $receipt.head) 'document-baseline-ancestor'
        $receipt.documentBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $DocumentBaselineDirectory).Path $documentBaseline $documentHead
        $receipt.documentBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $documentBaseline 'MyWHMS.Web.dll')).Hash
        if ($BindingBaselineDirectory) {
            $bindingBaseline = Join-Path $scratch 'binding-baseline'
            $bindingHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
                "$BindingBaselineHead^{commit}") 'binding-baseline-head').lines[0]
            $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $documentHead, $bindingHead) 'binding-baseline-chain'
            $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $bindingHead, $receipt.head) 'binding-baseline-ancestor'
            $receipt.bindingBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $BindingBaselineDirectory).Path $bindingBaseline $bindingHead
            $receipt.bindingBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $bindingBaseline 'MyWHMS.Web.dll')).Hash
        }
    }

    if ($withPurchasing) {
        $purchasingBaseline = Join-Path $scratch 'purchasing-baseline'
        $purchasingHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
            "$PurchasingBaselineHead^{commit}") 'purchasing-baseline-head').lines[0]
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $bindingHead, $purchasingHead) 'purchasing-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $purchasingHead, $receipt.head) 'purchasing-baseline-ancestor'
        $purchasingInput = (Resolve-Path -LiteralPath $PurchasingBaselineDirectory).Path
        $receipt.purchasingBaseline = Copy-InventoryPublish $purchasingInput $purchasingBaseline $purchasingHead
        $receipt.purchasingBaseline.applicationDirectory = $purchasingInput
        $receipt.purchasingBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $purchasingBaseline 'MyWHMS.Web.dll')).Hash
    }
    if ($withSales) {
        $salesBaseline = Join-Path $scratch 'sales-baseline'
        $salesHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
            "$SalesBaselineHead^{commit}") 'sales-baseline-head').lines[0]
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $purchasingHead, $salesHead) 'sales-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $salesHead, $receipt.head) 'sales-baseline-ancestor'
        $salesInput = (Resolve-Path -LiteralPath $SalesBaselineDirectory).Path
        $receipt.salesBaseline = Copy-InventoryPublish $salesInput $salesBaseline $salesHead
        $receipt.salesBaseline.applicationDirectory = $salesInput
        $receipt.salesBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $salesBaseline 'MyWHMS.Web.dll')).Hash
    }
    if ($withCommercialHardening) {
        $commercialBaseline = Join-Path $scratch 'commercial-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $salesHead, $commercialBaselineHead) 'commercial-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $commercialBaselineHead, $receipt.head) 'commercial-baseline-ancestor'
        $receipt.commercialBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $CommercialBaselineDirectory).Path $commercialBaseline $commercialBaselineHead
    }
    if ($withTransfer) {
        $transferBaseline = Join-Path $scratch 'transfer-baseline'
        $transferHead = (Invoke-Logged git @('-C', $repository, 'rev-parse', '--verify', '--end-of-options',
            "$transferBaselineHead^{commit}") 'transfer-baseline-head').lines[0]
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $commercialBaselineHead, $transferHead) 'transfer-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $transferHead, $receipt.head) 'transfer-baseline-ancestor'
        $receipt.transferBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $TransferBaselineDirectory).Path $transferBaseline $transferHead
    }
    if ($withAdjustment) {
        $adjustmentBaseline = Join-Path $scratch 'adjustment-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $transferBaselineHead, $adjustmentBaselineHead) 'adjustment-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $adjustmentBaselineHead, $receipt.head) 'adjustment-baseline-ancestor'
        $receipt.adjustmentBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $AdjustmentBaselineDirectory).Path $adjustmentBaseline $adjustmentBaselineHead
    }
    if ($withCount) {
        $countBaseline = Join-Path $scratch 'count-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $adjustmentBaselineHead, $countBaselineHead) 'count-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $countBaselineHead, $receipt.head) 'count-baseline-ancestor'
        $receipt.countBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $CountBaselineDirectory).Path $countBaseline $countBaselineHead
    }
    if ($withWarehouseHardening) {
        $warehouseBaseline = Join-Path $scratch 'warehouse-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $warehouseBaselineHead, $receipt.head) 'warehouse-baseline-ancestor'
        $receipt.warehouseBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $WarehouseBaselineDirectory).Path $warehouseBaseline $warehouseBaselineHead
    }
    if ($withReturns) {
        $returnBaseline = Join-Path $scratch 'return-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $returnBaselineHead, $receipt.head) 'return-baseline-ancestor'
        $receipt.returnBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $ReturnBaselineDirectory).Path $returnBaseline $returnBaselineHead
    }
    if ($withCollaboration) {
        $returnHistoryBaseline = Join-Path $scratch 'return-history-baseline'
        $collaborationBaseline = Join-Path $scratch 'collaboration-baseline'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $returnBaselineHead, $returnHistoryBaselineHead) 'return-history-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $returnHistoryBaselineHead, $collaborationBaselineHead) 'collaboration-baseline-chain'
        $null = Invoke-Logged git @('-C', $repository, 'merge-base', '--is-ancestor', $collaborationBaselineHead, $receipt.head) 'collaboration-baseline-ancestor'
        $receipt.returnHistoryBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $ReturnHistoryBaselineDirectory).Path $returnHistoryBaseline $returnHistoryBaselineHead
        $receipt.returnHistoryBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $returnHistoryBaseline 'MyWHMS.Web.dll')).Hash
        $receipt.collaborationBaseline = Copy-InventoryPublish (Resolve-Path -LiteralPath $CollaborationBaselineDirectory).Path $collaborationBaseline $collaborationBaselineHead
        $receipt.collaborationBaseline.assemblySha256 = (Get-FileHash -LiteralPath (Join-Path $collaborationBaseline 'MyWHMS.Web.dll')).Hash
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
    if ($withReturns) {
        $returnOracle = Join-Path $source 'tests/inventory-core/Assert-CommercialReturnSchema.sql'
        $receipt.returnOracleSha256 = (Get-FileHash -LiteralPath $returnOracle).Hash
    }
    if ($withCollaboration) {
        $attachmentOracle = Join-Path $source 'tests/inventory-core/Assert-WarehouseAttachmentSchema.sql'
        $todoOracle = Join-Path $source 'tests/inventory-core/Assert-PersonalTodoSchema.sql'
        $collaborationSeed = Join-Path $source 'tests/inventory-core/Seed-CollaborationHistory.sql'
        $receipt.attachmentOracleSha256 = (Get-FileHash -LiteralPath $attachmentOracle).Hash
        $receipt.todoOracleSha256 = (Get-FileHash -LiteralPath $todoOracle).Hash
    }
    if ($withHardening) {
        $hardeningOracle = Join-Path $source 'tests/inventory-core/Assert-DocumentHardeningSchema.sql'
        $receipt.hardeningOracleSha256 = (Get-FileHash -LiteralPath $hardeningOracle).Hash
    }
    if ($withPurchasing) {
        $purchasingOracle = Join-Path $source 'tests/inventory-core/Assert-PurchaseSchema.sql'
        $receipt.purchasingOracleSha256 = (Get-FileHash -LiteralPath $purchasingOracle).Hash
    }
    if ($withSales) {
        $salesOracle = Join-Path $source 'tests/inventory-core/Assert-SalesSchema.sql'
        $receipt.salesOracleSha256 = (Get-FileHash -LiteralPath $salesOracle).Hash
    }
    if ($withCommercialHardening) {
        $terminalGuard = Join-Path $source 'tests/inventory-core/Assert-TerminalSalesReservations.sql'
        $receipt.terminalGuardSha256 = (Get-FileHash -LiteralPath $terminalGuard).Hash
    }
    if ($withTransfer) {
        $transferOracle = Join-Path $source 'tests/inventory-core/Assert-TransferSchema.sql'
        $receipt.transferOracleSha256 = (Get-FileHash -LiteralPath $transferOracle).Hash
    }
    if ($withAdjustment) {
        $adjustmentOracle = Join-Path $source 'tests/inventory-core/Assert-AdjustmentSchema.sql'
        $receipt.adjustmentOracleSha256 = (Get-FileHash -LiteralPath $adjustmentOracle).Hash
    }
    if ($withCount) {
        $countOracle = Join-Path $source 'tests/inventory-core/Assert-StockCountSchema.sql'
        $receipt.countOracleSha256 = (Get-FileHash -LiteralPath $countOracle).Hash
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

    if (!$currentBusiness) {
    Invoke-Migration $baseline $upgradeDb 'baseline'
    $baselineVersions = @(Read-Versions $upgradeDb 'baseline')
    $coreBaselineVersions = $baselineVersions
    if ($baselineVersions[-1] -cne $baselineMigration -or $migration -cin $baselineVersions) {
        throw "The baseline migration history is outside the $Increment upgrade contract."
    }
    $null = Read-Database $upgradeDb "INSERT INTO dbo.Warehouse (Name, Description) VALUES (N'$sentinelIncrement upgrade sentinel', N'From the baseline publish');" 'upgrade-sentinel-insert'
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
        Invoke-InventoryFixture $source $documentBaseline 'baseline' -LegacyApplication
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
            Invoke-InventoryFixture $source $bindingBaseline 'binding-baseline' -LegacyApplication
        }
        if ($BaselineOnly) {
            $null = Assert-QualificationHead $repository $receipt.head
            $receipt.status = 'baseline-counterexamples-verified'
            Write-Host "Inventory baseline evidence: $receiptPath"
            return
        }
        if ($withPurchasing) {
            $beforeLegacySeal = @(Read-StockFingerprint 'before-legacy-seal' $upgradeDb)
            Invoke-Migration $purchasingBaseline $upgradeDb 'baseline-purchasing'
            $sealingVersions = @(Read-Versions $upgradeDb 'baseline-purchasing')
            if (($sealingVersions -join ',') -cne (($baselineVersions + '20261207080000') -join ',')) {
                throw 'The WHMS-02R 0800 baseline publish did not apply exactly the legacy binding guard migration.'
            }
            $baselineVersions = $sealingVersions
            $afterLegacySeal = @(Read-StockFingerprint 'after-legacy-seal' $upgradeDb)
            Assert-StockFingerprint $beforeLegacySeal $afterLegacySeal 'legacy-seal'
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $hardeningOracle)) 'baseline-purchasing-hardening-sql'
            Invoke-InventoryFixture $source $purchasingBaseline 'binding-upgrade' -LegacyApplication -LogName 'fixture-baseline-purchasing-replay'
            $afterLegacyReplay = @(Read-StockFingerprint 'after-legacy-replay' $upgradeDb)
            Assert-StockFingerprint $afterLegacySeal $afterLegacyReplay 'legacy-replay'
            $receipt.checks.legacySeal = @{ status = 'passed'; versions = $sealingVersions; stockFingerprints = 'preserved';
                sqlLog = 'baseline-purchasing-hardening-sql.log' }
            $receipt.checks['fixture-baseline-purchasing-replay'].stockFingerprints = 'preserved'
        }
        if ($withSales) {
            $priorFacts = @(Read-StockFingerprint 'before-03a-baseline' $upgradeDb -BeforeReceiptAmounts)
            Invoke-Migration $salesBaseline $upgradeDb 'baseline-sales'
            $salesVersions = @(Read-Versions $upgradeDb 'baseline-sales')
            if (($salesVersions -join ',') -cne (($baselineVersions + '20261207090000' + '20261207100000') -join ',')) {
                throw 'The WHMS-03A baseline publish did not apply exactly the purchase migrations.'
            }
            $baselineVersions = $salesVersions
            $afterPurchasing = @(Read-StockFingerprint 'after-03a-baseline' $upgradeDb -BeforeReceiptAmounts)
            Assert-StockFingerprint $priorFacts $afterPurchasing '03a-baseline'
            Invoke-InventoryFixture $source $salesBaseline 'purchasing-upgrade-baseline' -BeforeSalesApplication
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $purchasingOracle)) 'baseline-sales-purchasing-sql'
            $purchaseCount = Read-Database $upgradeDb 'SELECT COUNT_BIG(*) FROM dbo.PurchaseReceipt WHERE DocumentId IN (SELECT Id FROM dbo.InventoryDocument WHERE State = 3);' 'baseline-sales-purchase-count'
            if ([long]$purchaseCount -lt 1) { throw 'The WHMS-03A baseline fixture must leave effective purchase history.' }
            $receipt.checks.salesBaseline = @{ status = 'passed'; versions = $salesVersions; effectiveReceipts = $purchaseCount }
        }
        if ($withCommercialHardening) {
            $beforeSales = @(Read-StockFingerprint 'before-1100' $upgradeDb -IncludePurchasing)
            Invoke-Migration $commercialBaseline $upgradeDb 'baseline-1100'
            $commercialVersions = @(Read-Versions $upgradeDb 'baseline-1100')
            if (($commercialVersions -join ',') -cne (($baselineVersions + '20261207110000') -join ',')) {
                throw 'The reviewed WHMS-03B publish did not apply exactly migration 1100.'
            }
            $baselineVersions = $commercialVersions
            $afterSales = @(Read-StockFingerprint 'after-1100' $upgradeDb -IncludePurchasing)
            Assert-StockFingerprint $beforeSales $afterSales 'baseline-1100' -IncludePurchasing
            $newSalesFacts = Read-Database $upgradeDb 'SELECT (SELECT COUNT_BIG(*) FROM dbo.SalesOrder) + (SELECT COUNT_BIG(*) FROM dbo.SalesReservationClaim) + (SELECT COUNT_BIG(*) FROM dbo.SalesDelivery);' 'baseline-1100-no-sales-history-check'
            if ($newSalesFacts -cne '0') { throw 'The sales migration created unexpected sales history from legacy reservations or receipts.' }
            Invoke-InventoryFixture $source $commercialBaseline 'terminal-guard-upgrade'
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $salesOracle)) 'baseline-1100-sales-sql'
            $receipt.checks.commercialBaseline = @{ status = 'passed'; versions = $commercialVersions; sqlLog = 'baseline-1100-sales-sql.log' }

            $probe = Join-Path $source 'tests/inventory-core/Mutate-TerminalReleaseUpgrade.sql'
            $intact = @(Read-StockFingerprint 'before-release-drift' $upgradeDb -IncludePurchasing -IncludeSales)
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $probe, '-v', 'ReleaseDelta=-1')) 'release-drift'
            $drifted = @(Read-StockFingerprint 'before-rejected-1200' $upgradeDb -IncludePurchasing -IncludeSales)
            $failedMigration = $false
            try { Invoke-Migration $application $upgradeDb 'rejected-1200' }
            catch {
                if ($_.Exception.Message -notmatch '^dotnet exited ') { throw }
                $failedMigration = $true
            }
            $diagnostic = Get-Content -Raw -LiteralPath (Join-Path $report 'rejected-1200-migration.stderr.log')
            $diagnostic += Get-Content -Raw -LiteralPath (Join-Path $report 'rejected-1200-migration.stdout.log')
            if (!$failedMigration -or $diagnostic -notmatch 'Existing terminal sales reservations require reconciliation before upgrade\.') {
                throw 'Migration 1200 must reject inconsistent historical released quantities.'
            }
            $afterRejection = @(Read-Versions $upgradeDb 'rejected-1200')
            if (($afterRejection -join ',') -cne ($commercialVersions -join ',') -or
                (Read-Database $upgradeDb "SELECT COUNT(*) FROM sys.triggers WHERE name IN ('TR_InventoryReservation_SalesRelease', 'TR_InventoryReservationOrder_SalesRelease');" 'rejected-1200-guards') -cne '0') {
                throw 'Rejected migration left a version or a terminal trigger installed.'
            }
            $afterDrift = @(Read-StockFingerprint 'after-rejected-1200' $upgradeDb -IncludePurchasing -IncludeSales)
            Assert-StockFingerprint $drifted $afterDrift 'rejected-1200' -IncludePurchasing -IncludeSales
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $probe, '-v', 'ReleaseDelta=1')) 'restore-release-fixture'
            $restored = @(Read-StockFingerprint 'after-restored-fixture' $upgradeDb -IncludePurchasing -IncludeSales)
            Assert-StockFingerprint $intact $restored 'restore-release-fixture' -IncludePurchasing -IncludeSales
            $receipt.checks.upgradeSeal = @{ status = 'passed'; versions = $afterRejection; guardsInstalled = 0;
                fingerprints = 'preserved'; migrationLog = 'rejected-1200-migration.stdout.log' }
        }
        if ($withTransfer) {
            Invoke-Migration $transferBaseline $upgradeDb 'baseline-1200'
            $versions1200 = @(Read-Versions $upgradeDb 'baseline-1200')
            if (($versions1200 -join ',') -cne (($baselineVersions + '20261207120000') -join ',')) {
                throw 'The WHMS-03R baseline did not apply exactly migration 1200.'
            }
            $baselineVersions = $versions1200
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $terminalGuard)) 'baseline-1200-terminal-guard'
            $receipt.checks.transferBaseline = @{ status = 'passed'; versions = $versions1200; sqlLog = 'baseline-1200-terminal-guard.log' }
        }
        if ($withAdjustment) {
            Invoke-Migration $adjustmentBaseline $upgradeDb 'baseline-1400'
            $versions1400 = @(Read-Versions $upgradeDb 'baseline-1400')
            if (($versions1400 -join ',') -cne (($baselineVersions + '20261207130000' + '20261207140000') -join ',')) {
                throw 'The WHMS-04A baseline did not apply exactly migrations 1300 and 1400.'
            }
            $baselineVersions = $versions1400
            Invoke-InventoryFixture $source $adjustmentBaseline 'transfer-upgrade' -LogName 'fixture-baseline-1400-transfers'
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $transferOracle)) 'baseline-1400-transfer-sql'
            $receipt.checks.adjustmentBaseline = @{ status = 'passed'; versions = $versions1400; sqlLog = 'baseline-1400-transfer-sql.log' }
        }
        if ($withCount) {
            if ($withWarehouseHardening) {
                $before1400 = @(Read-StockFingerprint 'before-1400-to-1600' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1400)
            }
            Invoke-Migration $countBaseline $upgradeDb 'baseline-1600'
            $versions1600 = @(Read-Versions $upgradeDb 'baseline-1600')
            if (($versions1600 -join ',') -cne (($baselineVersions + '20261207150000' + '20261207160000') -join ',')) {
                throw 'The WHMS-04B baseline did not apply exactly migrations 1500 and 1600.'
            }
            $baselineVersions = $versions1600
            if ($withWarehouseHardening) {
                $after1600 = @(Read-StockFingerprint 'after-1400-to-1600' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1400)
                Assert-StockFingerprint $before1400 $after1600 '1400-to-1600' -IncludePurchasing -IncludeSales -WarehouseVersion 1400
            }
            Invoke-InventoryFixture $source $countBaseline 'adjustment-upgrade' -LogName 'fixture-baseline-1600-adjustments'
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $adjustmentOracle)) 'baseline-1600-adjustment-sql'
            $receipt.checks.countBaseline = @{ status = 'passed'; versions = $versions1600; sqlLog = 'baseline-1600-adjustment-sql.log' }
        }
        if ($withWarehouseHardening) {
            $before1600 = @(Read-StockFingerprint 'before-1600-to-1800' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1600)
            Invoke-Migration $warehouseBaseline $upgradeDb 'baseline-1800'
            $versions1800 = @(Read-Versions $upgradeDb 'baseline-1800')
            if (($versions1800 -join ',') -cne (($baselineVersions + '20261207170000' + '20261207180000') -join ',')) {
                throw 'The WHMS-04C reviewed baseline did not apply exactly migrations 1700 and 1800.'
            }
            $baselineVersions = $versions1800
            $after1800 = @(Read-StockFingerprint 'after-1600-to-1800' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1600)
            Assert-StockFingerprint $before1600 $after1800 '1600-to-1800' -IncludePurchasing -IncludeSales -WarehouseVersion 1600
            Invoke-InventoryFixture $source $warehouseBaseline 'count-upgrade' -LogName 'fixture-baseline-1800-counts'
            $receipt.checks.warehouseBaseline = @{ status = 'passed'; versions = $versions1800; fingerprints = 'preserved at 1400 and 1600' }
        }
        if ($withReturns) {
            $before1900 = @(Read-StockFingerprint 'before-1800-to-1900' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1800)
            Invoke-Migration $returnBaseline $upgradeDb 'baseline-1900'
            $versions1900 = @(Read-Versions $upgradeDb 'baseline-1900')
            if (($versions1900 -join ',') -cne (($baselineVersions + '20261207190000') -join ',')) {
                throw 'The WHMS-04R baseline did not apply exactly migration 1900.'
            }
            $baselineVersions = $versions1900
            $after1900 = @(Read-StockFingerprint 'after-1800-to-1900' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1800)
            Assert-StockFingerprint $before1900 $after1900 '1800-to-1900' -IncludePurchasing -IncludeSales -WarehouseVersion 1800
            $receipt.checks.returnBaseline = @{ status = 'passed'; versions = $versions1900; stockFingerprints = 'preserved' }
        }
        $beforeUpgrade = @(Read-StockFingerprint 'before-upgrade' $upgradeDb -BeforeReceiptAmounts:($withPurchasing -and !$withSales) -IncludePurchasing:$withSales -IncludeSales:$withCommercialHardening -WarehouseVersion $latestWarehouseFacts)
    }
    Invoke-Migration $application $upgradeDb 'upgrade'
    Test-Schema $upgradeDb 'upgrade'
    if ((Read-Database $upgradeDb "SELECT COUNT(*) FROM dbo.Warehouse WHERE Name = N'$sentinelIncrement upgrade sentinel' AND Description = N'From the baseline publish';" 'upgrade-sentinel-check') -cne '1') {
        throw 'The candidate upgrade lost or altered the baseline sentinel.'
    }
    $receipt.checks.upgrade.sentinel = 'preserved'
    if ($withReservations) {
        Test-UpgradeStockSentinel
        $receipt.checks.upgrade.stockSentinel = 'preserved'
        if ($withValuation) { $receipt.checks.upgrade.legacyValuation = if ($withDocuments) { 'preserved' } else { 'unvalued' } }
    }
    if ($withHardening) {
        $afterUpgrade = @(Read-StockFingerprint 'after-upgrade' $upgradeDb -BeforeReceiptAmounts:($withPurchasing -and !$withSales) -IncludePurchasing:$withSales -IncludeSales:$withCommercialHardening -WarehouseVersion $latestWarehouseFacts)
        Assert-StockFingerprint $beforeUpgrade $afterUpgrade 'upgrade' -IncludePurchasing:$withSales -IncludeSales:$withCommercialHardening -WarehouseVersion $latestWarehouseFacts
        $receipt.checks.upgrade.stockFingerprints = if ($withPurchasing) { 'preserved on pre-migration columns' } else { 'preserved' }
        if ($withCommercialHardening) {
            $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $upgradeDb, '-i', $terminalGuard)) 'upgrade-terminal-guard'
            $receipt.checks.upgrade.terminalGuard = 'upgrade-terminal-guard.log'
            $beforeBindingReplay = $afterUpgrade
        } elseif ($withSales) {
            $newSalesFacts = Read-Database $upgradeDb 'SELECT (SELECT COUNT_BIG(*) FROM dbo.SalesOrder) + (SELECT COUNT_BIG(*) FROM dbo.SalesReservationClaim) + (SELECT COUNT_BIG(*) FROM dbo.SalesDelivery);' 'upgrade-no-sales-history-check'
            if ($newSalesFacts -cne '0') { throw 'The sales migration created unexpected sales history from legacy reservations or receipts.' }
            $receipt.checks.upgrade.salesHistory = 'unchanged'
            $beforeBindingReplay = $afterUpgrade
        } elseif ($withPurchasing) {
            $newPurchaseFacts = Read-Database $upgradeDb @'
SELECT CASE WHEN EXISTS (SELECT 1 FROM dbo.InventoryDocument WHERE UsesAcquisitionAmounts = 1)
    OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentReceiptAmount) OR EXISTS (SELECT 1 FROM dbo.PurchaseOrder)
    OR EXISTS (SELECT 1 FROM dbo.PurchaseReceipt) THEN 1 ELSE 0 END;
'@ 'upgrade-legacy-amount-mode-check'
            if ($newPurchaseFacts -cne '0') { throw 'The purchasing migration reclassified existing documents or created purchase history.' }
            $receipt.checks.upgrade.legacyAmountMode = 'unchanged'
            $beforeBindingReplay = @(Read-StockFingerprint 'before-binding-replay' $upgradeDb -IncludePurchasing)
        } else {
            $beforeBindingReplay = $afterUpgrade
        }
        Invoke-InventoryFixture $source $application 'binding-upgrade'
        $afterBindingReplay = @(Read-StockFingerprint 'after-binding-replay' $upgradeDb -IncludePurchasing:$withPurchasing -IncludeSales:$withCommercialHardening -WarehouseVersion $latestWarehouseFacts)
        Assert-StockFingerprint $beforeBindingReplay $afterBindingReplay 'binding-replay' -IncludePurchasing:$withPurchasing -IncludeSales:$withCommercialHardening -WarehouseVersion $latestWarehouseFacts
        $receipt.checks['fixture-binding-upgrade'].stockFingerprints = 'preserved'
        Invoke-InventoryFixture $source $application 'upgrade'
        if ($withWarehouseHardening) {
            $beforeHistoricalReplay = @(Read-StockFingerprint 'before-count-upgrade-replay' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1800)
            Invoke-InventoryFixture $source $application 'count-upgrade-replay'
            Invoke-InventoryFixture $source $application 'transfer-upgrade-replay'
            $afterHistoricalReplay = @(Read-StockFingerprint 'after-count-upgrade-replay' $upgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 1800)
            Assert-StockFingerprint $beforeHistoricalReplay $afterHistoricalReplay 'count-upgrade-replay' -IncludePurchasing -IncludeSales -WarehouseVersion 1800
            $receipt.checks['fixture-transfer-upgrade-replay'].stockFingerprints = 'preserved across count and transfer historical replays'
        } elseif ($withCount) { Invoke-InventoryFixture $source $application 'count-upgrade' }
        elseif ($withAdjustment) { Invoke-InventoryFixture $source $application 'adjustment-upgrade' }
        elseif ($withTransfer) { Invoke-InventoryFixture $source $application 'transfer-upgrade' }
        if ($withReturns) { Invoke-ReturnFixture $upgradeDb 'returns-upgrade' }
        Test-Schema $upgradeDb 'after-upgrade-fixture'

        Invoke-Migration $baseline $directUpgradeDb 'direct-baseline'
        $directVersions = @(Read-Versions $directUpgradeDb 'direct-baseline')
        if (($directVersions -join ',') -cne ($coreBaselineVersions -join ',')) {
            throw 'The direct upgrade did not start from the WHMS-02C baseline.'
        }
        $null = Read-Database $directUpgradeDb "INSERT dbo.Warehouse (Name, Description) VALUES (N'$sentinelIncrement upgrade sentinel', N'From the baseline publish');" 'direct-sentinel-insert'
        Add-UpgradeStockSentinel $directUpgradeDb
        Add-UpgradeReservationSentinel $directUpgradeDb
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $directUpgradeDb, '-i', $valuationOracle)) 'direct-baseline-valuation-sql'
        Invoke-Migration $application $directUpgradeDb 'direct-upgrade'
        Invoke-InventoryFixture $source $application 'direct-upgrade'
        Test-UpgradeStockSentinel $directUpgradeDb
        Test-Schema $directUpgradeDb 'after-direct-upgrade'
        $receipt.checks['after-direct-upgrade'].stockSentinel = 'preserved'
    }

    if ($withCollaboration) {
        Invoke-Migration $returnHistoryBaseline $collaborationUpgradeDb 'baseline-2000'
        $versions2000 = @(Read-Versions $collaborationUpgradeDb 'baseline-2000')
        if (($versions2000 -join ',') -cne (($baselineVersions + '20261207200000') -join ',')) {
            throw 'The qualified WHMS-05B baseline must have exactly the migration sequence through 2000.'
        }
        Invoke-InventoryFixture $source $returnHistoryBaseline 'returns-05c'
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $collaborationUpgradeDb, '-i', $returnOracle)) 'baseline-2000-returns-sql'
        $beforeAttachments = @(Read-StockFingerprint 'before-2000-to-2200' $collaborationUpgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 2000)
        Invoke-Migration $collaborationBaseline $collaborationUpgradeDb 'baseline-2200'
        $versions2200 = @(Read-Versions $collaborationUpgradeDb 'baseline-2200')
        if (($versions2200 -join ',') -cne (($versions2000 + '20261207210000' + '20261207220000') -join ',')) {
            throw 'The qualified WHMS-05C baseline must have exactly the migration sequence through 2200.'
        }
        $afterAttachments = @(Read-StockFingerprint 'after-2000-to-2200' $collaborationUpgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 2000)
        Assert-StockFingerprint $beforeAttachments $afterAttachments '2000-to-2200' -IncludePurchasing -IncludeSales -WarehouseVersion 2000
        $receipt.checks['upgrade-2000-to-2200'] = @{ status = 'passed'; versions = $versions2200; historicalFingerprintGroups = $beforeAttachments.Count }
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $collaborationUpgradeDb, '-i', $collaborationSeed)) 'baseline-2200-collaboration-history'
        Test-Schema $collaborationUpgradeDb 'before-05c-upgrade' $versions2200
        $before05C = @(Read-StockFingerprint 'before-05c-upgrade' $collaborationUpgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 2200)
        Invoke-Migration $application $collaborationUpgradeDb 'upgrade-from-05c'
        Test-Schema $collaborationUpgradeDb 'after-05c-upgrade'
        $after05C = @(Read-StockFingerprint 'after-05c-upgrade' $collaborationUpgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 2200)
        Assert-StockFingerprint $before05C $after05C '05c-upgrade' -IncludePurchasing -IncludeSales -WarehouseVersion 2200
        Invoke-InventoryFixture $source $application 'returns-05c-replay'
        $after05CReplay = @(Read-StockFingerprint 'after-05c-replay' $collaborationUpgradeDb -IncludePurchasing -IncludeSales -WarehouseVersion 2200)
        Assert-StockFingerprint $after05C $after05CReplay '05c-replay' -IncludePurchasing -IncludeSales -WarehouseVersion 2200
        Test-Schema $collaborationUpgradeDb 'after-05c-replay'
        $receipt.checks['after-05c-upgrade'].historicalFingerprintGroups = $before05C.Count
        $receipt.checks['after-05c-replay'].historicalFingerprintGroups = $after05CReplay.Count
    }

    }

    Invoke-Migration $application $freshDb 'fresh'
    Test-Schema $freshDb 'fresh'
    if ($withWarehouseHardening) {
        $freshFacts = @(Read-StockFingerprint 'fresh' -IncludePurchasing -IncludeSales)
        Assert-StockFingerprint $freshFacts $freshFacts 'fresh' -IncludePurchasing -IncludeSales -WarehouseVersion $latestWarehouseFacts
        $receipt.checks.fresh.stockFingerprints = 'captured with empty fact groups'
    }
    Invoke-InventoryFixture $source $application $(if ($withHardening) { 'fresh' } else { '' })
    if ($withWarehouseHardening) { Invoke-InventoryFixture $source $application 'count-hardening' -LogName 'fixture-warehouse-hardening' }
    if ($withReturns) { Invoke-ReturnFixture $freshDb 'returns' }
    if ($withGolden) {
        Invoke-InventoryFixture $source $application 'golden' -LogName 'fixture-golden'
        $beforeGoldenReplay = @(Read-StockFingerprint 'before-golden-replay' -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts)
        Invoke-InventoryFixture $source $application 'golden-replay' -LogName 'fixture-golden-replay'
        $afterGoldenReplay = @(Read-StockFingerprint 'after-golden-replay' -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts)
        Assert-StockFingerprint $beforeGoldenReplay $afterGoldenReplay 'golden-replay' -IncludePurchasing -IncludeSales -WarehouseVersion $returnHistoryFacts
        $receipt.checks['fixture-golden-replay'].stockFingerprints = 'preserved'
    }
    if ($withCollaboration) { $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $collaborationSeed)) 'fresh-collaboration-history' }
    Test-Schema $freshDb 'after-fixture'
    if ($withCommercialHardening) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $terminalGuard)) 'fresh-terminal-guard'
        $receipt.checks['after-fixture'].terminalGuard = 'fresh-terminal-guard.log'
    }
    if ($withHardening) { Test-DocumentOracleMutations }
    if ($withPurchasing) { Test-CommercialOracleMutations 'purchasing' 'Purchase' $purchasingOracle ([ordered]@{ Amount = 51909; Sequence = 51907; Source = 51905 }) }
    if ($withSales) { Test-CommercialOracleMutations 'sales' 'Sales' $salesOracle ([ordered]@{ Source = 51925; Release = 51926; Value = 51928 }) }
    if ($withTransfer) { Test-CommercialOracleMutations 'transfer' 'Transfer' $transferOracle ([ordered]@{ Amount = 51942 }) }
    if ($withAdjustment) { Test-CommercialOracleMutations 'adjustment' 'Adjustment' $adjustmentOracle ([ordered]@{ Amount = 51962 }) }
    if ($withCount) { Test-CommercialOracleMutations 'count' 'Count' $countOracle ([ordered]@{ Amount = 51972 }) }
    if ($withWarehouseHardening) {
        Test-CommercialOracleMutations 'count-valuation' 'Count' $countOracle ([ordered]@{
            Snapshot = 51974; Coordinated = 51974; Projection = 51974; Partial = 51975; MissingCost = 51974
            OddTie = 51974; EvenTie = 51974; Description = 51976; Reversal = 51977
        }) -SharedProbe Valuation
        Test-CommercialOracleMutations 'transfer-binding' 'Transfer' $transferOracle ([ordered]@{
            Missing = 51944; ReceiptDate = 51943; Reason = 51943; Revision = 51945; Duplicate = 51944; Audit = 51944
            ExplicitDateLost = 51946; OmittedDateAdded = 51946; HistoricalState = 51945
        }) -SharedProbe Binding
    }
    if ($withCollaboration) {
        Test-CommercialOracleMutations 'returns' 'CommercialReturn' $returnOracle ([ordered]@{
            MissingMetadata = 51986; SourceIdentity = 51983; FrozenUom = 51983
            QuantityValue = 51985; Compensation = 51984; MetadataGuard = 51820
        }) -SharedProbe History -WarehouseVersion 2000
    }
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

    $repeatFacts = if ($withReturns) { $returnHistoryFacts } else { $latestWarehouseFacts }
    $before = @(Read-StockFingerprint 'before-repeat' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales -WarehouseVersion $repeatFacts)
    Invoke-Migration $application $freshDb 'repeat'
    Test-Schema $freshDb 'repeat'
    if ($withCommercialHardening) {
        $null = Invoke-Logged sqlcmd ($sqlArgs + @('-d', $freshDb, '-i', $terminalGuard)) 'repeat-terminal-guard'
        $receipt.checks.repeat.terminalGuard = 'repeat-terminal-guard.log'
    }
    $after = @(Read-StockFingerprint 'after-repeat' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales -WarehouseVersion $repeatFacts)
    Assert-StockFingerprint $before $after 'repeat' -IncludePurchasing:$withPurchasing -IncludeSales:$withSales -WarehouseVersion $repeatFacts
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
            $databases = @($freshDb)
            if (!$currentBusiness) {
                $databases += $upgradeDb
                if ($withHardening -and !$BaselineOnly) { $databases += $directUpgradeDb }
                if ($withCollaboration) { $databases += $collaborationUpgradeDb }
            }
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
    if (($BaselineOnly -or $TerminalGuardBaseline -or $UpgradeSealBaseline) -and !$failure -and $cleanupFailures.Count) {
        throw "Inventory cleanup failed: $($cleanupFailures -join ', ')."
    }
}

Write-Host "Inventory acceptance evidence: $receiptPath"
if ($failure) { throw $failure }
if ($cleanupFailures.Count) { throw "Inventory cleanup failed: $($cleanupFailures -join ', ')." }
