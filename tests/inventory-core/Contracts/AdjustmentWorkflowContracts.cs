using System.Data;
using System.Globalization;
using MyWHMS.Adjustments;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class AdjustmentWorkflowContracts(string connectionString, IDbConnection observer, int user,
    int warehouse, int other, int each, int carton, int group)
{
    private const string UserName = "04b-stock-adjustment";
    private const string ReverseReason = "Correct counted quantity";
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid Original = Guid.Parse("315ff679-74ac-431a-8ca5-2026120704b1");
    private static readonly Guid Compensation = Guid.Parse("315ff679-74ac-431a-8ca5-2026120704b2");
    private readonly InventoryFixtureContext account = Context(user);

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "04B primary warehouse");
        var other = CreateWarehouse(observer, "04B secondary warehouse");
        var actor = CreateUser(observer, UserName);
        AddGrant(observer, actor, warehouse);
        AddGrant(observer, actor, other);
        int each = InsertName("UnitMeasure", "04B each"), carton = InsertName("UnitMeasure", "04B carton");
        var fixture = new AdjustmentWorkflowContracts(connectionString, observer, actor, warehouse, other,
            each, carton, InsertName("ProductGroup", "04B physical"));
        fixture.ExactPositiveAndReversal();
        fixture.DeficitAndScrapPolicy();
        fixture.ScopeAndRollback();
        fixture.CompetingScrap();
        fixture.AuditSurvivesAccountRemoval();
        return;

        int InsertName(string table, string name) => (int)Execute(observer,
            $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var actor = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @User;", ("@User", UserName))!;
        var id = (long)Execute(observer, "SELECT DocumentId FROM dbo.InventoryOperation WHERE OperationId = @Op;", ("@Op", Original))!;
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var service = new StockAdjustmentWorkflow(Context(actor));
        Check("04B-REC-01 restart inspects and replays original post after reversal", service.Inspect(work, id, 2,
            StockAdjustmentAction.Post, Original) == "Committed" && service.Change(work, id, 2, StockAdjustmentAction.Post, Original)
            == new InventoryDocumentResult(id, 3, InventoryDocumentState.Posted, Original, Replayed: true));
        Check("04B-REC-01 restart replays original reversal with normalized reason", service.Change(work, id, 3,
            StockAdjustmentAction.Reverse, Compensation, "  " + ReverseReason + "  ")
            == new InventoryDocumentResult(id, 4, InventoryDocumentState.Reversed, Compensation, Replayed: true));
        work.Commit();
        Check("04B-REC-01 restart leaves one audit for each transition", AuditCount(observer, id) == 4);
    }

    private void ExactPositiveAndReversal()
    {
        const string sqlUtcFormat = "yyyy-MM-ddTHH:mm:ss.fffffff";
        var auditStart = TimeProvider.System.GetUtcNow().ToString(sqlUtcFormat, CultureInfo.InvariantCulture);
        var product = Product("EXACT");
        Execute(observer, "INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Carton, 3);",
            ("@Product", product), ("@Carton", carton));
        var draft = Save(StockAdjustmentKind.Positive, null, "  Correction note  ",
            new(warehouse, product, carton, 2m, 0.123456m), new(other, product, each, 1m, 0m));
        RejectValidation("04B-STATE-01 a draft cannot post", () => Change(draft, StockAdjustmentAction.Post, Guid.NewGuid()));
        var missingPrice = Save(StockAdjustmentKind.Positive, null, null, new StockAdjustmentDraftLine(warehouse, product, each, 1m));
        RejectValidation("04B-VAL-01 positive adjustment needs explicit base-unit cost", () => Change(missingPrice, StockAdjustmentAction.Confirm));
        var confirmed = Change(draft, StockAdjustmentAction.Confirm);
        Execute(observer, "DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Carton;",
            ("@Product", product), ("@Carton", carton));
        var posted = Change(confirmed, StockAdjustmentAction.Post, Original);
        Check("04B-VAL-01 original positive adjustment applies both exact signed quantities and values",
            Movement(Original, "PositiveAdjustment", warehouse, 6m, 0.740736m) &&
            Movement(Original, "PositiveAdjustment", other, 1m, 0m));
        Check("04B-UOM-01 frozen alternate unit and base cost persist", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = @Id AND WarehouseId = @Warehouse
                AND UnitMeasureId = @Carton AND SnapshotFactor = 3 AND SnapshotBaseQuantity = 6
                AND AcquisitionUnitCost = 0.123456;
            """, ("@Id", draft.Id), ("@Warehouse", warehouse), ("@Carton", carton)) is 1);
        AssertBalance(warehouse, product, 6m, 0.740736m);
        var reversed = Change(posted, StockAdjustmentAction.Reverse, Compensation, ReverseReason);
        Check("04B-REV-01 whole adjustment reversal exactly removes both receipt movements", reversed.State == InventoryDocumentState.Reversed &&
            Movement(Compensation, "InventoryReversal", warehouse, -6m, -0.740736m) &&
            Movement(Compensation, "InventoryReversal", other, -1m, 0m));
        AssertBalance(warehouse, product, 0m, 0m);
        Check("04B-AUD-01 source kind, sequence and normalized reason persist", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockAdjustment WHERE DocumentId = @Id AND Kind = 1 AND Number LIKE 'PADJ%'
                AND Reason = N'Correction note';
            """, ("@Id", draft.Id)) is 1);
        var auditEnd = TimeProvider.System.GetUtcNow().ToString(sqlUtcFormat, CultureInfo.InvariantCulture);
        Check("04B-AUD-01 all four transition audits record the authenticated actor", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockAdjustmentAudit WHERE DocumentId = @Id AND ActorUserId = @Actor
                AND OccurredAtUtc BETWEEN CONVERT(datetime2, @Before, 126) AND CONVERT(datetime2, @After, 126);
            """, ("@Id", draft.Id), ("@Actor", user), ("@Before", auditStart), ("@After", auditEnd)) is 4);
        Check("04B-IDEMP-01 replay preserves original historical post revision and all audit rows", Change(confirmed,
            StockAdjustmentAction.Post, Original) == posted with { Replayed = true } && AuditCount(observer, draft.Id) == 4);

        var evenLower = PostPositive(Product("EVEN-LOWER"), 0.5m, 0.000001m);
        var evenUpper = PostPositive(Product("EVEN-UPPER"), 1.5m, 0.000001m);
        Check("04B-VAL-01 positive adjustment rounds both half-micro ties to even",
            Movement(evenLower.OperationId!.Value, "PositiveAdjustment", warehouse, 0.5m, 0m) &&
            Movement(evenUpper.OperationId!.Value, "PositiveAdjustment", warehouse, 1.5m, 0.000002m));
    }

    private void DeficitAndScrapPolicy()
    {
        var product = Product("DEFICIT");
        PostPositive(product, 3m, 8m);
        var missingReason = Change(Save(StockAdjustmentKind.Negative, null, null,
            new StockAdjustmentDraftLine(warehouse, product, each, 4m)), StockAdjustmentAction.Confirm);
        Reject("04B-NEG-01 default policy rejects negative shortfall", "InsufficientOnHand", () =>
            Change(missingReason, StockAdjustmentAction.Post, Guid.NewGuid()));
        Commit(work => new NegativeStockPolicy(account).Set(work, warehouse, product, true, "04B approved fixture policy"));
        Reject("04B-NEG-01 approved policy still requires a reason", "InvalidNegativeStockReason", () =>
            Change(missingReason, StockAdjustmentAction.Post, Guid.NewGuid()));
        var negative = Change(Save(StockAdjustmentKind.Negative, null, "Verified discrepancy",
            new StockAdjustmentDraftLine(warehouse, product, each, 4m)), StockAdjustmentAction.Confirm);
        var negativeOp = Guid.NewGuid();
        Reject("04B-NEG-01 separate permission is required for deficit", "AccessDenied", () => Commit(work => new StockAdjustmentWorkflow(
            new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.Post)).Change(work, negative.Id, negative.Revision,
            StockAdjustmentAction.Post, negativeOp)));
        Commit(work => new InventoryReservations(account).Confirm(work, 64000000401L, [new(1, warehouse, product, each, 1m)]));
        Reject("04B-NEG-01 negative adjustment protects reservations even with allow policy", "ReservedStockProtected", () =>
            Change(negative, StockAdjustmentAction.Post, negativeOp));
        Commit(work => new InventoryReservations(account).Release(work, 64000000401L, ReservationRelease.Cancel));

        var scrap = Change(Save(StockAdjustmentKind.Scrap, warehouse, "Damaged",
            new StockAdjustmentDraftLine(0, product, each, 4m)), StockAdjustmentAction.Confirm);
        Reject("04B-NEG-01 scrap cannot create a deficit under an allow policy", "InsufficientOnHand", () =>
            Change(scrap, StockAdjustmentAction.Post, Guid.NewGuid()));
        Change(negative, StockAdjustmentAction.Post, negativeOp);
        Check("04B-NEG-01 deficit issue records its distinct source and moving-average value",
            Movement(negativeOp, "NegativeAdjustment", warehouse, -4m, -32m));
        AssertBalance(warehouse, product, -1m, -8m);
        var recovery = PostPositive(product, 3m, 10m);
        AssertBalance(warehouse, product, 2m, 20m);
        Check("04B-VAL-02 positive adjustment reconciles Q-06 deficit settlement", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryValueAdjustment AS settlement
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = settlement.ReceiptLedgerId
            WHERE receipt.OperationId = @Receipt AND settlement.CoveredQuantity = 1 AND settlement.ValueDelta = -2;
            """, ("@Receipt", recovery.OperationId)) is 1);
        Reject("04B-REV-01 reversal would restore the deficit that the positive adjustment settled",
            "InventoryReversalWouldCreateDeficit", () => Change(recovery, StockAdjustmentAction.Reverse, Guid.NewGuid(), ReverseReason));
        var validScrap = Change(Save(StockAdjustmentKind.Scrap, warehouse, "Broken packaging",
            new StockAdjustmentDraftLine(0, product, each, 1m)), StockAdjustmentAction.Confirm);
        var op = Guid.NewGuid();
        Commit(work => new InventoryReservations(account).Confirm(work, 64000000402L, [new(1, warehouse, product, each, 2m)]));
        Reject("04B-NEG-01 scrap cannot consume a reservation", "ReservedStockProtected", () =>
            Change(validScrap, StockAdjustmentAction.Post, op));
        Commit(work => new InventoryReservations(account).Release(work, 64000000402L, ReservationRelease.Cancel));
        var scrapped = Change(validScrap, StockAdjustmentAction.Post, op);
        Check("04B-VAL-03 scrap uses its own source and moving average", Movement(op, "Scrapping", warehouse, -1m, -10m));
        Change(scrapped, StockAdjustmentAction.Reverse, Guid.NewGuid(), ReverseReason);
        AssertBalance(warehouse, product, 2m, 20m);
    }

    private void ScopeAndRollback()
    {
        var product = Product("ROLLBACK");
        var draft = Save(StockAdjustmentKind.Positive, null, null,
            new(warehouse, product, each, 2m, 5m), new(other, product, each, 3m, 6m));
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;",
            ("@User", user), ("@Warehouse", other));
        Reject("04B-SEC-01 confirmation requires all line warehouse grants", "WarehouseScopeDenied", () =>
            Change(draft, StockAdjustmentAction.Confirm));
        Reject("04B-SEC-01 update cannot hide a previously inaccessible line", "WarehouseScopeDenied", () => Commit(work =>
            new StockAdjustmentWorkflow(account).Save(work, draft.Id, draft.Revision, StockAdjustmentKind.Positive,
                Date, null, null, [new(warehouse, product, each, 2m, 5m)])));
        AddGrant(observer, user, other);
        var confirmed = Change(draft, StockAdjustmentAction.Confirm);
        var operation = Guid.NewGuid();
        Execute(observer, FormattableString.Invariant($"""
            ALTER TABLE dbo.StockAdjustmentAudit ADD CONSTRAINT CK_AdjustmentFixtureFault CHECK (DocumentId <> {confirmed.Id} OR Action <> 'Post');
            """));
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            RejectSql("04B-TXN-01 rejection after core post leaves caller transaction committable", 547, () =>
                new StockAdjustmentWorkflow(account).Change(work, confirmed.Id, confirmed.Revision, StockAdjustmentAction.Post, operation));
            Check("04B-TXN-01 failed audit rolls back the staged managed operation", Execute(writer,
                "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Op;", ("@Op", operation)) is 0);
            work.Commit();
        }
        finally { Execute(observer, "ALTER TABLE dbo.StockAdjustmentAudit DROP CONSTRAINT CK_AdjustmentFixtureFault;"); }

        Check("04B-TXN-01 original two audit rows survive failure", AuditCount(observer, draft.Id) == 2);
        Change(confirmed, StockAdjustmentAction.Post, operation);
        Check("04B-TXN-01 exact retry posts both warehouses with one post audit", AuditCount(observer, draft.Id) == 3 &&
            Movement(operation, "PositiveAdjustment", warehouse, 2m, 10m) && Movement(operation, "PositiveAdjustment", other, 3m, 18m));
    }

    private void CompetingScrap()
    {
        var product = Product("RACE");
        PostPositive(product, 3m, 4m);
        var first = Change(Save(StockAdjustmentKind.Scrap, warehouse, null,
            new StockAdjustmentDraftLine(0, product, each, 2m)), StockAdjustmentAction.Confirm);
        var second = Change(Save(StockAdjustmentKind.Scrap, warehouse, null,
            new StockAdjustmentDraftLine(0, product, each, 2m)), StockAdjustmentAction.Confirm);
        using var barrier = new Barrier(2);
        var ops = new[] { Guid.NewGuid(), Guid.NewGuid() };
        var attempts = new[] { first, second }.Select((document, index) => Task.Run(() => Commit(work =>
        {
            if (!barrier.SignalAndWait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Both scrap sessions must reach the start barrier.");
            try
            {
                new StockAdjustmentWorkflow(account).Change(work, document.Id, document.Revision, StockAdjustmentAction.Post, ops[index]);
                return true;
            }
            catch (ValidationError error) when (error.ErrorCode == "InsufficientOnHand") { return false; }
        }))).ToArray();
        if (!Task.WaitAll(attempts, TimeSpan.FromSeconds(30)))
            throw new TimeoutException("Competing scrap sessions did not settle.");
        Check("04B-CONC-01 two competing scraps produce exactly one issue and one post audit",
            attempts.Count(attempt => attempt.Result) == 1 && AuditCount(observer, first.Id) + AuditCount(observer, second.Id) == 5 &&
            ops.Count(op => Movement(op, "Scrapping", warehouse, -2m, -8m)) == 1);
        AssertBalance(warehouse, product, 1m, 4m);
    }

    private void AuditSurvivesAccountRemoval()
    {
        var actor = CreateUser(observer, "04b-audit-retired-actor");
        AddGrant(observer, actor, warehouse);
        var product = Product("ACTOR");
        var draft = Commit(work => new StockAdjustmentWorkflow(Context(actor)).Save(work, null, null, StockAdjustmentKind.Positive,
            Date, null, null, [new(warehouse, product, each, 1m, 0m)]));
        Execute(observer, "DELETE dbo.Users WHERE UserId = @Actor;", ("@Actor", actor));
        Check("04B-AUD-02 actor identity remains in adjustment audit when the account is deleted", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockAdjustmentAudit AS audit
            LEFT JOIN dbo.Users AS actor ON actor.UserId = audit.ActorUserId
            WHERE audit.DocumentId = @Id AND audit.ActorUserId = @Actor AND actor.UserId IS NULL;
            """, ("@Id", draft.Id), ("@Actor", actor)) is 1);
    }

    private int Product(string suffix) => CreateProduct(observer, "04B-" + suffix, each, group);

    private static InventoryFixtureContext Context(int actor) => new(Principal(actor), WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Cancel,
        WarehousePermissionKeys.Post, WarehousePermissionKeys.Reverse, WarehousePermissionKeys.ManageNegativeStock,
        WarehousePermissionKeys.PostNegativeStock);

    private InventoryDocumentResult PostPositive(int product, decimal quantity, decimal cost) => Change(Change(Save(
        StockAdjustmentKind.Positive, null, null, new StockAdjustmentDraftLine(warehouse, product, each, quantity, cost)),
        StockAdjustmentAction.Confirm), StockAdjustmentAction.Post, Guid.NewGuid());

    private InventoryDocumentResult Save(StockAdjustmentKind kind, int? scrapWarehouse, string? reason,
        params StockAdjustmentDraftLine[] lines) => Commit(work => new StockAdjustmentWorkflow(account)
            .Save(work, null, null, kind, Date, scrapWarehouse, reason, lines));

    private InventoryDocumentResult Change(InventoryDocumentResult document, StockAdjustmentAction action,
        Guid? operation = null, string? reason = null) => Commit(work => new StockAdjustmentWorkflow(account)
            .Change(work, document.Id, document.Revision, action, operation, reason));

    private bool Movement(Guid operation, string type, int location, decimal quantity, decimal value) => Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryLedger AS line JOIN dbo.InventoryOperation AS operation ON operation.OperationId = line.OperationId
        WHERE operation.OperationId = @Operation AND operation.DocumentType = @Type AND line.WarehouseId = @Warehouse
            AND line.QuantityDelta = @Quantity AND line.ValueDelta = @Value;
        """, ("@Operation", operation), ("@Type", type), ("@Warehouse", location), ("@Quantity", quantity), ("@Value", value)) is 1;

    private void AssertBalance(int location, int product, decimal quantity, decimal value) => Check(
        $"04B-VAL persisted stock warehouse {location}, product {product}, quantity {quantity}, value {value}", Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryBalance WHERE WarehouseId = @Warehouse AND ProductId = @Product
            AND OnHandQuantity = @Quantity AND InventoryValue = @Value;
        """, ("@Warehouse", location), ("@Product", product), ("@Quantity", quantity), ("@Value", value)) is 1);

    private static int AuditCount(IDbConnection observer, long id) => (int)Execute(observer,
        "SELECT COUNT(*) FROM dbo.StockAdjustmentAudit WHERE DocumentId = @Id;", ("@Id", id))!;

    private T Commit<T>(Func<IUnitOfWork, T> action)
    {
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var result = action(work);
        work.Commit();
        return result;
    }

    private void Commit(Action<IUnitOfWork> action) => Commit(work => { action(work); return true; });

    private static void RejectValidation(string assertion, Action action)
    {
        try { action(); }
        catch (ValidationError error)
        {
            Check(assertion + " rejected with " + error.ErrorCode, true);
            return;
        }
        Check(assertion, false);
    }
}
