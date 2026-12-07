using System.Data;
using MyWHMS.Adjustments;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.StockCounts;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class StockCountWorkflowContracts(string connectionString, IDbConnection observer, int user,
    int warehouse, int otherWarehouse, int each, int carton, int group)
{
    private const string UserName = "04c-count-operator";
    private const string Correction = "Correct physical count";
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid MixedOperation = Guid.Parse("19eac4a1-9063-4a14-b565-2026120704c1");
    private static readonly Guid Reversal = Guid.Parse("19eac4a1-9063-4a14-b565-2026120704c2");
    private static readonly Guid AuditOnly = Guid.Parse("19eac4a1-9063-4a14-b565-2026120704c3");
    private readonly InventoryFixtureContext account = Context(user);
    private long externalId = 74000000410L;

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "04C primary warehouse");
        var other = CreateWarehouse(observer, "04C other warehouse");
        var actor = CreateUser(observer, UserName);
        AddGrant(observer, actor, warehouse);
        AddGrant(observer, actor, other);
        var fixture = new StockCountWorkflowContracts(connectionString, observer, actor, warehouse, other,
            Named("UnitMeasure", "04C each"), Named("UnitMeasure", "04C case"), Named("ProductGroup", "04C stock"));
        fixture.MixedVarianceAndReversal();
        fixture.ZeroStockAndExactCost();
        fixture.MaximumCostVariance();
        fixture.AllMatchedAndUnrelatedStock();
        fixture.StaleEvenAfterCompensation();
        fixture.DeficitAndReservation();
        fixture.ConcurrentStockWriter();
        fixture.AuditRollback();
        return;

        int Named(string table, string name) => (int)Execute(observer,
            $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @Name;", ("@Name", UserName))!;
        long CountId(Guid operation) => (long)Execute(observer,
            "SELECT CountId FROM dbo.StockCountAudit WHERE OperationId = @Operation;", ("@Operation", operation))!;

        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var workflow = new StockCountWorkflow(Context(user));
        foreach (var (operation, revision, action, state, reason) in new (Guid, long, StockCountAction, InventoryDocumentState, string?)[]
        {
            (MixedOperation, 2, StockCountAction.Post, InventoryDocumentState.Posted, null),
            (Reversal, 3, StockCountAction.Reverse, InventoryDocumentState.Reversed, Correction),
            (AuditOnly, 2, StockCountAction.Post, InventoryDocumentState.Posted, null)
        })
        {
            var id = CountId(operation);
            Check($"04C-REC-01 after restart inspection recognizes historical {action} for {id}",
                workflow.Inspect(work, id, revision, action, operation, reason) == "Committed");
            Check($"04C-REC-01 after restart exact {action} restores the historical receipt for {id}",
                workflow.Change(work, id, revision, action, operation, reason) == new StockCountResult(id,
                    revision + 1, state, operation, Replayed: true));
        }
        work.Commit();
        Check("04C-REC-01 historical retries leave audit counts and audit-only stock effects unchanged",
            Execute(observer, "SELECT COUNT(*) FROM dbo.StockCountAudit WHERE CountId = @Id;", ("@Id", CountId(MixedOperation))) is 4 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.StockCountAudit WHERE CountId = @Id;", ("@Id", CountId(AuditOnly))) is 3 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation;", ("@Operation", AuditOnly)) is 0);
    }

    private void MixedVarianceAndReversal()
    {
        var gain = Product("GAIN");
        var loss = Product("LOSS");
        Move(warehouse, gain, 1m, 100m);
        Move(warehouse, gain, 2m, 0m);
        Move(warehouse, loss, 2m, 4m);
        Execute(observer, "INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Carton, 3.123456789);",
            ("@Product", loss), ("@Carton", carton));

        var draft = Save(new(gain, each, 4m), new(loss, carton, 0m));
        var confirmed = Change(draft, StockCountAction.Confirm);
        Check("04C-UOM-01 explicit zero retains the exact alternate unit and observed stock at confirmation", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockCountLine WHERE CountId = @Id AND ProductId = @Product
                AND UnitMeasureId = @Carton AND CountedQuantity = 0 AND SnapshotBaseQuantity = 0
                AND SnapshotBaseUnitMeasureId = @Each AND SnapshotFactor = 3.123456789
                AND SnapshotOnHandQuantity = 2 AND SnapshotInventoryValue = 8 AND SnapshotLedgerId > 0;
            """, ("@Id", draft.Id), ("@Product", loss), ("@Carton", carton), ("@Each", each)) is 1);
        Execute(observer, "DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Carton;",
            ("@Product", loss), ("@Carton", carton));
        var posted = Change(confirmed, StockCountAction.Post, MixedOperation);
        Check("04C-VAL-01 mixed stock count posts one typed operation with both exact signed values",
            posted.State == InventoryDocumentState.Posted && Movement(MixedOperation, gain, 1m, 33.333333m, "StockCountVariance") &&
            Movement(MixedOperation, loss, -2m, -8m, "StockCountVariance"));
        AssertBalance(gain, 4m, 133.333333m);
        AssertBalance(loss, 0m, 0m);
        var adjustments = new StockAdjustmentWorkflow(account);
        var later = Commit(work => adjustments.Save(work, null, null, StockAdjustmentKind.Positive, Date, null, null,
            [new(warehouse, gain, each, 1m, 2m)]));
        later = Commit(work => adjustments.Change(work, later.Id, later.Revision, StockAdjustmentAction.Confirm));
        later = Commit(work => adjustments.Change(work, later.Id, later.Revision, StockAdjustmentAction.Post, Guid.NewGuid()));
        Reject("04C-REV-02 later effective movement on either key blocks whole count reversal", "InventoryReversalNotLatest", () =>
            Change(posted, StockCountAction.Reverse, Reversal, Correction));
        Check("04C-REV-02 rejected compensation writes no operation", !HasStockOperation(Reversal));
        Commit(work => adjustments.Change(work, later.Id, later.Revision, StockAdjustmentAction.Reverse, Guid.NewGuid(), Correction));
        var reversal = Change(posted, StockCountAction.Reverse, Reversal, "  " + Correction + "  ");
        Check("04C-REV-01 reversal is one linked exact compensation for both signs", reversal.State == InventoryDocumentState.Reversed &&
            Movement(Reversal, gain, -1m, -33.333333m, "InventoryReversal") && Movement(Reversal, loss, 2m, 8m, "InventoryReversal"));
        AssertBalance(gain, 3m, 100m);
        AssertBalance(loss, 2m, 8m);
        Check("04C-AUD-01 every transition records the authenticated actor and both committed stock operations", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockCountAudit WHERE CountId = @Id AND ActorUserId = @Actor
                AND (Revision IN (1, 2) OR OperationId IN (@Post, @Reverse));
            """, ("@Id", draft.Id), ("@Actor", user), ("@Post", MixedOperation), ("@Reverse", Reversal)) is 4);
    }

    private void ZeroStockAndExactCost()
    {
        var missingPrice = Product("PRICE");
        var zeroPrice = Product("ZERO-PRICE");
        var draft = Save(new StockCountDraftLine(missingPrice, each, 2m));
        Reject("04C-VAL-02 increase at zero book stock requires explicit price", "InventoryAcquisitionCostRequired", () =>
            Change(draft, StockCountAction.Confirm));
        Check("04C-TXN-01 failed confirmation leaves no captured movement facts", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockCountLine WHERE CountId = @Id AND SnapshotOnHandQuantity IS NULL
                AND SnapshotBaseQuantity IS NULL AND SnapshotLedgerId IS NULL;
            """, ("@Id", draft.Id)) is 1);
        var explicitDraft = Commit(work => new StockCountWorkflow(account).Save(work, draft.Id, draft.Revision, warehouse,
            Date, [new(missingPrice, each, 2m, 1.234567m), new(zeroPrice, each, 1m, 0m)]));
        Change(Change(explicitDraft, StockCountAction.Confirm), StockCountAction.Post, Guid.NewGuid());
        AssertBalance(missingPrice, 2m, 2.469134m);
        AssertBalance(zeroPrice, 1m, 0m);
    }

    private void MaximumCostVariance()
    {
        var product = Product("MAX-COST");
        const decimal maxCost = 9999999999999.999999m;
        Move(warehouse, product, 1m, maxCost);
        var counted = Change(Save(new StockCountDraftLine(product, each, 1.000001m)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        Change(counted, StockCountAction.Post, operation);
        Check("04C-VAL-03 count keeps exact rounded value alongside the supported original average", Movement(operation,
            product, 0.000001m, 10000000m, "StockCountVariance") && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Operation AND UnitCost = @Cost;
                """, ("@Operation", operation), ("@Cost", maxCost)) is 1);
        AssertBalance(product, 1.000001m, maxCost + 10000000m);
    }

    private void AllMatchedAndUnrelatedStock()
    {
        var product = Product("MATCH");
        Move(warehouse, product, 2m, 3m);
        var confirmed = Change(Save(new StockCountDraftLine(product, each, 2m)), StockCountAction.Confirm);
        Move(otherWarehouse, product, 1m, 3m);
        var posted = Change(confirmed, StockCountAction.Post, AuditOnly);
        Check("04C-QTY-01 audit-only posting succeeds after unrelated movement and has no inventory operation", posted.State == InventoryDocumentState.Posted &&
            !HasStockOperation(AuditOnly) && Execute(observer, """
                SELECT COUNT(*) FROM dbo.StockCount AS count
                JOIN dbo.StockCountAudit AS audit ON audit.CountId = count.Id
                WHERE count.Id = @Id AND count.VarianceDocumentId IS NULL AND audit.OperationId = @Operation AND audit.BusinessDate IS NOT NULL;
                """, ("@Id", confirmed.Id), ("@Operation", AuditOnly)) is 1);
        AssertBalance(product, 2m, 6m);
        Reject("04C-STATE-01 a matched count has no stock reversal", "StockCountNoVariance", () =>
            Change(posted, StockCountAction.Reverse, Guid.NewGuid(), Correction));
        Check("04C-SEC-01 audit-only operation GUID cannot become a physical stock operation", RejectReusedStockId(product));

        bool RejectReusedStockId(int item)
        {
            try { Move(warehouse, item, 1m, 3m, operationId: AuditOnly); }
            catch (ValidationError) { return !HasStockOperation(AuditOnly); }
            catch (Microsoft.Data.SqlClient.SqlException ex) when (ex.Number is >= 50000 and < 60000)
            { return !HasStockOperation(AuditOnly); }
            return false;
        }
    }

    private void StaleEvenAfterCompensation()
    {
        var stale = Product("STALE-MATCHED");
        var unaffected = Product("STALE-OTHER");
        Move(warehouse, stale, 3m, 5m);
        Move(warehouse, unaffected, 1m, 7m);
        var confirmed = Change(Save(new(stale, each, 3m), new(unaffected, each, 2m)), StockCountAction.Confirm);
        var service = new StockAdjustmentWorkflow(account);
        var adjustment = Commit(work => service.Save(work, null, null, StockAdjustmentKind.Negative, Date, null, null,
            [new(warehouse, stale, each, 1m)]));
        adjustment = Commit(work => service.Change(work, adjustment.Id, adjustment.Revision, StockAdjustmentAction.Confirm));
        adjustment = Commit(work => service.Change(work, adjustment.Id, adjustment.Revision, StockAdjustmentAction.Post, Guid.NewGuid()));
        Commit(work => service.Change(work, adjustment.Id, adjustment.Revision, StockAdjustmentAction.Reverse, Guid.NewGuid(), Correction));
        AssertBalance(stale, 3m, 15m);
        var countOp = Guid.NewGuid();
        Reject("04C-CONC-01 compensated movement on a zero-variance line makes the entire count stale", "StockCountSnapshotStale", () =>
            Change(confirmed, StockCountAction.Post, countOp));
        Check("04C-CONC-01 stale count has no stock operation and remains confirmed", !HasStockOperation(countOp) && Execute(observer,
            "SELECT COUNT(*) FROM dbo.StockCount WHERE Id = @Id AND State = 2 AND Revision = 2;", ("@Id", confirmed.Id)) is 1);
        AssertBalance(unaffected, 1m, 7m);
    }

    private void DeficitAndReservation()
    {
        var overdrawn = Product("DEFICIT");
        Move(warehouse, overdrawn, 1m, 5m);
        Commit(work => new NegativeStockPolicy(account).Set(work, warehouse, overdrawn, true, "04C test deficit"));
        Move(warehouse, overdrawn, -2m, null, "NegativeAdjustment", "Fixture count deficit");
        var draft = Save(new StockCountDraftLine(overdrawn, each, 0m));
        Reject("04C-NEG-01 confirmation awaits correction of an open deficit", "StockCountDeficit", () => Change(draft, StockCountAction.Confirm));
        AssertBalance(overdrawn, -1m, -5m);

        var reserved = Product("RESERVED");
        Move(warehouse, reserved, 4m, 5m);
        var confirmed = Change(Save(new StockCountDraftLine(reserved, each, 2m)), StockCountAction.Confirm);
        Commit(work => new InventoryReservations(account).Confirm(work, 74000000100L, [new(1, warehouse, reserved, each, 3m)]));
        var operation = Guid.NewGuid();
        Reject("04C-QTY-01 posting respects current reservations even without a newer movement", "ReservedStockProtected", () =>
            Change(confirmed, StockCountAction.Post, operation));
        Check("04C-TXN-01 reservation failure writes no stock operation", !HasStockOperation(operation));
        Commit(work => new InventoryReservations(account).Release(work, 74000000100L, ReservationRelease.Cancel));
        Change(confirmed, StockCountAction.Post, operation);
        AssertBalance(reserved, 2m, 10m);
    }

    private void ConcurrentStockWriter()
    {
        var product = Product("CONCURRENT");
        Move(warehouse, product, 1m, 5m);
        var count = Change(Save(new StockCountDraftLine(product, each, 2m)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        using var first = OpenConnection(connectionString);
        var firstSession = (int)Execute(first, "SELECT CONVERT(int, @@SPID);")!;
        using var writer = BusinessUnitOfWork.Begin(first);
        new QuantityPosting(account).Post(writer, new(Guid.NewGuid(), "GoodsReceive", ++externalId, Date,
            [new(1, warehouse, product, each, 1m, AcquisitionUnitCost: 5m)]));

        using var ready = new ManualResetEventSlim();
        int secondSession = 0;
        var posting = Task.Run(() =>
        {
            using var second = OpenConnection(connectionString);
            secondSession = (int)Execute(second, "SELECT CONVERT(int, @@SPID);")!;
            ready.Set();
            using var work = BusinessUnitOfWork.Begin(second);
            try { new StockCountWorkflow(account).Change(work, count.Id, count.Revision, StockCountAction.Post, operation); }
            catch (ValidationError error) { return error.ErrorCode; }
            work.Commit();
            return null;
        });
        if (!ready.Wait(TimeSpan.FromSeconds(10)))
            throw new TimeoutException("The count session did not connect.");
        var waiting = SpinWait.SpinUntil(() => Execute(observer, """
            SELECT COUNT(*) FROM sys.dm_exec_requests WHERE session_id = @Second AND blocking_session_id = @First;
            """, ("@Second", secondSession), ("@First", firstSession)) is 1, TimeSpan.FromSeconds(5));
        writer.Commit();
        Check("04C-CONC-02 count post waits behind the stock writer", waiting);
        if (!posting.Wait(TimeSpan.FromSeconds(15)))
            throw new TimeoutException("The count session did not settle after the stock writer committed.");
        Check("04C-CONC-02 after the committed movement, the count rejects stale data and writes no stock operation",
            posting.Result == "StockCountSnapshotStale" && !HasStockOperation(operation));
        AssertBalance(product, 2m, 10m);
    }

    private void AuditRollback()
    {
        var product = Product("ROLLBACK");
        var count = Change(Save(new StockCountDraftLine(product, each, 1m, 7m)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        Execute(observer, FormattableString.Invariant($"""
            ALTER TABLE dbo.StockCountAudit ADD CONSTRAINT CK_StockCountFixtureFault CHECK (CountId <> {count.Id} OR Action <> 'Post');
            """));
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            RejectSql("04C-TXN-02 forced count audit failure", 547, () => new StockCountWorkflow(account).Change(work,
                count.Id, count.Revision, StockCountAction.Post, operation));
            Check("04C-TXN-02 caller can commit without a staged count movement", Execute(writer,
                "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Op;", ("@Op", operation)) is 0);
            work.Commit();
        }
        finally { Execute(observer, "ALTER TABLE dbo.StockCountAudit DROP CONSTRAINT CK_StockCountFixtureFault;"); }
        Check("04C-TXN-02 failed audit leaves no physical stock", Balance(observer, warehouse, product, each) is null);
        Change(count, StockCountAction.Post, operation);
        Check("04C-TXN-02 exact retry commits one signed count movement", Movement(operation, product, 1m, 7m, "StockCountVariance"));
    }

    private static InventoryFixtureContext Context(int actor) => new(Principal(actor), WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Cancel,
        WarehousePermissionKeys.Post, WarehousePermissionKeys.Reverse, WarehousePermissionKeys.ManageNegativeStock,
        WarehousePermissionKeys.PostNegativeStock);

    private int Product(string suffix) => CreateProduct(observer, "04C-" + suffix, each, group);

    private StockCountResult Save(params StockCountDraftLine[] lines) => Commit(work =>
        new StockCountWorkflow(account).Save(work, null, null, warehouse, Date, lines));

    private StockCountResult Change(StockCountResult count, StockCountAction action, Guid? operation = null, string? reason = null) =>
        Commit(work => new StockCountWorkflow(account).Change(work, count.Id, count.Revision, action, operation, reason));

    private void Move(int location, int product, decimal quantity, decimal? cost, string type = "GoodsReceive",
        string? reason = null, Guid? operationId = null) => Commit(work => new QuantityPosting(account).Post(work,
        new(operationId ?? Guid.NewGuid(), type, ++externalId, Date, [new(1, location, product, each, quantity, AcquisitionUnitCost: cost)], reason)));

    private bool HasStockOperation(Guid operation) => Execute(observer,
        "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation;", ("@Operation", operation)) is 1;

    private bool Movement(Guid operation, int product, decimal quantity, decimal value, string type) => Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryLedger AS line JOIN dbo.InventoryOperation AS operation ON operation.OperationId = line.OperationId
        WHERE operation.OperationId = @Operation AND operation.DocumentType = @Type AND line.WarehouseId = @Warehouse
            AND line.ProductId = @Product AND line.QuantityDelta = @Quantity AND line.ValueDelta = @Value;
        """, ("@Operation", operation), ("@Type", type), ("@Warehouse", warehouse), ("@Product", product),
        ("@Quantity", quantity), ("@Value", value)) is 1;

    private void AssertBalance(int product, decimal quantity, decimal value) => Check(
        $"04C-VAL stock balance product {product}, quantity {quantity}, value {value}", Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryBalance WHERE WarehouseId = @Warehouse AND ProductId = @Product
            AND OnHandQuantity = @Quantity AND InventoryValue = @Value;
        """, ("@Warehouse", warehouse), ("@Product", product), ("@Quantity", quantity), ("@Value", value)) is 1);

    private T Commit<T>(Func<IUnitOfWork, T> command)
    {
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var result = command(work);
        work.Commit();
        return result;
    }

    private void Commit(Action<IUnitOfWork> command) => Commit(work => { command(work); return true; });
}
