using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

var configuration = new SqlConnectionStringBuilder(
    Environment.GetEnvironmentVariable("MYWHMS_INVENTORY_SQL") ??
        throw new InvalidOperationException("No isolated inventory SQL connection was provided."));
var hardening = Environment.GetEnvironmentVariable("MYWHMS_INVENTORY_HARDENING");
var expectedCatalog = hardening switch
{
    "baseline" or "upgrade" or "binding-baseline" or "binding-upgrade" or "purchasing-upgrade-baseline"
        or "terminal-guard-upgrade" or "transfer-upgrade" or "transfer-upgrade-replay" or "adjustment-upgrade" or "count-upgrade"
        or "count-upgrade-replay" or "returns-upgrade" or "returns-upgrade-replay" => "InventoryUpgrade",
    "direct-upgrade" => "InventoryDirectUpgrade",
    "returns-05c" or "returns-05c-replay" => "InventoryCollaborationUpgrade",
    _ => "InventoryFresh"
};
if (!configuration.IntegratedSecurity || configuration.InitialCatalog != expectedCatalog ||
    !Regex.IsMatch(configuration.DataSource, @"\A\(localdb\)\\MyWhms02A_[0-9a-f]{32}\z") ||
    configuration.UserID.Length != 0 || configuration.Password.Length != 0 ||
    configuration.AttachDBFilename.Length != 0 || configuration.FailoverPartner.Length != 0)
    throw new InvalidOperationException("The fixture requires the disposable inventory LocalDB instance.");

var connectionString = configuration.ConnectionString;
if (hardening is "golden" or "golden-replay")
{
#if GOLDEN_BUSINESS_CONTRACTS
    if (hardening == "golden")
        GoldenBusinessContracts.Run(connectionString);
    else
        GoldenBusinessContracts.ReplayAfterRestart(connectionString);
    return;
#else
    throw new InvalidOperationException("Build with IncludeGoldenBusinessContracts=true for golden scenario verification.");
#endif
}
#if COMMERCIAL_RETURN_CONTRACTS
if (hardening is "returns" or "returns-upgrade" or "returns-05c")
{
    CommercialReturnContracts.Run(connectionString);
    return;
}
if (hardening is "returns-replay" or "returns-upgrade-replay" or "returns-05c-replay")
{
    CommercialReturnContracts.ReplayAfterRestart(connectionString);
    return;
}
#else
if (hardening is "returns" or "returns-upgrade" or "returns-05c" or "returns-replay" or "returns-upgrade-replay" or "returns-05c-replay")
    throw new InvalidOperationException("Build with IncludeCommercialReturnContracts=true for return verification.");
#endif
#if COUNT_CONTRACTS
if (hardening == "count-upgrade-replay")
{
    StockCountWorkflowContracts.ReplayAfterRestart(connectionString);
    return;
}
if (hardening == "count-hardening")
{
    StockCountWorkflowContracts.RunHardening(connectionString);
    return;
}
if (hardening == "count-upgrade")
{
    StockCountWorkflowContracts.Run(connectionString);
    return;
}
#endif
#if ADJUSTMENT_CONTRACTS
if (hardening == "adjustment-upgrade")
{
    AdjustmentWorkflowContracts.Run(connectionString);
    return;
}
#endif
#if TRANSFER_CONTRACTS
if (hardening == "transfer-upgrade-replay")
{
    TransferWorkflowContracts.ReplayReceiptDatesAfterUpgrade(connectionString);
    return;
}
if (hardening == "transfer-upgrade")
{
    TransferWorkflowContracts.Run(connectionString);
    return;
}
#endif
if (hardening == "binding-baseline")
{
    InventoryBindingContracts.Run(connectionString, baseline: true);
    return;
}
if (hardening == "binding-upgrade")
{
    InventoryBindingContracts.ReplayAfterUpgrade(connectionString);
    return;
}
if (hardening is "baseline" or "upgrade" or "direct-upgrade")
{
    InventoryHardeningContracts.Run(connectionString, hardening);
    return;
}
#if PURCHASING_CONTRACTS
if (hardening == "purchasing-upgrade-baseline")
{
    PurchaseWorkflowContracts.Run(connectionString);
    return;
}
bool hasAmountReceipts;
bool hasPurchasing;
using (var schema = OpenConnection(connectionString))
{
    hasAmountReceipts = Execute(schema, "SELECT IIF(COL_LENGTH('dbo.InventoryDocument', 'UsesAcquisitionAmounts') IS NULL, 0, 1);") is 1;
    hasPurchasing = Execute(schema, "SELECT OBJECT_ID('dbo.PurchaseOrder', 'U');") is int;
}
#endif
#if SALES_CONTRACTS
if (hardening is "terminal-guard-baseline" or "terminal-guard-upgrade")
{
    SalesWorkflowContracts.SeedTerminalReservations(connectionString);
    return;
}
bool hasSales;
using (var schema = OpenConnection(connectionString))
    hasSales = Execute(schema, "SELECT OBJECT_ID('dbo.SalesOrder', 'U');") is int;
#endif
if (Environment.GetEnvironmentVariable("MYWHMS_INVENTORY_RESTART") == "1")
{
    InventoryDocumentContracts.ReplayAfterRestart(connectionString);
#if PURCHASING_CONTRACTS
    if (hasAmountReceipts)
        InventoryReceiptAmountContracts.ReplayAfterRestart(connectionString);
    if (hasPurchasing)
        PurchaseWorkflowContracts.ReplayAfterRestart(connectionString);
#endif
#if SALES_CONTRACTS
    if (hasSales)
        SalesWorkflowContracts.ReplayAfterRestart(connectionString);
#endif
#if TRANSFER_CONTRACTS
    TransferWorkflowContracts.ReplayAfterRestart(connectionString);
#endif
#if ADJUSTMENT_CONTRACTS
    AdjustmentWorkflowContracts.ReplayAfterRestart(connectionString);
#endif
#if COUNT_CONTRACTS
    StockCountWorkflowContracts.ReplayAfterRestart(connectionString);
#endif
    return;
}

#if PURCHASING_CONTRACTS
if (hasPurchasing)
    PurchaseWorkflowContracts.RunBeforeHistory(connectionString);
#endif
HistoricalInventoryContracts.Run(connectionString);
InventoryValuationContracts.Run(connectionString);
InventoryReservationContracts.Run(connectionString);
NegativeStockContracts.Run(connectionString);
InventoryDocumentContracts.Run(connectionString);
if (hardening == "fresh")
{
    InventoryHardeningContracts.Run(connectionString, hardening);
    InventoryBindingContracts.Run(connectionString, baseline: false);
}
#if PURCHASING_CONTRACTS
if (hasAmountReceipts)
    InventoryReceiptAmountContracts.Run(connectionString);
if (hasPurchasing)
    PurchaseWorkflowContracts.Run(connectionString);
#endif
#if SALES_CONTRACTS
if (hasSales)
    SalesWorkflowContracts.Run(connectionString);
#endif
#if TRANSFER_CONTRACTS
TransferWorkflowContracts.Run(connectionString);
TransferConcurrencyContracts.Run(connectionString);
#endif
#if ADJUSTMENT_CONTRACTS
AdjustmentWorkflowContracts.Run(connectionString);
#endif
#if COUNT_CONTRACTS
StockCountWorkflowContracts.Run(connectionString);
#endif
using var observer = OpenConnection(connectionString);
var first = CreateWarehouse(observer, "Quantity Fixture A");
var second = CreateWarehouse(observer, "Quantity Fixture B");
var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Quantity Fixture Base');")!;
var alternateUnit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Quantity Fixture Alternate');")!;
var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Quantity Fixture Group');")!;
var product = CreateProduct(observer, "QTY-FIXTURE", unit, group);
var limitProduct = CreateProduct(observer, "QTY-LIMIT", unit, group);
var raceProduct = CreateProduct(observer, "QTY-RACE", unit, group);
var service = CreateProduct(observer, "QTY-NONPHYSICAL", unit, group, physical: false);
var userId = CreateUser(observer, "quantity-fixture");
AddGrant(observer, userId, first);
AddGrant(observer, userId, second);
var posting = new QuantityPosting(new InventoryFixtureContext(Principal(userId), WarehousePermissionKeys.Post));
const decimal largestQuantity = 9999999999999.999999m;
var documentDate = new DateOnly(2026, 12, 7);

QuantityMovement Move(long line, int warehouse, decimal quantity) => new(line, warehouse, product, unit, quantity);
QuantityPost Request(long document, params QuantityMovement[] movements) =>
    new(Guid.NewGuid(), "QuantityFixture", document, documentDate, movements.Select(WithZeroAcquisitionCost).ToArray());

var receive = Request(1, Move(1, first, 7.654321m), Move(2, first, 2.345679m), Move(3, second, 4.000001m));
// LocalDB and the .NET clock can have different resolution on the same laptop.
const string sqlUtcFormat = "yyyy-MM-ddTHH:mm:ss.fffffff";
var before = TimeProvider.System.GetUtcNow().ToString(sqlUtcFormat, CultureInfo.InvariantCulture);
Check("02A-LEDGER-01 first submission posts one operation",
    Commit(receive) == new QuantityPostResult(receive.OperationId, false));
var afterReceive = TimeProvider.System.GetUtcNow().ToString(sqlUtcFormat, CultureInfo.InvariantCulture);
CheckBalance(observer, first, product, unit, 10m);
CheckBalance(observer, second, product, unit, 4.000001m);
Check("02A-LEDGER-01 all three authoritative ledger deltas match the source lines",
    LedgerRows(observer, receive) == 3 &&
    LedgerDelta(observer, receive, 1, first, product, unit) == 7.654321m &&
    LedgerDelta(observer, receive, 2, first, product, unit) == 2.345679m &&
    LedgerDelta(observer, receive, 3, second, product, unit) == 4.000001m);
Check("02A-LEDGER-02 operation stores document identity, source date, local business date, UTC audit time and VND",
    Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryOperation
        WHERE OperationId = @Operation AND DocumentType = 'QuantityFixture' AND DocumentId = 1
          AND DocumentDate = DATEFROMPARTS(2026, 12, 7)
          AND BusinessDate = CONVERT(date, DATEADD(hour, 7, PostedAtUtc))
          AND PostedAtUtc BETWEEN CONVERT(datetime2, @Before, 126) AND CONVERT(datetime2, @After, 126) AND BaseCurrency = 'VND';
        """, ("@Operation", receive.OperationId), ("@Before", before), ("@After", afterReceive)) is 1);

var issue = Request(2, Move(1, first, -10m), Move(2, second, -1.234567m));
Commit(issue);
CheckBalance(observer, first, product, unit, 0m);
CheckBalance(observer, second, product, unit, 2.765434m);
Check("02A-LEDGER-01 zero balance retains first warehouse's movement history",
    Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryLedger WHERE WarehouseId = @Warehouse AND ProductId = @Product;
        """, ("@Warehouse", first), ("@Product", product)) is 3);

// A lost acknowledgment is retried from a fresh connection after a subsequent stock change.
Check("02A-IDEMP-01 order-independent replay preserves the original operation identity",
    Commit(receive with { Movements = receive.Movements.Reverse().ToArray() }) ==
    new QuantityPostResult(receive.OperationId, true));
foreach (var changed in new[]
{
    receive with { Movements = [WithZeroAcquisitionCost(Move(1, first, 7.654320m)), receive.Movements[1], receive.Movements[2]] },
    receive with { DocumentDate = documentDate.AddDays(1) },
    receive with { DocumentId = 100 },
    receive with { OperationId = Guid.NewGuid() }
})
    Reject("02A-IDEMP-02 conflicting replay", "InventoryReplayConflict", () => Commit(changed));
Check("02A-IDEMP-02 conflicting or equivalent replays preserve the original three rows and one document operation",
    LedgerRows(observer, receive) == 3 &&
    Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryOperation WHERE DocumentType = 'QuantityFixture' AND DocumentId = 1;
        """) is 1);
CheckBalance(observer, first, product, unit, 0m);
CheckBalance(observer, second, product, unit, 2.765434m);

foreach (var sql in new[]
{
    "UPDATE dbo.InventoryLedger SET QuantityDelta = 42 WHERE OperationId = @Operation AND LineId = 1;",
    "DELETE dbo.InventoryLedger WHERE OperationId = @Operation AND LineId = 1;"
})
    RejectSql("02A-LEDGER-02 direct ledger mutation", 51030,
        () => Execute(observer, sql, ("@Operation", receive.OperationId)));
RejectSql("02A-LEDGER-02 direct business date rewrite", 51030, () => Execute(observer, """
    UPDATE dbo.InventoryOperation SET BusinessDate = '20000101' WHERE OperationId = @Operation;
    """, ("@Operation", receive.OperationId)));
RejectSql("02A-LEDGER-02 direct operation deletion", 51030, () => Execute(observer, """
    DELETE dbo.InventoryOperation WHERE OperationId = @Operation;
    """, ("@Operation", receive.OperationId)));
Check("02A-LEDGER-02 immutable source quantity remains intact",
    LedgerRows(observer, receive) == 3 && LedgerDelta(observer, receive, 1, first, product, unit) == 7.654321m);

var boundary = Request(3, new QuantityMovement(1, first, limitProduct, unit, largestQuantity));
Commit(boundary);
CheckBalance(observer, first, limitProduct, unit, 9999999999999.999999m);
Check("02A-LEDGER-03 largest decimal(19,6) delta persists exactly",
    LedgerDelta(observer, boundary, 1, first, limitProduct, unit) == 9999999999999.999999m);
var overflow = Request(4, new QuantityMovement(1, first, limitProduct, unit, 0.000001m));
RejectAndCheckAbsent("02A-LEDGER-03 positive balance overflow", "InventoryQuantityOverflow", overflow);
Commit(Request(5, new QuantityMovement(1, first, limitProduct, unit, -largestQuantity)));
CheckBalance(observer, first, limitProduct, unit, 0m);
RejectAndCheckAbsent("02A-LEDGER-03 out-of-range movement", "InvalidQuantityPost",
    Request(6, Move(1, first, 10000000000000m)));
RejectAndCheckAbsent("02A-LEDGER-03 sub-scale movement", "InvalidQuantityPost",
    Request(7, Move(1, first, 1.0000001m)));
RejectAndCheckAbsent("02A-LEDGER-03 zero movement", "InvalidQuantityPost",
    Request(8, Move(1, first, 0m)));
RejectAndCheckAbsent("02A-LEDGER-03 duplicate line identity", "InvalidQuantityPost",
    Request(9, Move(1, first, 1m), Move(1, second, 1m)));
RejectAndCheckAbsent("02A-LEDGER-04 mismatched base UOM", "InventoryBaseUnitMismatch",
    Request(10, new QuantityMovement(1, first, product, alternateUnit, 1m)));
RejectAndCheckAbsent("02A-LEDGER-04 non-physical product", "ProductNotPhysical",
    Request(11, new QuantityMovement(1, first, service, unit, 1m)));
RejectAndCheckAbsent("02A-LEDGER-04 individually affordable lines oversell in aggregate", "InsufficientOnHand",
    Request(12, Move(1, second, -2m), Move(2, second, -2m)));
CheckBalance(observer, second, product, unit, 2.765434m);

var aborted = Request(13, Move(1, first, 10m), Move(2, second, -2m));
Execute(observer, "CREATE TABLE dbo.InventoryContractDependent (DocumentId bigint NOT NULL PRIMARY KEY);");
using (var writer = OpenConnection(connectionString))
using (var work = BusinessUnitOfWork.Begin(writer))
{
    Execute(writer, "INSERT dbo.InventoryContractDependent (DocumentId) VALUES (13);");
    posting.Post(work, aborted);
    Check("02A-TXN-01 both ledger rows and the dependent write exist in the active transaction",
        LedgerRows(writer, aborted) == 2 &&
        Execute(writer, "SELECT COUNT(*) FROM dbo.InventoryContractDependent WHERE DocumentId = 13;") is 1);
    CheckBalance(writer, first, product, unit, 10m);
    CheckBalance(writer, second, product, unit, 0.765434m);
    RejectSql("02A-TXN-01 fault after the projection and dependent write", 51092,
        () => Execute(writer, "THROW 51092, 'Injected inventory fixture failure', 1;"));
}
CheckAbsent(observer, aborted, "02A-TXN-01 rollback");
Check("02A-TXN-01 rollback removes the dependent write",
    Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryContractDependent WHERE DocumentId = 13;") is 0);
CheckBalance(observer, first, product, unit, 0m);
CheckBalance(observer, second, product, unit, 2.765434m);
Check("02A-TXN-01 retry after rollback is a new successful post", !Commit(aborted).Replayed);
CheckBalance(observer, first, product, unit, 10m);
CheckBalance(observer, second, product, unit, 0.765434m);

// Force a projection write to fail after the service has inserted the operation and ledger.
var partial = Request(21, Move(1, first, 1m), Move(2, second, 9m));
Execute(observer, """
    ALTER TABLE dbo.InventoryBalance ADD CONSTRAINT CK_InventoryContractFault CHECK (OnHandQuantity <> 9.765434);
    """);
try
{
    using var writer = OpenConnection(connectionString);
    Execute(writer, "SET XACT_ABORT OFF;");
    using var work = BusinessUnitOfWork.Begin(writer);
    Execute(writer, "INSERT dbo.InventoryContractDependent (DocumentId) VALUES (21);");
    RejectSql("02A-TXN-02 fault during projection write", 547, () => posting.Post(work, partial));
    Check("02A-TXN-02 caller transaction remains committable after constraint rejection",
        Execute(writer, "SELECT CAST(XACT_STATE() AS int);") is 1);
    work.Commit();
    Check("02A-TXN-02 caller commits only the dependent write",
        Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryContractDependent WHERE DocumentId = 21;") is 1);
    CheckAbsent(observer, partial, "02A-TXN-02 rollback of failed posting");
    CheckBalance(observer, first, product, unit, 10m);
    CheckBalance(observer, second, product, unit, 0.765434m);
}
finally
{
    Execute(observer, "ALTER TABLE dbo.InventoryBalance DROP CONSTRAINT CK_InventoryContractFault;");
}
Execute(observer, "DROP TABLE dbo.InventoryContractDependent;");

QuantityMovement RaceMove(decimal quantity) => new(1, first, raceProduct, unit, quantity);
var initialWriter = Request(14, RaceMove(2.000001m));
var concurrentInsert = Request(15, RaceMove(3.000001m));
Check("02A-CONC-01 target starts with no projection row", Balance(observer, first, raceProduct, unit) is null);
var firstInsert = await Race("02A-CONC-01 concurrent first balance write", initialWriter, concurrentInsert);
Check("02A-CONC-01 both concurrent receipts commit",
    firstInsert.Result == new QuantityPostResult(concurrentInsert.OperationId, false) &&
    LedgerRows(observer, initialWriter) == 1 && LedgerRows(observer, concurrentInsert) == 1);
CheckBalance(observer, first, raceProduct, unit, 5.000002m);

var winningIssue = Request(16, RaceMove(-4m));
var losingIssue = Request(17, RaceMove(-2m));
var oversell = await Race("02A-CONC-02 competing stock issue", winningIssue, losingIssue);
Check("02A-CONC-02 blocked issue checks stock again and rejects the oversell", oversell.Code == "InsufficientOnHand");
CheckAbsent(observer, losingIssue, "02A-CONC-02 rejected issue");
Check("02A-CONC-02 winning issue persists exactly once", LedgerRows(observer, winningIssue) == 1);
CheckBalance(observer, first, raceProduct, unit, 1.000002m);

var sameOperation = Request(18, RaceMove(0.250000m));
var simultaneousRetry = await Race("02A-CONC-03 duplicate operation on separate sessions", sameOperation, sameOperation);
Check("02A-CONC-03 waiting retry reports replay and records a single movement",
    simultaneousRetry.Result == new QuantityPostResult(sameOperation.OperationId, true) &&
    LedgerRows(observer, sameOperation) == 1);
CheckBalance(observer, first, raceProduct, unit, 1.250002m);

var noPost = new QuantityPosting(new InventoryFixtureContext(Principal(userId), WarehousePermissionKeys.View));
var noPermission = Request(19, Move(1, first, 1m));
Reject("02A-SEC-01 scoped user without Warehouse:Post", "AccessDenied", () => Commit(noPermission, noPost));
CheckAbsent(observer, noPermission, "02A-SEC-01 denied permission");
Reject("02A-SEC-01 replay still requires Warehouse:Post", "AccessDenied", () => Commit(receive, noPost));
Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @UserId AND WarehouseId = @Warehouse;",
    ("@UserId", userId), ("@Warehouse", second));
RejectAndCheckAbsent("02A-SEC-02 mixed warehouse scope", "WarehouseScopeDenied",
    Request(20, Move(1, first, 1m), Move(2, second, 1m)));
Reject("02A-SEC-02 revoked scope also denies replay", "WarehouseScopeDenied", () => Commit(receive));

var secondUser = CreateUser(observer, "quantity-fixture-second-warehouse");
AddGrant(observer, secondUser, second);
var secondWarehousePosting = new QuantityPosting(
    new InventoryFixtureContext(Principal(secondUser), WarehousePermissionKeys.Post));
var alteredReplay = sameOperation with { Movements = [new QuantityMovement(1, second, raceProduct, unit, 0.25m, AcquisitionUnitCost: 0m)] };
Reject("02A-SEC-03 altered operation replay still requires scope over stored movements", "WarehouseScopeDenied",
    () => Commit(alteredReplay, secondWarehousePosting));
Reject("02A-SEC-03 alternate operation ID still requires scope over the stored document", "WarehouseScopeDenied",
    () => Commit(alteredReplay with { OperationId = Guid.NewGuid() }, secondWarehousePosting));
Check("02A-SEC-03 denied conflicts leave the original posting intact and no balance at the supplied warehouse",
    LedgerRows(observer, sameOperation) == 1 && Balance(observer, second, raceProduct, unit) is null);

CheckBalance(observer, first, product, unit, 10m);
CheckBalance(observer, second, product, unit, 0.765434m);
CheckBalance(observer, first, raceProduct, unit, 1.250002m);

Check("02A-LEDGER-01 independent SQL sum matches every projection quantity and base UOM",
    Execute(observer, """
        WITH totals AS (
            SELECT WarehouseId, ProductId, BaseUnitMeasureId, SUM(QuantityDelta) AS Quantity
            FROM dbo.InventoryLedger
            WHERE ProductId IN (@Product, @LimitProduct, @RaceProduct, @Service)
            GROUP BY WarehouseId, ProductId, BaseUnitMeasureId
        ), projections AS (
            SELECT WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity
            FROM dbo.InventoryBalance
            WHERE ProductId IN (@Product, @LimitProduct, @RaceProduct, @Service)
        )
        SELECT COUNT(*)
        FROM totals AS ledger
        FULL JOIN projections AS balance ON balance.WarehouseId = ledger.WarehouseId
            AND balance.ProductId = ledger.ProductId AND balance.BaseUnitMeasureId = ledger.BaseUnitMeasureId
        WHERE ledger.WarehouseId IS NULL OR balance.WarehouseId IS NULL OR balance.OnHandQuantity <> ledger.Quantity;
        """, ("@Product", product), ("@LimitProduct", limitProduct), ("@RaceProduct", raceProduct), ("@Service", service)) is 0);

QuantityPostResult Commit(QuantityPost request, QuantityPosting? engine = null)
{
    using var connection = OpenConnection(connectionString);
    using var work = BusinessUnitOfWork.Begin(connection);
    var result = (engine ?? posting).Post(work, request);
    work.Commit();
    return result;
}

void RejectAndCheckAbsent(string assertion, string code, QuantityPost request)
{
    Reject(assertion, code, () => Commit(request));
    CheckAbsent(observer, request, assertion);
}

async Task<(QuantityPostResult? Result, string? Code)> Race(string assertion, QuantityPost leading, QuantityPost competing)
{
    using var writer = OpenConnection(connectionString);
    using var waiter = OpenConnection(connectionString);
    var writerId = (int)Execute(writer, "SELECT CAST(@@SPID AS int);")!;
    var waiterId = (int)Execute(waiter, "SELECT CAST(@@SPID AS int);")!;
    Execute(waiter, "SET LOCK_TIMEOUT 15000;");
    using var firstWork = BusinessUnitOfWork.Begin(writer);
    Check(assertion + " leader posts while retaining its transaction", !posting.Post(firstWork, leading).Replayed);
    var pending = Task.Run(() =>
    {
        using var work = BusinessUnitOfWork.Begin(waiter);
        try
        {
            var result = posting.Post(work, competing);
            work.Commit();
            return (Result: (QuantityPostResult?)result, Code: (string?)null);
        }
        catch (ValidationError error)
        {
            return (Result: (QuantityPostResult?)null, Code: error.ErrorCode);
        }
    });
    try
    {
        var blocked = false;
        var deadline = Stopwatch.StartNew();
        while (!pending.IsCompleted && deadline.Elapsed < TimeSpan.FromSeconds(5))
        {
            blocked = Execute(observer, """
                SELECT 1 FROM sys.dm_exec_requests
                WHERE session_id = @Waiter AND blocking_session_id = @Writer AND LEFT(wait_type, 6) = 'LCK_M_';
                """, ("@Waiter", waiterId), ("@Writer", writerId)) is 1;
            if (blocked)
                break;
            await Task.Delay(20);
        }
        Check(assertion + " SQL reports a competing request waiting on the first transaction", blocked);
        firstWork.Commit();
    }
    catch
    {
        firstWork.Dispose();
        await pending;
        throw;
    }
    return await pending;
}
