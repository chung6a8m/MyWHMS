using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using static InventoryFixture;

internal sealed class TransferWorkflowContracts(string connectionString, IDbConnection observer, int actor,
    int source, int destination, int each, int carton, int group)
{
    private const string UserName = "04a-transfer-operator";
    private const string Reason = "Correct the warehouse receipt";
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid RestartDispatch = Guid.Parse("8c5af5b7-92f4-4da5-89e7-041299040a01");
    private static readonly Guid RestartReceive = Guid.Parse("8c5af5b7-92f4-4da5-89e7-041299040a02");
    private static readonly Guid RestartReverseReceipt = Guid.Parse("8c5af5b7-92f4-4da5-89e7-041299040a03");
    private static readonly Guid RestartReverseDispatch = Guid.Parse("8c5af5b7-92f4-4da5-89e7-041299040a04");
    private static readonly Guid RestartReceiveWithoutDate = Guid.Parse("8c5af5b7-92f4-4da5-89e7-041299040a05");
    private readonly InventoryFixtureContext context = Context(actor);
    private long stockDocumentId;

    public static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var source = CreateWarehouse(observer, "04A source warehouse");
        var destination = CreateWarehouse(observer, "04A destination warehouse");
        var user = CreateUser(observer, UserName);
        AddGrant(observer, user, source);
        AddGrant(observer, user, destination);
        var each = InsertName(observer, "UnitMeasure", "04A each");
        var carton = InsertName(observer, "UnitMeasure", "04A carton");
        var group = InsertName(observer, "ProductGroup", "04A stock");
        var fixture = new TransferWorkflowContracts(connectionString, observer, user, source, destination, each, carton, group);
        fixture.ConfirmedTransferAndCompensations();
        fixture.DeniedStockAndRoute();
        fixture.RejectUnreceivableCost();
        fixture.ReceiveWideExactAmount();
        fixture.RollbackAndCompetingReceipts();
        fixture.AuthorizedScopeOnRetry();
    }

    public static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @User;", ("@User", UserName))!;
        var transfer = (long)Execute(observer, """
            SELECT TransferId FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation;
            """, ("@Operation", RestartDispatch))!;
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var workflow = new TransferWorkflow(Context(user));
        foreach (var (action, input, state, operation) in new[]
        {
            (TransferAction.Dispatch, 2L, TransferState.Dispatched, RestartDispatch),
            (TransferAction.Receive, 3L, TransferState.Received, RestartReceive),
            (TransferAction.ReverseReceipt, 4L, TransferState.Dispatched, RestartReverseReceipt),
            (TransferAction.ReverseDispatch, 7L, TransferState.Reversed, RestartReverseDispatch)
        })
        {
            var reason = action is TransferAction.ReverseReceipt or TransferAction.ReverseDispatch ? Reason : null;
            var receiptDate = action == TransferAction.Receive ? Date : (DateOnly?)null;
            Check($"04A-REC-01 after restart exact {action} inspection is committed", workflow.Inspect(work,
                transfer, input, action, operation, reason, receiptDate) == "Committed");
            var result = workflow.Change(work, transfer, input, action, operation, reason, receiptDate);
            Check($"04A-REC-01 after restart {action} replays historical revision and result",
                result == new TransferResult(transfer, input + 1, state, operation, Replayed: true));
        }
        work.Commit();
    }

    public static void ReplayReceiptDatesAfterUpgrade(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @User;", ("@User", UserName))!;
        var transfer = (long)Execute(observer, """
            SELECT TransferId FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation;
            """, ("@Operation", RestartDispatch))!;
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var workflow = new TransferWorkflow(Context(user));
        foreach (var (operation, revision, suppliedDate) in new (Guid, long, DateOnly?)[]
        {
            (RestartReceive, 3L, Date), (RestartReceiveWithoutDate, 5L, null)
        })
        {
            var description = suppliedDate.HasValue ? "explicit date" : "omitted date";
            var effectiveDate = (DateTime)Execute(observer, """
                SELECT document.DocumentDate FROM dbo.InventoryOperation AS operation
                JOIN dbo.InventoryDocument AS document ON document.Id = operation.DocumentId
                WHERE operation.OperationId = @Operation;
                """, ("@Operation", operation))!;
            var changedDate = suppliedDate.HasValue ? null : (DateOnly?)DateOnly.FromDateTime(effectiveDate);
            Check($"F20-02 historical Receive {description} inspects as Committed after upgrade", workflow.Inspect(work,
                transfer, revision, TransferAction.Receive, operation, receiptDate: suppliedDate) == "Committed");
            Check($"F20-02 historical Receive {description} replays its original result after upgrade", workflow.Change(work,
                transfer, revision, TransferAction.Receive, operation, receiptDate: suppliedDate) ==
                new TransferResult(transfer, revision + 1, TransferState.Received, operation, Replayed: true));
            Check($"F20-02 historical Receive {description} rejects a changed date-presence tuple on inspection", workflow.Inspect(work,
                transfer, revision, TransferAction.Receive, operation, receiptDate: changedDate) == "Conflicted");
            Reject($"F20-02 historical Receive {description} rejects a changed date-presence tuple on replay", "InventoryReplayConflict", () =>
                workflow.Change(work, transfer, revision, TransferAction.Receive, operation, receiptDate: changedDate));
        }
        work.Commit();
    }

    private void ConfirmedTransferAndCompensations()
    {
        var item = AddProduct("EXACT");
        var secondItem = AddProduct("SECOND");
        SetConversion(item, 3m);
        Seed(source, item, 1m, 100m);
        Seed(source, item, 2m, 0m);
        Seed(source, secondItem, 4m, 2m);
        Seed(destination, item, 2m, 10m);
        var draft = Save(new(item, carton, 1m), new(secondItem, each, 4m));
        Check("04A-STATE-01 draft and revision persist", draft is { State: TransferState.Draft, Revision: 1 });
        var confirmed = Change(draft, TransferAction.Confirm);
        Check("04A-UOM-01 transfer confirmation freezes the alternate quantity and exact factor", Execute(observer, """
            SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = transfer.DispatchDocumentId
            WHERE transfer.Id = @Id AND line.ProductId = @Product AND line.UnitMeasureId = @Carton
                AND line.Quantity = 1 AND line.SnapshotBaseUnitMeasureId = @Each
                AND line.SnapshotFactor = 3 AND line.SnapshotBaseQuantity = 3;
            """, ("@Id", draft.Id), ("@Product", item), ("@Carton", carton), ("@Each", each)) is 1);
        Execute(observer, "DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Carton;",
            ("@Product", item), ("@Carton", carton));

        var dispatched = Change(confirmed, TransferAction.Dispatch, RestartDispatch);
        Check("04A-VAL-01 dispatch stores two exact issue values including the non-reconstructible full depletion",
            LedgerMatches(RestartDispatch, source, item, -3m, -100m) && LedgerMatches(RestartDispatch, source, secondItem, -4m, -8m));
        AssertStock(source, item, 0m, 0m, "04A-VAL-01 dispatch depletes source exactly");
        AssertStock(destination, item, 2m, 20m, "04A-VAL-01 dispatch leaves pre-existing destination stock unchanged");
        Check("04A-QTY-01 dispatch has no receipt link and carries 7 base units/108 in transit", Execute(observer, """
            SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = transfer.DispatchDocumentId
            CROSS APPLY (SELECT SUM(-QuantityDelta) AS Quantity, SUM(-ValueDelta) AS Value
                FROM dbo.InventoryLedger WHERE OperationId = dispatch.PostedOperationId) AS transit
            WHERE transfer.Id = @Id AND transfer.State = 3 AND transfer.ReceiptDocumentId IS NULL
                AND transit.Quantity = 7 AND transit.Value = 108;
            """, ("@Id", draft.Id)) is 1);

        var received = Change(dispatched, TransferAction.Receive, RestartReceive, receiptDate: Date);
        Check("04A-VAL-01 receipt stores exact per-line amounts at the destination",
            LedgerMatches(RestartReceive, destination, item, 3m, 100m) && LedgerMatches(RestartReceive, destination, secondItem, 4m, 8m));
        AssertStock(destination, item, 5m, 120m, "04A-VAL-01 existing valued destination stock incorporates exact carried cost");
        Check("04A-UOM-01 effective receipt depends on dispatch and preserves frozen input UOM and base quantity", Execute(observer, """
            SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = receipt.Id
            WHERE transfer.Id = @Id AND transfer.State = 4 AND receipt.DependsOnDocumentId = transfer.DispatchDocumentId
              AND line.ProductId = @Product AND line.UnitMeasureId = @Carton AND line.Quantity = 1
              AND line.SnapshotFactor = 3 AND line.SnapshotBaseQuantity = 3;
            """, ("@Id", draft.Id), ("@Product", item), ("@Carton", carton)) is 1);
        Reject("04A-REV-01 dispatch cannot reverse with an effective receipt", "InventoryReversalHasDependents", () =>
            Change(received, TransferAction.ReverseDispatch, Guid.NewGuid(), Reason));
        Reject("04A-IDEMP-01 a changed receipt date cannot replay the same operation", "InventoryReplayConflict", () =>
            Change(dispatched, TransferAction.Receive, RestartReceive, receiptDate: Date.AddDays(1)));

        var receiptReversed = Change(received, TransferAction.ReverseReceipt, RestartReverseReceipt, "  " + Reason + "  ");
        Check("04A-REV-01 receipt compensation returns the original quantities and values to transit",
            receiptReversed.State == TransferState.Dispatched && LedgerMatches(RestartReverseReceipt, destination, item, -3m, -100m) &&
            LedgerMatches(RestartReverseReceipt, destination, secondItem, -4m, -8m));
        AssertStock(destination, item, 2m, 20m, "04A-REV-01 destination stock is restored after receipt compensation");

        var rereceived = Change(receiptReversed, TransferAction.Receive, RestartReceiveWithoutDate);
        var secondReverse = Change(rereceived, TransferAction.ReverseReceipt, Guid.NewGuid(), Reason);
        var terminal = Change(secondReverse, TransferAction.ReverseDispatch, RestartReverseDispatch, Reason);
        Check("04A-REV-01 dispatch reversal is terminal and restores both original exact amounts",
            terminal.State == TransferState.Reversed && LedgerMatches(RestartReverseDispatch, source, item, 3m, 100m) &&
            LedgerMatches(RestartReverseDispatch, source, secondItem, 4m, 8m));
        AssertStock(source, item, 3m, 100m, "04A-REV-01 reversed dispatch restores the source projection");
        Check("04A-REC-01 exact dispatch retry returns the original result after both reversals",
            Change(confirmed, TransferAction.Dispatch, RestartDispatch) == dispatched with { Replayed = true });
    }

    private void DeniedStockAndRoute()
    {
        var item = AddProduct("DEFICIT");
        Seed(source, item, 3m, 10m);
        Seed(destination, item, 1m, 7m);
        Reject("04A-QTY-01 same warehouse route is invalid", "InvalidTransfer", () => Commit(work => new TransferWorkflow(context)
            .Save(work, null, null, source, source, Date, [new(item, each, 1m)])));

        var nonphysical = AddProduct("NONPHYSICAL", physical: false);
        Reject("04A-QTY-01 a nonphysical product cannot confirm", "ProductNotPhysical", () =>
            Change(Save(new TransferDraftLine(nonphysical, each, 1m)), TransferAction.Confirm));

        var confirmed = Change(Save(new TransferDraftLine(item, each, 3m)), TransferAction.Confirm);
        Commit(work => new InventoryReservations(context).Confirm(work, 40000000401L, [new(1, source, item, each, 1m)]));
        var op = Guid.NewGuid();
        Reject("04A-QTY-01 dispatch cannot use existing reservations", "ReservedStockProtected",
            () => Change(confirmed, TransferAction.Dispatch, op));
        Check("04A-QTY-01 rejected dispatch has no operation or state change", !HasOperation(op));
        Commit(work => new InventoryReservations(context).Release(work, 40000000401L, ReservationRelease.Cancel));
        Commit(work => new NegativeStockPolicy(context).Set(work, destination, item, true, "04A deficit fixture"));
        Commit(work => new QuantityPosting(context).Post(work, new(Guid.NewGuid(), "NegativeAdjustment", NextSource(), Date,
            [new(1, destination, item, each, -2m)], NegativeAdjustmentReason: "Fixture shortage")));

        var dispatched = Change(confirmed, TransferAction.Dispatch, op);
        var incoming = Guid.NewGuid();
        Reject("04A-QTY-01 receive into destination deficit is blocked", "InventoryTransferIntoDeficit",
            () => Change(dispatched, TransferAction.Receive, incoming));
        Check("04A-TXN-01 rejected receipt creates neither an operation nor a dependent stock document", !HasOperation(incoming) &&
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS child
                JOIN dbo.WarehouseTransfer AS transfer ON child.DependsOnDocumentId = transfer.DispatchDocumentId
                WHERE transfer.Id = @Id;
                """, ("@Id", dispatched.Id)) is 0);
        AssertStock(destination, item, -1m, -7m, "04A-QTY-01 failed receipt does not settle or alter a deficit");
        Seed(destination, item, 1m, 8m);
        Change(dispatched, TransferAction.Receive, incoming);
        AssertStock(destination, item, 3m, 30m, "04A-VAL-01 exact command can succeed after unrelated receipt clears deficit");
        Seed(destination, item, 1m, 5m);
        var current = new TransferResult(dispatched.Id, dispatched.Revision + 1, TransferState.Received);
        Reject("04A-REV-01 later effective valuation blocks receipt reversal", "InventoryReversalNotLatest", () =>
            Change(current, TransferAction.ReverseReceipt, Guid.NewGuid(), Reason));
    }

    private void RollbackAndCompetingReceipts()
    {
        var item = AddProduct("RACE");
        Seed(source, item, 2m, 8m);
        var confirmed = Change(Save(new TransferDraftLine(item, each, 2m)), TransferAction.Confirm);
        var issue = Guid.NewGuid();
        using (var writer = OpenConnection(connectionString))
        using (var work = BusinessUnitOfWork.Begin(writer))
            new TransferWorkflow(context).Change(work, confirmed.Id, confirmed.Revision, TransferAction.Dispatch, issue);
        Check("04A-TXN-01 outer rollback discards dispatch, durable command, and state transition", !HasOperation(issue) &&
            Execute(observer, "SELECT Revision FROM dbo.WarehouseTransfer WHERE Id = @Id;", ("@Id", confirmed.Id)) is 2L);
        AssertStock(source, item, 2m, 16m, "04A-TXN-01 outer rollback preserves source balance");
        var dispatched = Change(confirmed, TransferAction.Dispatch, issue);

        var operation = Guid.NewGuid();
        using var gate = new Barrier(2);
        var competing = Enumerable.Range(0, 2).Select(_ => Task.Run(() =>
        {
            if (!gate.SignalAndWait(TimeSpan.FromSeconds(15)))
                throw new TimeoutException("Competing receipt session did not reach the start barrier.");
            return Change(dispatched, TransferAction.Receive, operation);
        })).ToArray();
        if (!Task.WaitAll(competing, TimeSpan.FromSeconds(25)))
            throw new TimeoutException("Competing receipt commands failed to settle.");
        Check("04A-CONC-01 simultaneous exact receipts result in one commit and one replay",
            competing.Count(task => task.Result.Replayed) == 1 && competing.All(task => task.Result.State == TransferState.Received));
        AssertStock(destination, item, 2m, 16m, "04A-CONC-01 concurrent replay has one destination effect");
        Check("04A-CONC-01 one dependent document binds the operation", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocument AS child
            JOIN dbo.WarehouseTransfer AS transfer ON child.DependsOnDocumentId = transfer.DispatchDocumentId
            WHERE transfer.Id = @Id;
            """, ("@Id", confirmed.Id)) is 1);
    }

    private void RejectUnreceivableCost()
    {
        var item = AddProduct("COST-BOUND");
        const decimal maxCost = 9999999999999.999999m;
        Seed(source, item, 1m, maxCost);
        var confirmed = Change(Save(new TransferDraftLine(item, each, 0.000001m)), TransferAction.Confirm);
        var operation = Guid.NewGuid();
        Reject("04A-VAL-02 rejects a dispatch whose rounded value implies an out-of-range receiving cost", "InventoryValuationOverflow",
            () => Change(confirmed, TransferAction.Dispatch, operation));
        Check("04A-VAL-02 cost rejection commits no stock command", !HasOperation(operation));
        AssertStock(source, item, 1m, maxCost, "04A-VAL-02 cost rejection preserves exact source projection");
    }

    private void ReceiveWideExactAmount()
    {
        var item = AddProduct("WIDE-AMOUNT");
        const decimal quantity = 100000000m;
        const decimal price = 1000000000000m;
        const decimal amount = 100000000000000000000m;
        Seed(source, item, quantity, price);
        var confirmed = Change(Save(new TransferDraftLine(item, each, quantity)), TransferAction.Confirm);
        var dispatched = Change(confirmed, TransferAction.Dispatch, Guid.NewGuid());
        var operation = Guid.NewGuid();
        var received = Change(dispatched, TransferAction.Receive, operation);
        Check("04A-VAL-03 wide exact amount fits the receipt binding without intermediate SQL overflow",
            received.State == TransferState.Received && LedgerMatches(operation, destination, item, quantity, amount));
        AssertStock(destination, item, quantity, amount, "04A-VAL-03 wide exact destination value reconciles");
    }

    private void AuthorizedScopeOnRetry()
    {
        var item = AddProduct("SCOPE");
        Seed(source, item, 1m, 4m);
        var draft = Save(new TransferDraftLine(item, each, 1m));
        var confirmed = Change(draft, TransferAction.Confirm);
        var operation = Guid.NewGuid();
        var dispatched = Change(confirmed, TransferAction.Dispatch, operation);
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Destination;",
            ("@User", actor), ("@Destination", destination));
        try
        {
            Reject("04A-SEC-01 dispatch replay requires destination scope", "WarehouseScopeDenied", () =>
                Change(confirmed, TransferAction.Dispatch, operation));
            Reject("04A-SEC-01 inspection requires destination scope", "WarehouseScopeDenied", () => Commit(work =>
                new TransferWorkflow(context).Inspect(work, confirmed.Id, confirmed.Revision, TransferAction.Dispatch, operation)));
            Reject("04A-SEC-01 receipt requires destination scope", "WarehouseScopeDenied", () =>
                Change(dispatched, TransferAction.Receive, Guid.NewGuid()));
        }
        finally { AddGrant(observer, actor, destination); }
        Check("04A-SEC-01 restoring scope restores authorized replay without changes",
            Change(confirmed, TransferAction.Dispatch, operation) == dispatched with { Replayed = true });
    }

    private static InventoryFixtureContext Context(int user) => new(Principal(user), WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm,
        WarehousePermissionKeys.Post, WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Reverse,
        WarehousePermissionKeys.PostNegativeStock, WarehousePermissionKeys.ManageNegativeStock);

    private int AddProduct(string suffix, bool physical = true) => CreateProduct(observer, "04A-" + suffix, each, group, physical);

    private static int InsertName(IDbConnection sql, string table, string name) => (int)Execute(sql,
        $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

    private void SetConversion(int product, decimal factor) => Execute(observer, """
        INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Carton, @Factor);
        """, ("@Product", product), ("@Carton", carton), ("@Factor", factor));

    private long NextSource() => Interlocked.Increment(ref stockDocumentId) + 40000000410L;

    private void Seed(int warehouse, int product, decimal quantity, decimal price) => Commit(work =>
        new QuantityPosting(context).Post(work, new(Guid.NewGuid(), "GoodsReceive", NextSource(), Date,
            [new(1, warehouse, product, each, quantity, AcquisitionUnitCost: price)])));

    private TransferResult Save(params TransferDraftLine[] lines) => Commit(work =>
        new TransferWorkflow(context).Save(work, null, null, source, destination, Date, lines));

    private TransferResult Change(TransferResult transfer, TransferAction action, Guid? operation = null,
        string? reason = null, DateOnly? receiptDate = null) => Commit(work =>
        new TransferWorkflow(context).Change(work, transfer.Id, transfer.Revision, action, operation, reason, receiptDate));

    private T Commit<T>(Func<IUnitOfWork, T> command)
    {
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var result = command(work);
        work.Commit();
        return result;
    }

    private void Commit(Action<IUnitOfWork> command) => Commit(work => { command(work); return true; });

    private bool HasOperation(Guid operation) => Execute(observer,
        "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation;", ("@Operation", operation)) is 1;

    private bool LedgerMatches(Guid operation, int warehouse, int product, decimal quantity, decimal value) => Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Operation AND WarehouseId = @Warehouse
            AND ProductId = @Product AND QuantityDelta = @Quantity AND ValueDelta = @Value;
        """, ("@Operation", operation), ("@Warehouse", warehouse), ("@Product", product), ("@Quantity", quantity), ("@Value", value)) is 1;

    private void AssertStock(int warehouse, int product, decimal quantity, decimal value, string assertion) => Check(assertion,
        Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryBalance AS balance
            CROSS APPLY (SELECT SUM(QuantityDelta) AS Quantity, SUM(ValueDelta) AS Value
                FROM dbo.InventoryLedger WHERE WarehouseId = @Warehouse AND ProductId = @Product) AS movements
            CROSS APPLY (SELECT COALESCE(SUM(adjustment.ValueDelta), 0) AS Value
                FROM dbo.InventoryValueAdjustment AS adjustment JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
                WHERE receipt.WarehouseId = @Warehouse AND receipt.ProductId = @Product) AS settlement
            WHERE balance.WarehouseId = @Warehouse AND balance.ProductId = @Product AND balance.BaseUnitMeasureId = @Each
                AND balance.OnHandQuantity = @Quantity AND balance.InventoryValue = @Value
                AND balance.OnHandQuantity = movements.Quantity
                AND balance.InventoryValue = CONVERT(decimal(28,6), movements.Value) + CONVERT(decimal(28,6), settlement.Value);
            """, ("@Warehouse", warehouse), ("@Product", product), ("@Each", each), ("@Quantity", quantity), ("@Value", value)) is 1);

}
