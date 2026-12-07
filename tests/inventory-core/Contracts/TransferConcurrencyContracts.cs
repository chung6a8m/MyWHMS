using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class TransferConcurrencyContracts(string connectionString, IDbConnection observer, int actor,
    int source, int destination, int unit, int group)
{
    private static readonly DateOnly Date = new(2026, 12, 7);
    private readonly TransferWorkflow transfers = new(Context(actor));
    private readonly InventoryReservations reservations = new(Context(actor));
    private long stockDocumentId = 40000004400L;

    public static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var source = CreateWarehouse(observer, "04A concurrency source");
        var destination = CreateWarehouse(observer, "04A concurrency destination");
        var actor = CreateUser(observer, "04a-concurrency-operator");
        AddGrant(observer, actor, source);
        AddGrant(observer, actor, destination);
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('04A concurrency unit');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('04A concurrency group');")!;
        var fixture = new TransferConcurrencyContracts(connectionString, observer, actor, source, destination, unit, group);
        fixture.ReceiptFaultRollsBackSavepoint();
        fixture.GrantRevocationWaitsForDispatch();
        fixture.ReservationSerializesWithDispatch();
        fixture.OppositeRoutesConserveQuantityAndValue();
        fixture.ReceiptReversalProtectsReservation();
    }

    private void ReceiptFaultRollsBackSavepoint()
    {
        var product = Item("COMMAND-FAULT");
        Seed(source, product, 3m, 11m);
        Seed(destination, product, 2m, 7m);
        var dispatched = Dispatch(Confirm(product, 3m));
        var operation = Guid.NewGuid();
        const string fault = "CK_04A_ReceiveCommandFault";
        Execute(observer, $"""
            ALTER TABLE dbo.WarehouseTransferCommand ADD CONSTRAINT {fault}
                CHECK (OperationId <> CONVERT(uniqueidentifier, '{operation:D}'));
            """);
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            var matched = false;
            try
            {
                transfers.Change(work, dispatched.Id, dispatched.Revision, TransferAction.Receive, operation);
            }
            catch (SqlException error) when (error.Number == 547 && error.Message.Contains(fault, StringComparison.Ordinal))
            {
                matched = true;
            }
            Check("04A-TXN-02 injected command constraint rejects receipt after stock posting", matched);
            Check("04A-TXN-02 receipt failure leaves the caller transaction committable",
                Execute(writer, "SELECT CONVERT(int, XACT_STATE());") is 1);
            Check("04A-TXN-02 receipt failure removes all staged effects inside the still-active transaction",
                NoOperation(writer, operation) && ChildCount(writer, dispatched.Id) == 0 &&
                TransferMatches(writer, dispatched, effectiveReceipt: false));
            work.Commit();
        }
        finally
        {
            Execute(observer, $"ALTER TABLE dbo.WarehouseTransferCommand DROP CONSTRAINT {fault};");
        }
        Check("04A-TXN-02 committing after the rejected receipt preserves the dispatched transfer",
            NoOperation(observer, operation) && ChildCount(observer, dispatched.Id) == 0 &&
            TransferMatches(observer, dispatched, effectiveReceipt: false));
        AssertStock(source, product, 0m, 0m, 0m, "04A-TXN-02 dispatched issue remains committed");
        AssertStock(destination, product, 2m, 14m, 0m, "04A-TXN-02 original destination quantity and value survive");

        var received = Change(dispatched, TransferAction.Receive, operation);
        Check("04A-TXN-02 retry of the same receipt GUID commits one dependent receipt and one exact command",
            received is { State: TransferState.Received, Replayed: false } &&
            TransferMatches(observer, received, effectiveReceipt: true) && ChildCount(observer, dispatched.Id) == 1 &&
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.WarehouseTransferCommand AS command
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId = command.OperationId
                WHERE command.OperationId = @Operation AND command.TransferId = @TransferId AND command.InputRevision = @InputRevision
                    AND movement.QuantityDelta = 3 AND movement.ValueDelta = 33;
                """, ("@Operation", operation), ("@TransferId", dispatched.Id), ("@InputRevision", dispatched.Revision)) is 1);
        AssertStock(destination, product, 5m, 47m, 0m, "04A-TXN-02 exact retry applies receipt quantity and value once");
    }

    private void GrantRevocationWaitsForDispatch()
    {
        var product = Item("GRANT-RACE");
        Seed(source, product, 2m, 9m);
        var confirmed = Confirm(product, 2m);
        var operation = Guid.NewGuid();
        var outcome = Race("04A-SEC-02 destination grant revocation waits for authorized dispatch",
            work => transfers.Change(work, confirmed.Id, confirmed.Revision, TransferAction.Dispatch, operation),
            work => Execute(work.Connection, """
                DELETE dbo.UserWarehouseGrant WHERE UserId = @Actor AND WarehouseId = @Destination;
                """, ("@Actor", actor), ("@Destination", destination)));
        Check("04A-SEC-02 revocation completes after the authorized transfer commits", outcome is null &&
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.UserWarehouseGrant WHERE UserId = @Actor AND WarehouseId = @Destination;
                """, ("@Actor", actor), ("@Destination", destination)) is 0);
        try
        {
            var dispatched = new TransferResult(confirmed.Id, confirmed.Revision + 1, TransferState.Dispatched);
            Check("04A-SEC-02 authorized dispatch has one committed command and no dependent receipt",
                TransferMatches(observer, dispatched, effectiveReceipt: false) && ChildCount(observer, dispatched.Id) == 0 &&
                Execute(observer, "SELECT COUNT(*) FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation;",
                    ("@Operation", operation)) is 1);
            AssertStock(source, product, 0m, 0m, 0m, "04A-SEC-02 authorized dispatch commits before revocation");
            Reject("04A-SEC-02 same request context rechecks revoked destination scope on exact replay", "WarehouseScopeDenied",
                () => Change(confirmed, TransferAction.Dispatch, operation));
            Reject("04A-SEC-02 same request context rechecks revoked destination scope on receipt", "WarehouseScopeDenied",
                () => Change(dispatched, TransferAction.Receive, Guid.NewGuid()));
        }
        finally { AddGrant(observer, actor, destination); }
    }

    private void ReservationSerializesWithDispatch()
    {
        const long order = 40000004501L;
        var product = Item("RESERVATION-RACE");
        Seed(source, product, 3m, 5m);
        var confirmed = Confirm(product, 2m);
        var issue = Guid.NewGuid();
        var outcome = Race("04A-CONC-02 dispatch waits for a reservation on the same source stock key",
            work => reservations.Confirm(work, order, [new(1, source, product, unit, 2m)]),
            work => transfers.Change(work, confirmed.Id, confirmed.Revision, TransferAction.Dispatch, issue));
        Check("04A-CONC-02 blocked dispatch observes committed reservation, then rejects without an issue",
            outcome == "ReservedStockProtected" && NoOperation(observer, issue) &&
            TransferMatches(observer, confirmed, effectiveReceipt: false) && ChildCount(observer, confirmed.Id) == 0);
        AssertStock(source, product, 3m, 15m, 2m, "04A-CONC-02 the winning reservation preserves stock and value");

        Commit(work => reservations.Release(work, order, ReservationRelease.Cancel));
        var dispatched = Dispatch(confirmed, issue);
        Check("04A-CONC-02 the original dispatch GUID commits after the reserved stock is released",
            dispatched is { State: TransferState.Dispatched, Replayed: false } &&
            TransferMatches(observer, dispatched, effectiveReceipt: false));
        AssertStock(source, product, 1m, 5m, 0m, "04A-CONC-02 successful retry consumes only its own quantity and value");
    }

    private void OppositeRoutesConserveQuantityAndValue()
    {
        var product = Item("OPPOSITE-ROUTES");
        Seed(source, product, 5m, 11m);
        Seed(destination, product, 4m, 7m);
        var outbound = Confirm(product, 2m, source, destination);
        var inbound = Confirm(product, 3m, destination, source);
        var outboundIssue = Guid.NewGuid();
        var inboundIssue = Guid.NewGuid();
        var (outboundDispatched, inboundDispatched) = RunTogether(outbound, outboundIssue, inbound, inboundIssue, TransferAction.Dispatch);
        Check("04A-CONC-03 both opposite-route dispatches commit without retries",
            outboundDispatched is { State: TransferState.Dispatched, Replayed: false } &&
            inboundDispatched is { State: TransferState.Dispatched, Replayed: false });
        AssertStock(source, product, 3m, 33m, 0m, "04A-CONC-03 first warehouse preserves its remaining local cost");
        AssertStock(destination, product, 1m, 7m, 0m, "04A-CONC-03 second warehouse preserves its remaining local cost");

        var outboundReceipt = Guid.NewGuid();
        var inboundReceipt = Guid.NewGuid();
        var (outboundReceived, inboundReceived) = RunTogether(outboundDispatched, outboundReceipt, inboundDispatched,
            inboundReceipt, TransferAction.Receive);
        Check("04A-CONC-03 both opposite-route receipts commit with matching transfer revisions and effective receipt links",
            outboundReceived is { State: TransferState.Received, Replayed: false } &&
            inboundReceived is { State: TransferState.Received, Replayed: false } &&
            TransferMatches(observer, outboundReceived, effectiveReceipt: true) && TransferMatches(observer, inboundReceived, effectiveReceipt: true));
        Check("04A-CONC-03 four bindings preserve the original quantity and value on each route",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.WarehouseTransferCommand WHERE TransferId IN (@Outbound, @Inbound);
                """, ("@Outbound", outbound.Id), ("@Inbound", inbound.Id)) is 4 &&
            LegMatches(outbound.Id, TransferAction.Dispatch, outboundIssue, source, product, -2m, -22m) &&
            LegMatches(outbound.Id, TransferAction.Receive, outboundReceipt, destination, product, 2m, 22m) &&
            LegMatches(inbound.Id, TransferAction.Dispatch, inboundIssue, destination, product, -3m, -21m) &&
            LegMatches(inbound.Id, TransferAction.Receive, inboundReceipt, source, product, 3m, 21m));
        AssertStock(source, product, 6m, 54m, 0m, "04A-CONC-03 first warehouse incorporates the second warehouse's carrying value");
        AssertStock(destination, product, 3m, 29m, 0m, "04A-CONC-03 second warehouse incorporates the first warehouse's carrying value");
    }

    private (TransferResult First, TransferResult Second) RunTogether(TransferResult first, Guid firstOperation,
        TransferResult second, Guid secondOperation, TransferAction action)
    {
        using var gate = new Barrier(2);
        Task<TransferResult> Start(TransferResult transfer, Guid operation) => Task.Run(() => Commit(work =>
        {
            if (!gate.SignalAndWait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException($"Both opposite-route {action} transactions must reach the start barrier.");
            return transfers.Change(work, transfer.Id, transfer.Revision, action, operation);
        }));

        var results = Task.WhenAll(Start(first, firstOperation), Start(second, secondOperation))
            .WaitAsync(TimeSpan.FromSeconds(30)).GetAwaiter().GetResult();
        return (results[0], results[1]);
    }

    private bool LegMatches(long transfer, TransferAction action, Guid operation, int warehouse, int product, decimal quantity, decimal value) =>
        Execute(observer, """
            SELECT COUNT(*) FROM dbo.WarehouseTransferCommand AS command
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = command.OperationId
            WHERE command.OperationId = @Operation AND command.TransferId = @Transfer AND command.Action = @Action
                AND movement.WarehouseId = @Warehouse AND movement.ProductId = @Product
                AND movement.QuantityDelta = @Quantity AND movement.ValueDelta = @Value;
            """, ("@Operation", operation), ("@Transfer", transfer), ("@Action", (byte)action), ("@Warehouse", warehouse),
            ("@Product", product), ("@Quantity", quantity), ("@Value", value)) is 1;

    private void ReceiptReversalProtectsReservation()
    {
        const long order = 40000004502L;
        const string reason = "Correct the reserved receipt";
        var product = Item("RECEIPT-RESERVATION");
        Seed(source, product, 2m, 5m);
        var dispatched = Dispatch(Confirm(product, 2m));
        var received = Change(dispatched, TransferAction.Receive, Guid.NewGuid());
        Commit(work => reservations.Confirm(work, order, [new(1, destination, product, unit, 1m)]));
        var reversal = Guid.NewGuid();
        Reject("04A-REV-02 receipt reversal cannot consume an existing destination reservation", "ReservedStockProtected",
            () => Change(received, TransferAction.ReverseReceipt, reversal, reason));
        Check("04A-REV-02 rejected compensation preserves effective receipt and creates no reversal binding",
            NoOperation(observer, reversal) && TransferMatches(observer, received, effectiveReceipt: true));
        AssertStock(destination, product, 2m, 10m, 1m, "04A-REV-02 receipt and allocation remain fully valued");

        Commit(work => reservations.Release(work, order, ReservationRelease.Cancel));
        var reversed = Change(received, TransferAction.ReverseReceipt, reversal, reason);
        Check("04A-REV-02 original reversal GUID restores transit after the destination reservation is released",
            reversed is { State: TransferState.Dispatched, Replayed: false } &&
            TransferMatches(observer, reversed, effectiveReceipt: false) &&
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Reversal AND WarehouseId = @Destination
                    AND QuantityDelta = -2 AND ValueDelta = -10;
                """, ("@Reversal", reversal), ("@Destination", destination)) is 1);
        AssertStock(destination, product, 0m, 0m, 0m, "04A-REV-02 retry compensates exact quantity and value");
    }

    private string? Race(string assertion, Action<IUnitOfWork> lead, Action<IUnitOfWork> wait)
    {
        using var first = OpenConnection(connectionString);
        using var second = OpenConnection(connectionString);
        var leader = (int)Execute(first, "SELECT CONVERT(int, @@SPID);")!;
        var waiter = (int)Execute(second, "SELECT CONVERT(int, @@SPID);")!;
        using var leading = BusinessUnitOfWork.Begin(first);
        lead(leading);
        var pending = Task.Run(() =>
        {
            using var work = BusinessUnitOfWork.Begin(second);
            try
            {
                wait(work);
                work.Commit();
                return (string?)null;
            }
            catch (ValidationError error)
            {
                return error.ErrorCode;
            }
        });
        try
        {
            var elapsed = Stopwatch.StartNew();
            var blocked = false;
            while (!pending.IsCompleted && elapsed.Elapsed < TimeSpan.FromSeconds(5))
            {
                blocked = Execute(observer, """
                    SELECT 1 FROM sys.dm_exec_requests
                    WHERE session_id = @Waiter AND blocking_session_id = @Leader AND LEFT(wait_type, 6) = 'LCK_M_';
                    """, ("@Waiter", waiter), ("@Leader", leader)) is 1;
                if (blocked)
                    break;
                Thread.Sleep(20);
            }
            Check(assertion, blocked);
            leading.Commit();
        }
        finally
        {
            leading.Dispose();
            pending.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
        }
        return pending.GetAwaiter().GetResult();
    }

    private static InventoryFixtureContext Context(int user) => new(Principal(user), WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post,
        WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Reverse);

    private int Item(string suffix) => CreateProduct(observer, "04A-" + suffix, unit, group);

    private void Seed(int warehouse, int product, decimal quantity, decimal unitCost) =>
        Commit(work => new QuantityPosting(Context(actor)).Post(work, new(Guid.NewGuid(), "GoodsReceive", ++stockDocumentId,
            Date, [new(1, warehouse, product, unit, quantity, AcquisitionUnitCost: unitCost)])));

    private TransferResult Confirm(int product, decimal quantity) => Confirm(product, quantity, source, destination);

    private TransferResult Confirm(int product, decimal quantity, int fromWarehouse, int toWarehouse) => Commit(work =>
    {
        var draft = transfers.Save(work, null, null, fromWarehouse, toWarehouse, Date, [new(product, unit, quantity)]);
        return transfers.Change(work, draft.Id, draft.Revision, TransferAction.Confirm);
    });

    private TransferResult Dispatch(TransferResult transfer, Guid? operation = null) =>
        Change(transfer, TransferAction.Dispatch, operation ?? Guid.NewGuid());

    private TransferResult Change(TransferResult transfer, TransferAction action, Guid operation, string? reason = null) =>
        Commit(work => transfers.Change(work, transfer.Id, transfer.Revision, action, operation, reason));

    private T Commit<T>(Func<IUnitOfWork, T> action)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = action(work);
        work.Commit();
        return result;
    }

    private static int ChildCount(IDbConnection connection, long transfer) => (int)Execute(connection, """
        SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
        JOIN dbo.InventoryDocument AS child ON child.DependsOnDocumentId = transfer.DispatchDocumentId
        WHERE transfer.Id = @Transfer;
        """, ("@Transfer", transfer))!;

    private static bool NoOperation(IDbConnection connection, Guid operation) => Execute(connection, """
        SELECT IIF(EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @Operation)
            OR EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE OperationId = @Operation)
            OR EXISTS (SELECT 1 FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation), 0, 1);
        """, ("@Operation", operation)) is 1;

    private static bool TransferMatches(IDbConnection connection, TransferResult transfer, bool effectiveReceipt) => Execute(connection, """
        SELECT COUNT(*) FROM dbo.WarehouseTransfer
        WHERE Id = @Id AND State = @State AND Revision = @Revision AND IIF(ReceiptDocumentId IS NULL, 0, 1) = @Receipt;
        """, ("@Id", transfer.Id), ("@State", (byte)transfer.State), ("@Revision", transfer.Revision),
        ("@Receipt", effectiveReceipt ? 1 : 0)) is 1;

    private void AssertStock(int warehouse, int product, decimal quantity, decimal value, decimal reserved, string assertion) =>
        Check(assertion, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryBalance AS balance
            CROSS APPLY (SELECT SUM(QuantityDelta) AS Quantity, SUM(ValueDelta) AS Value FROM dbo.InventoryLedger
                WHERE WarehouseId = @Warehouse AND ProductId = @Product) AS movements
            WHERE balance.WarehouseId = @Warehouse AND balance.ProductId = @Product AND balance.BaseUnitMeasureId = @Unit
                AND balance.OnHandQuantity = @Quantity AND balance.InventoryValue = @Value AND balance.ReservedQuantity = @Reserved
                AND balance.OnHandQuantity = movements.Quantity AND balance.InventoryValue = movements.Value;
            """, ("@Warehouse", warehouse), ("@Product", product), ("@Unit", unit), ("@Quantity", quantity), ("@Value", value),
            ("@Reserved", reserved)) is 1);
}
