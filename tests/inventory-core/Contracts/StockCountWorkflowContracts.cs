using System.Data;
using System.Reflection;
using MyWHMS.Adjustments;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Purchasing.Endpoints;
using MyWHMS.Sales;
using MyWHMS.Sales.Endpoints;
using MyWHMS.StockCounts;
using MyWHMS.Transfers;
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

    internal static void RunHardening(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "04R primary warehouse");
        var other = CreateWarehouse(observer, "04R other warehouse");
        var actor = CreateUser(observer, "04r-count-operator");
        AddGrant(observer, actor, warehouse);
        AddGrant(observer, actor, other);
        var each = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('04R each');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('04R stock');")!;
        var fixture = new StockCountWorkflowContracts(connectionString, observer, actor, warehouse, other, each, each, group)
        {
            externalId = 74000001410L
        };
        var probe = Environment.GetEnvironmentVariable("MYWHMS_COUNT_HARDENING_PROBE");
        if (probe is null or "stale")
        {
            fixture.StaleAuditOnlySqlLifecycle();
            fixture.StaleMixedSqlLifecycle();
        }
        if (probe is null or "identity")
        {
            fixture.CrossModuleIdentity();
            fixture.CompetingOperationIdentity(countWins: true);
            fixture.CompetingOperationIdentity(countWins: false);
        }
        if (probe is null or "valuation") fixture.ValuationOracleCases();
    }

    private void ValuationOracleCases()
    {
        var odd = Product("04R-ROUND-ODD");
        var even = Product("04R-ROUND-EVEN");
        var zero = Product("04R-ZERO");
        var partial = Product("04R-PARTIAL");
        var pending = Product("04R-SNAPSHOT");
        var wide = Product("04R-WIDE");
        Move(warehouse, partial, 1m, 2m);
        Move(warehouse, partial, 2m, 0m);
        Move(warehouse, wide, 1_000_000_000_000m, 1_000_000_000m);
        Change(Save(new StockCountDraftLine(pending, each, 2m, 3m)), StockCountAction.Confirm);
        var count = Change(Save(new(odd, each, 0.5m, 0.000003m), new(even, each, 0.5m, 0.000005m),
            new(zero, each, 1m, 0m), new(partial, each, 2m), new(wide, each, 2000000000000m)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        Change(count, StockCountAction.Post, operation);
        Check("04R-F03 midpoint-to-even independently expects two micros from odd and even quotients",
            Movement(operation, odd, 0.5m, 0.000002m, "StockCountVariance") &&
            Movement(operation, even, 0.5m, 0.000002m, "StockCountVariance"));
        Check("04R-F03 explicit zero, partial shortage and wide exact ratio persist their signed amounts",
            Movement(operation, zero, 1m, 0m, "StockCountVariance") &&
            Movement(operation, partial, -1m, -0.666667m, "StockCountVariance") &&
            Movement(operation, wide, 1_000_000_000_000m, 1_000_000_000_000_000_000_000m, "StockCountVariance"));
    }

    private void StaleAuditOnlySqlLifecycle()
    {
        var product = Product("04R-SQL-STALE");
        var confirmed = Change(Save(new StockCountDraftLine(product, each, 0m)), StockCountAction.Confirm);
        Move(warehouse, product, 1m, 3m);
        var operation = Guid.NewGuid();
        using var writer = OpenConnection(connectionString);
        using (var work = BusinessUnitOfWork.Begin(writer))
        {
            RejectSql("04R-F02-01 SQL rejects audit-only completion after the first movement on a counted key", 51805, () =>
                Execute(writer, """
                    DECLARE @Resource nvarchar(255) = CONCAT('Inventory:StockCount:', @Id), @Lock int;
                    EXEC @Lock = sys.sp_getapplock @Resource, 'Exclusive', 'Transaction', 5000;
                    IF @Lock < 0 THROW 51990, 'Count fixture could not lock its header.', 1;
                    SET @Resource = CONCAT('Inventory:Operation:', LOWER(CONVERT(char(36), @Operation)));
                    EXEC @Lock = sys.sp_getapplock @Resource, 'Exclusive', 'Transaction', 5000;
                    IF @Lock < 0 THROW 51990, 'Count fixture could not lock its operation.', 1;
                    SET @Resource = CONCAT('Inventory:Balance:', @Warehouse, ':', @Product);
                    EXEC @Lock = sys.sp_getapplock @Resource, 'Exclusive', 'Transaction', 5000;
                    IF @Lock < 0 THROW 51990, 'Count fixture could not lock its stock key.', 1;
                    INSERT dbo.StockCountAudit (CountId, Revision, InputRevision, Action, ResultingState,
                        ActorUserId, OccurredAtUtc, OperationId, BusinessDate)
                    VALUES (@Id, 3, 2, 'Post', 3, @User, SYSUTCDATETIME(), @Operation, @Date);
                    UPDATE dbo.StockCount SET State = 3, Revision = 3 WHERE Id = @Id;
                    """,
                    ("@Id", confirmed.Id), ("@User", user), ("@Operation", operation), ("@Date", Date.ToDateTime(TimeOnly.MinValue)),
                    ("@Warehouse", warehouse), ("@Product", product)));
        }
        Check("04R-F02-01 rejection leaves only the prior count revision, audit and movement", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockCount AS count WHERE Id = @Id AND State = 2 AND Revision = 2
                AND NOT EXISTS (SELECT 1 FROM dbo.StockCountAudit WHERE OperationId = @Operation)
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @Operation);
            """, ("@Id", confirmed.Id), ("@Operation", operation)) is 1);
        AssertBalance(product, 1m, 3m);
    }

    private void StaleMixedSqlLifecycle()
    {
        var matched = Product("04R-SQL-MATCHED");
        var shortage = Product("04R-SQL-SHORTAGE");
        Move(warehouse, matched, 2m, 3m);
        Move(warehouse, shortage, 4m, 5m);
        var count = Change(Save(new(matched, each, 2m), new(shortage, each, 3m)), StockCountAction.Confirm);
        var documents = new InventoryDocuments(account);
        var movement = Commit(work => documents.Create(work, new("GoodsReceive", Date, [new(1, warehouse, matched, each, 1m, 3m)])));
        movement = Commit(work => documents.Confirm(work, movement.Id, movement.Revision));
        movement = Commit(work => documents.Post(work, movement.Id, movement.Revision, Guid.NewGuid()));
        Commit(work => documents.Reverse(work, movement.Id, movement.Revision, Guid.NewGuid(), Correction));
        AssertBalance(matched, 2m, 6m);
        var operation = Guid.NewGuid();
        var before = ReadFixtureFingerprints("before-stale-mixed-count");

        using (var writer = OpenConnection(connectionString))
        using (var uow = BusinessUnitOfWork.Begin(writer))
        {
            TakeLock(writer, $"Inventory:StockCount:{count.Id}");
            TakeLock(writer, $"Inventory:Operation:{operation:D}");
            foreach (var product in new[] { matched, shortage }.Order())
                TakeLock(writer, $"Inventory:Balance:{warehouse}:{product}");
            var currency = (string)Execute(writer, "SELECT ConfirmedCurrency FROM dbo.StockCount WHERE Id = @Id;", ("@Id", count.Id))!;
            var line = (long)Execute(writer, "SELECT LineId FROM dbo.StockCountLine WHERE CountId = @Id AND ProductId = @Product;",
                ("@Id", count.Id), ("@Product", shortage))!;
            // Simulate a faulty internal caller that writes a real count variance but skips the workflow's stale check.
            var postVariance = typeof(InventoryDocuments).GetMethod("PostStockCountVariance", BindingFlags.NonPublic | BindingFlags.Instance)!;
            var variance = (InventoryDocumentResult)postVariance.Invoke(documents,
                [uow, Date, currency, new QuantityMovement[] { new(line, warehouse, shortage, each, -1m) }, operation])!;
            RejectSql("04R-F02 SQL rejects a mixed count after a compensated movement on its matched key", 51805, () => Execute(writer, """
                INSERT dbo.StockCountAudit (CountId, Revision, InputRevision, Action, ResultingState,
                    ActorUserId, OccurredAtUtc, OperationId, BusinessDate, VarianceDocumentId)
                SELECT @CountId, 3, 2, 'Post', 3, @User, SYSUTCDATETIME(), OperationId, BusinessDate, @VarianceId
                FROM dbo.InventoryOperation WHERE OperationId = @Operation;
                UPDATE dbo.StockCount SET State = 3, Revision = 3, VarianceDocumentId = @VarianceId WHERE Id = @CountId;
                """, ("@CountId", count.Id), ("@User", user), ("@VarianceId", variance.Id), ("@Operation", operation)));
        }

        Check("04R-F02 mixed stale rejection preserves ledger, balance, reservations, revisions and audit bindings",
            before.SequenceEqual(ReadFixtureFingerprints("after-stale-mixed-count")));
    }

    private string[] ReadFixtureFingerprints(string stage, bool excludeAuditedCount = false)
    {
        (string Name, string Source)[] groups = [
            ("WarehouseTransfer", "dbo.WarehouseTransfer ORDER BY Id"),
            ("WarehouseTransferCommand", "dbo.WarehouseTransferCommand ORDER BY OperationId"),
            ("StockAdjustment", "dbo.StockAdjustment ORDER BY DocumentId"),
            ("StockAdjustmentAudit", "dbo.StockAdjustmentAudit ORDER BY DocumentId, Revision"),
            ("StockCount", "dbo.StockCount ORDER BY Id"),
            ("StockCountLine", "dbo.StockCountLine ORDER BY CountId, LineId"),
            ("StockCountAudit", "dbo.StockCountAudit ORDER BY CountId, Revision"),
            ("NumberSequence.WHMS04", "dbo.NumberSequence WHERE SequenceKey IN ('WarehouseTransfer', 'PositiveAdjustment', 'NegativeAdjustment', 'Scrapping', 'StockCount') ORDER BY Id"),
            ("InventoryDocument", "dbo.InventoryDocument ORDER BY Id"),
            ("InventoryDocumentCountVariance", "dbo.InventoryDocumentCountVariance ORDER BY DocumentId, LineId"),
            ("InventoryOperation", "dbo.InventoryOperation ORDER BY OperationId"),
            ("InventoryLedger", "dbo.InventoryLedger ORDER BY Id"),
            ("InventoryBalance", "dbo.InventoryBalance ORDER BY WarehouseId, ProductId"),
            ("InventoryReservation", "dbo.InventoryReservation ORDER BY OrderId, LineId"),
            ("PurchaseReceipt", "dbo.PurchaseReceipt ORDER BY DocumentId"),
            ("SalesDelivery", "dbo.SalesDelivery ORDER BY DocumentId")
        ];
        var queries = groups.Select(group => $"""
            SELECT '{group.Name}=' + CONVERT(char(64), HASHBYTES('SHA2_256',
                COALESCE((SELECT * FROM {group.Source} FOR JSON PATH, INCLUDE_NULL_VALUES), N'[]')), 2) AS Fact
            """);
        var hashes = observer.Query<string>(string.Join(" UNION ALL ", queries) + " ORDER BY Fact;").ToArray();
        if (hashes.Length != groups.Length || hashes.Any(hash => hash.Split('=')[^1].Length != 64))
            throw new InvalidOperationException($"Missing warehouse fixture fingerprints at {stage}.");
        foreach (var hash in hashes) Console.WriteLine($"FINGERPRINT {stage} {hash}");
        return excludeAuditedCount ? hashes.Where(hash => !hash.StartsWith("StockCount=", StringComparison.Ordinal) &&
            !hash.StartsWith("StockCountAudit=", StringComparison.Ordinal)).ToArray() : hashes;
    }

    private static void TakeLock(IDbConnection writer, string resource) => Execute(writer, """
        DECLARE @result int;
        EXEC @result = sys.sp_getapplock @Resource, 'Exclusive', 'Transaction', 5000;
        IF @result < 0 THROW 51990, 'Fixture could not acquire required application lock.', 1;
        """, ("@Resource", resource));

    private void CompetingOperationIdentity(bool countWins)
    {
        var product = Product(countWins ? "04R-RACE-COUNT" : "04R-RACE-STOCK");
        var counted = Change(Save(new StockCountDraftLine(product, each, 0m)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        var stock = new QuantityPost(operation, "GoodsReceive", ++externalId, Date,
            [new(1, warehouse, product, each, 1m, AcquisitionUnitCost: 3m)]);
        var counts = new StockCountWorkflow(account);
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        if (countWins) counts.Change(work, counted.Id, counted.Revision, StockCountAction.Post, operation);
        else new QuantityPosting(account).Post(work, stock);
        WaitForStockRace(writer, work, countWins ? "count wins GUID" : "physical operation wins GUID", "InventoryReplayConflict", second =>
        {
            if (countWins) new QuantityPosting(account).Post(second, stock);
            else counts.Change(second, counted.Id, counted.Revision, StockCountAction.Post, operation);
        });
        Check($"04R-F01 {operation:D} binds exactly once with count first = {countWins}",
            HasStockOperation(operation) != countWins && Execute(observer, """
                SELECT COUNT(*) FROM dbo.StockCountAudit WHERE CountId = @Id AND OperationId = @Operation;
                """, ("@Id", counted.Id), ("@Operation", operation)) is int auditCount && auditCount == (countWins ? 1 : 0));
    }

    private void WaitForStockRace(IDbConnection first, BusinessUnitOfWork firstWork, string label, string loserError, Action<IUnitOfWork> lose)
    {
        var firstSession = (int)Execute(first, "SELECT CONVERT(int, @@SPID);")!;
        using var ready = new ManualResetEventSlim();
        int secondSession = 0;
        var losingTask = Task.Run(() =>
        {
            using var second = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(second);
            secondSession = (int)Execute(second, "SELECT CONVERT(int, @@SPID);")!;
            ready.Set();
            Reject($"04R-CONC {label}", loserError, () => lose(work));
        });
        if (!ready.Wait(TimeSpan.FromSeconds(10))) throw new TimeoutException("Stock race second session did not connect.");
        string? wait = null;
        var blocked = SpinWait.SpinUntil(() => (wait = (string?)Execute(observer, """
            SELECT CONCAT(wait_type, ' ', wait_resource) FROM sys.dm_exec_requests
            WHERE session_id = @Second AND blocking_session_id = @First;
            """, ("@Second", secondSession), ("@First", firstSession))) is not null, TimeSpan.FromSeconds(5));
        firstWork.Commit();
        if (!losingTask.Wait(TimeSpan.FromSeconds(15))) throw new TimeoutException("Stock race did not settle after commit.");
        Check($"04R-CONC {label} waited on session {firstSession} from {secondSession} ({wait})", blocked);
    }

    private void CrossModuleIdentity()
    {
        var product = Product("04R-IDENTITY");
        Move(warehouse, product, 4m, 3m);
        var count = Change(Save(new StockCountDraftLine(product, each, 4m)), StockCountAction.Confirm);
        var collision = Guid.NewGuid();
        var beforeAuditOnly = ReadFixtureFingerprints("before-audit-only-post", excludeAuditedCount: true);
        Change(count, StockCountAction.Post, collision);
        Check("04R-F04 audit-only completion preserves all fact groups outside the count header and audit",
            beforeAuditOnly.SequenceEqual(ReadFixtureFingerprints("after-audit-only-post", excludeAuditedCount: true)));
        var transfers = new TransferWorkflow(account);
        var transfer = Commit(work => transfers.Save(work, null, null, warehouse, otherWarehouse, Date, [new(product, each, 1m)]));
        transfer = Commit(work => transfers.Change(work, transfer.Id, transfer.Revision, TransferAction.Confirm));
        AssertCollision("transfer dispatch", () => Commit(work => transfers.Inspect(work, transfer.Id, transfer.Revision,
            TransferAction.Dispatch, collision)), () => Commit(work => transfers.Change(work, transfer.Id, transfer.Revision,
            TransferAction.Dispatch, collision)));
        TransferResult? dispatched = null;
        RaceCountWithMovement("transfer dispatch", product, work =>
            dispatched = transfers.Change(work, transfer.Id, transfer.Revision, TransferAction.Dispatch, Guid.NewGuid()));
        transfer = dispatched!;
        AssertCollision("transfer receive", () => Commit(work => transfers.Inspect(work, transfer.Id, transfer.Revision,
            TransferAction.Receive, collision)), () => Commit(work => transfers.Change(work, transfer.Id, transfer.Revision,
            TransferAction.Receive, collision)));

        var adjustments = new StockAdjustmentWorkflow(account);
        foreach (var kind in new[] { StockAdjustmentKind.Positive, StockAdjustmentKind.Scrap })
        {
            var adjustment = Commit(work => adjustments.Save(work, null, null, kind, Date,
                kind == StockAdjustmentKind.Scrap ? warehouse : null,
                kind == StockAdjustmentKind.Scrap ? Correction : null, [new(warehouse, product, each, 1m,
                    kind == StockAdjustmentKind.Positive ? 3m : null)]));
            adjustment = Commit(work => adjustments.Change(work, adjustment.Id, adjustment.Revision, StockAdjustmentAction.Confirm));
            AssertCollision($"{kind} adjustment post", () => Commit(work => adjustments.Inspect(work, adjustment.Id,
                adjustment.Revision, StockAdjustmentAction.Post, collision)), () => Commit(work => adjustments.Change(work,
                adjustment.Id, adjustment.Revision, StockAdjustmentAction.Post, collision)));
            InventoryDocumentResult? movement = null;
            RaceCountWithMovement($"{kind} adjustment", product, work =>
                movement = adjustments.Change(work, adjustment.Id, adjustment.Revision, StockAdjustmentAction.Post, Guid.NewGuid()));
            adjustment = movement!;
            AssertCollision($"{kind} adjustment reverse", () => Commit(work => adjustments.Inspect(work, adjustment.Id,
                adjustment.Revision, StockAdjustmentAction.Reverse, collision, Correction)), () => Commit(work => adjustments.Change(work,
                adjustment.Id, adjustment.Revision, StockAdjustmentAction.Reverse, collision, Correction)));
        }

        var another = Change(Save(new StockCountDraftLine(product, each, 3m)), StockCountAction.Confirm);
        AssertCountCollision("another count", another, collision);
        var physical = Guid.NewGuid();
        Move(otherWarehouse, product, 1m, 1m, operationId: physical);
        AssertCountCollision("physical operation", another, physical);
        VerifyCommercialCollisionAndRace(product, collision, AssertCollision);
        Check("04R-F01 persisted identity remains bound solely to the original audit-only count", !HasStockOperation(collision) &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.StockCountAudit WHERE OperationId = @Op AND CountId = @Id;",
                ("@Op", collision), ("@Id", count.Id)) is 1);

        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;",
            ("@User", user), ("@Warehouse", otherWarehouse));
        AssertCountCollision("physical operation outside the authorized count scope", another, physical);
        Reject("04R-F01 transfer inspection requires both warehouse scopes before checking a bound GUID", "WarehouseScopeDenied", () =>
            Commit(work => transfers.Inspect(work, transfer.Id, transfer.Revision, TransferAction.Receive, collision)));
        var revoked = new StockCountWorkflow(new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.View));
        Reject("04R-F01 count inspection rechecks revoked Post permission on exact history", "AccessDenied", () =>
            Commit(work => revoked.Inspect(work, count.Id, count.Revision, StockCountAction.Post, collision)));
        Reject("04R-F01 count replay rechecks revoked Post permission on exact history", "AccessDenied", () =>
            Commit(work => revoked.Change(work, count.Id, count.Revision, StockCountAction.Post, collision)));
        AddGrant(observer, user, otherWarehouse);

        void AssertCountCollision(string name, StockCountResult target, Guid operation) => AssertCollision(name,
            () => Commit(work => new StockCountWorkflow(account).Inspect(work, target.Id, target.Revision, StockCountAction.Post, operation)),
            () => Change(target, StockCountAction.Post, operation));

        void AssertCollision(string name, Func<string> inspect, Action submit)
        {
            var before = ReadFixtureFingerprints($"before-collision {name}");
            var outcome = inspect();
            Check($"04R-F01 {name} inspects a consumed operation as Conflicted (actual {outcome})", outcome == "Conflicted");
            Reject($"04R-F01 {name} rejects reuse as a structured business conflict", "InventoryReplayConflict", submit);
            Check($"04R-F04 {name} rejection preserves all fact groups", before.SequenceEqual(ReadFixtureFingerprints($"after-collision {name}")));
        }
    }

    private void VerifyCommercialCollisionAndRace(int product, Guid collision, Action<string, Func<string>, Action> assertCollision)
    {
        var purchase = new PurchaseOrders(account);
        var receiptEndpoint = new PurchaseReceiptEndpoint(account);
        var purchaseOrder = Commit(work => purchase.Save(work, null, null,
            new(warehouse, Partner("Vendor"), Date, null, [new(1, product, each, 2m, 3m)])));
        purchaseOrder = Commit(work => purchase.Confirm(work, purchaseOrder.Id, purchaseOrder.Revision));
        var receipt = Commit(work => purchase.SaveReceipt(work, null, null, new(purchaseOrder.Id, Date, [new(1, 1, each, 2m)])));
        receipt = Commit(work => purchase.ConfirmReceipt(work, receipt.Id, receipt.Revision));
        var receiptTuple = new PurchaseReceiptOperationRequest { Id = $"{receipt.Id}", Revision = $"{receipt.Revision}", OperationId = collision };
        assertCollision("purchase receipt", () => Commit(work => receiptEndpoint.InspectPost(work, receiptTuple)).Outcome,
            () => Commit(work => receiptEndpoint.Post(work, receiptTuple)));
        RaceCountWithMovement("purchase receipt", product, work => purchase.PostReceipt(work, receipt.Id, receipt.Revision, Guid.NewGuid()));

        var sales = new SalesOrders(account);
        var deliveryEndpoint = new SalesDeliveryEndpoint(account);
        var order = Commit(work => sales.Save(work, null, null,
            new(warehouse, Partner("Customer"), Date, null, [new(1, product, each, 1m, 3m)])));
        order = Commit(work => sales.Confirm(work, order.Id, order.Revision));
        var delivery = Commit(work => sales.SaveDelivery(work, null, null, new(order.Id, Date, [new(1, 1, each, 1m)])));
        delivery = Commit(work => sales.ConfirmDelivery(work, delivery.Id, delivery.Revision));
        var deliveryTuple = new SalesDeliveryOperationRequest { Id = $"{delivery.Id}", Revision = $"{delivery.Revision}", OperationId = collision };
        assertCollision("sales delivery", () => Commit(work => deliveryEndpoint.InspectPost(work, deliveryTuple)).Outcome,
            () => Commit(work => deliveryEndpoint.Post(work, deliveryTuple)));
        RaceCountWithMovement("sales delivery", product, work => sales.PostDelivery(work, delivery.Id, delivery.Revision, Guid.NewGuid()));

        int Partner(string table) => (int)Execute(observer, $"""
            DECLARE @Group int, @Category int;
            INSERT dbo.{table}Group (Name) VALUES ('04R group');
            SET @Group = SCOPE_IDENTITY();
            INSERT dbo.{table}Category (Name) VALUES ('04R category');
            SET @Category = SCOPE_IDENTITY();
            INSERT dbo.{table} (Number, Name, Street, City, State, ZipCode, Country, PhoneNumber, EmailAddress,
                {table}GroupId, {table}CategoryId) OUTPUT inserted.Id
            VALUES ('04R', '04R partner', 'Fixture Street', 'City', 'Province', '00000', 'VN',
                '0000000000', 'whms-04r@example.test', @Group, @Category);
            """)!;
    }

    private void RaceCountWithMovement(string label, int product, Action<IUnitOfWork> move)
    {
        var onHand = Balance(observer, warehouse, product, each)!.Value;
        var count = Change(Save(new StockCountDraftLine(product, each, onHand)), StockCountAction.Confirm);
        var operation = Guid.NewGuid();
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        move(work);
        WaitForStockRace(writer, work, label, "StockCountSnapshotStale", losing =>
            new StockCountWorkflow(account).Change(losing, count.Id, count.Revision, StockCountAction.Post, operation));
        Check($"04R-F02 {label} rejects a stale count without revision, command or audit effects", Execute(observer, """
            SELECT COUNT(*) FROM dbo.StockCount AS count WHERE count.Id = @Id AND count.State = 2 AND count.Revision = 2
                AND NOT EXISTS (SELECT 1 FROM dbo.StockCountAudit WHERE OperationId = @Op)
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @Op);
            """, ("@Id", count.Id), ("@Op", operation)) is 1);
    }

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
