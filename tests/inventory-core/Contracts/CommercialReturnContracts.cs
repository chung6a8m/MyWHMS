using System.Data;
using System.Diagnostics;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Returns;
using MyWHMS.Sales;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class CommercialReturnContracts : IDisposable
{
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid RestartPost = Guid.Parse("7962851f-f8c8-489b-976d-a25fa372dba1");
    private static readonly Guid RestartReverse = Guid.Parse("7962851f-f8c8-489b-976d-a25fa372dba2");
    private const string Actor = "whms-05a-return-writer";
    private const string Reason = "Return fixture correction";
    private const string Purchase = "PurchaseReturn";
    private const string Sales = "SalesReturn";
    private readonly string connectionString;
    private readonly IDbConnection observer;
    private readonly InventoryFixtureContext context;
    private readonly PurchaseOrders purchasing;
    private readonly SalesOrders selling;
    private readonly CommercialReturns returns;
    private readonly int warehouse;
    private readonly int otherWarehouse;
    private readonly int each;
    private readonly int carton;
    private readonly int unsupportedUnit;
    private readonly int group;
    private readonly int vendor;
    private readonly int customer;
    private readonly int user;
    private long directSourceId = 600_000_000;

    private CommercialReturnContracts(string connectionString)
    {
        this.connectionString = connectionString;
        observer = OpenConnection(connectionString);
        warehouse = CreateWarehouse(observer, "05A Return Warehouse");
        otherWarehouse = CreateWarehouse(observer, "05A Other Warehouse");
        user = CreateUser(observer, Actor);
        AddGrant(observer, user, warehouse);
        context = FullContext(user);
        purchasing = new(context);
        selling = new(context);
        returns = new(context);
        each = InsertName("UnitMeasure", "05A Each");
        carton = InsertName("UnitMeasure", "05A Case");
        unsupportedUnit = InsertName("UnitMeasure", "05A Unrelated Unit");
        group = InsertName("ProductGroup", "05A Products");
        vendor = Partner("Vendor");
        customer = Partner("Customer");
    }

    internal static void Run(string connectionString)
    {
        using var fixture = new CommercialReturnContracts(connectionString);
        fixture.VerifyClosedOrdersAndCumulativeValue();
        fixture.VerifyFrozenUnitsAndMidpoint();
        fixture.VerifyDependencies(Purchase);
        fixture.VerifyDependencies(Sales);
        fixture.VerifyCapAndRollback();
        fixture.VerifyReservationsAndDeficits();
        fixture.VerifyScope();
        fixture.VerifyConcurrentReturn();
        fixture.VerifyConcurrentSourceReversal();
        fixture.SeedRestart();
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var connection = OpenConnection(connectionString);
        var user = (int)Execute(connection, "SELECT UserId FROM dbo.Users WHERE Username = @Actor;", ("@Actor", Actor))!;
        var facts = connection.Query<RestartFacts>("""
            SELECT document.Id, document.Revision, CONVERT(varchar(33), posting.PostedAtUtc, 126) AS PostedAt,
                CONVERT(varchar(33), reversal.PostedAtUtc, 126) AS ReversedAt
            FROM dbo.InventoryDocument AS document
            JOIN dbo.InventoryOperation AS posting ON posting.OperationId = document.PostedOperationId
            JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = document.ReversalOperationId
            WHERE document.PostedOperationId = @RestartPost AND document.ReversalOperationId = @RestartReverse;
            """, new { RestartPost, RestartReverse }).Single();
        using (var work = BusinessUnitOfWork.Begin(connection))
        {
            var service = new CommercialReturns(FullContext(user));
            var posting = service.Post(work, facts.Id, facts.Revision - 2, RestartPost);
            var reversal = service.Reverse(work, facts.Id, facts.Revision - 1, RestartReverse, "  " + Reason + "  ");
            Check("05A-REC-01 new process recovers the prior Posted response after reversal",
                posting == new InventoryDocumentResult(facts.Id, facts.Revision - 1, InventoryDocumentState.Posted, RestartPost, true));
            Check("05A-REC-01 new process recovers the exact Reversed response with normalized reason",
                reversal == new InventoryDocumentResult(facts.Id, facts.Revision, InventoryDocumentState.Reversed, RestartReverse, true));
            Check("05A-REC-01 exact inspection succeeds in the new process",
                service.Inspect(work, facts.Id, facts.Revision - 2, RestartPost, null, reverse: false) == "Committed" &&
                service.Inspect(work, facts.Id, facts.Revision - 1, RestartReverse, Reason, reverse: true) == "Committed");
            Check("05A-REC-01 stale revision, changed identity and changed reason are conflicts",
                service.Inspect(work, facts.Id, facts.Revision - 1, RestartPost, null, reverse: false) == "Conflicted" &&
                service.Inspect(work, facts.Id, facts.Revision - 2, Guid.NewGuid(), null, reverse: false) == "Conflicted" &&
                service.Inspect(work, facts.Id, facts.Revision - 1, RestartReverse, "Other reason", reverse: true) == "Conflicted");
            work.Commit();
        }
        Check("05A-REC-01 restart preserves the two immutable movements and original audit times",
            Execute(connection, """
                SELECT COUNT(*) FROM dbo.InventoryLedger AS movement
                JOIN dbo.InventoryOperation AS posting ON posting.OperationId = movement.OperationId
                JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = movement.Id
                JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = compensation.OperationId
                WHERE posting.OperationId = @Post AND reversal.OperationId = @Reverse
                  AND CONVERT(varchar(33), posting.PostedAtUtc, 126) = @PostedAt AND CONVERT(varchar(33), reversal.PostedAtUtc, 126) = @ReversedAt
                  AND movement.QuantityDelta = -1 AND movement.ValueDelta = -33.333333
                  AND compensation.QuantityDelta = 1 AND compensation.ValueDelta = 33.333333;
                """, ("@Post", RestartPost), ("@Reverse", RestartReverse), ("@PostedAt", facts.PostedAt), ("@ReversedAt", facts.ReversedAt)) is 1);
    }

    private void VerifyClosedOrdersAndCumulativeValue()
    {
        foreach (var kind in new[] { Purchase, Sales })
        {
            var product = Product(kind, caseFactor: 3m);
            var (order, receipt) = Receive(product, carton, 1m, 100m);
            var source = receipt.Id;
            var sign = -1m;
            SalesOrderResult? closedSale = null;
            if (kind == Purchase)
                Commit(work => purchasing.Close(work, order.Id, OrderRevision("PurchaseOrder", order.Id)));
            else
            {
                var (sale, delivery) = Deliver(product, carton, 1m);
                source = delivery.Id;
                sign = 1m;
                closedSale = Commit(work => selling.Close(work, sale.Id, OrderRevision("SalesOrder", sale.Id)));
            }

            var expected = new[] { 33.333333m, 33.333334m, 33.333333m };
            var documents = expected.Select(_ => Confirm(kind, source, new CommercialReturnDraftLine(1, each, 1m))).ToArray();
            var excess = Confirm(kind, source, new CommercialReturnDraftLine(1, each, 0.000001m));
            for (var index = 0; index < documents.Length; index++)
                AssertMovement(Post(documents[index]), source, 1, product, sign, sign * expected[index],
                    $"05A-VAL-01 {kind} cumulative allocation {index + 1} links to original line and authoritative value");
            AssertBalance(product, kind == Purchase ? 0m : 3m, 0m, kind == Purchase ? 0m : 100m,
                $"05A-QTY-01 {kind} cumulative quantity and value agree with the ledger and balance");
            if (kind == Purchase)
                Stock(product, 1m, 1m);
            var rejected = Guid.NewGuid();
            Reject("05A-QTY-01 " + kind + " microscopic overreturn", "InvalidInventoryReturn", () => Post(excess, rejected));
            AssertUnposted(excess, rejected, $"05A-TXN-01 {kind} rejected return leaves no operation or ledger row");

            if (kind == Purchase)
                Check("05A-RES-01 return from closed PO keeps original receipt, fulfillment and order state",
                    Execute(observer, """
                        SELECT COUNT(*) FROM dbo.PurchaseOrder AS orders
                        JOIN dbo.PurchaseReceipt AS receipt ON receipt.PurchaseOrderId = orders.Id
                        JOIN dbo.InventoryDocument AS doc ON doc.Id = receipt.DocumentId
                        JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = doc.PostedOperationId
                        WHERE orders.Id = @Order AND orders.State = 3 AND doc.Id = @Source AND doc.State = 3
                            AND ledger.QuantityDelta = 3 AND ledger.ValueDelta = 100;
                        """, ("@Order", order.Id), ("@Source", source)) is 1);
            else
                AssertClosedSalesFacts(closedSale!, source);
        }
    }

    private void VerifyFrozenUnitsAndMidpoint()
    {
        var product = Product("FROZEN", caseFactor: 3m);
        var (_, receipt) = Receive(product, carton, 1m, 100m);
        Execute(observer, "UPDATE dbo.ProductUnitConversion SET Factor = 4 WHERE ProductId = @Product AND UnitMeasureId = @Unit;",
            ("@Product", product), ("@Unit", carton));
        RejectBusiness("05A-UOM-01 rejects an unrelated unit", () => Save(Purchase, receipt.Id, new CommercialReturnDraftLine(1, unsupportedUnit, 1m)));
        var sourceUnits = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, carton, 0.5m));
        Execute(observer, "DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Unit;",
            ("@Product", product), ("@Unit", carton));
        var baseUnits = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1.5m));
        AssertSnapshot(sourceUnits.Id, carton, 0.5m, 3m, 1.5m, "05A-UOM-01 return freezes source factor despite a later configuration edit");
        AssertSnapshot(baseUnits.Id, each, 1.5m, 1m, 1.5m, "05A-UOM-01 return accepts base UOM after conversion removal");
        AssertMovement(Post(sourceUnits), receipt.Id, 1, product, -1.5m, -50m,
            "05A-UOM-01 original UOM remains postable after conversion removal");
        AssertMovement(Post(baseUnits), receipt.Id, 1, product, -1.5m, -50m,
            "05A-UOM-01 base UOM draws on the same original quantity and value");
        AssertBalance(product, 0m, 0m, 0m, "05A-UOM-01 mixed input units drain the exact original quantity and value");

        var tiny = Product("MIDPOINT", caseFactor: 2m);
        var (_, midpoint) = Receive(tiny, carton, 1m, 0.000001m);
        AssertMovement(Post(Confirm(Purchase, midpoint.Id, new CommercialReturnDraftLine(1, each, 1m))), midpoint.Id, 1, tiny, -1m, 0m,
            "05A-VAL-01 midpoint allocates zero at the even six-place boundary");
        AssertMovement(Post(Confirm(Purchase, midpoint.Id, new CommercialReturnDraftLine(1, each, 1m))), midpoint.Id, 1, tiny, -1m, -0.000001m,
            "05A-VAL-01 final return allocates the remaining millionth");
        var free = Product("ZERO");
        var (_, zero) = Receive(free, each, 1m, 0m);
        AssertMovement(Post(Confirm(Purchase, zero.Id, new CommercialReturnDraftLine(1, each, 1m))), zero.Id, 1, free, -1m, 0m,
            "05A-VAL-01 zero is a valid posted original value and return allocation");
    }

    private void VerifyDependencies(string kind)
    {
        var product = Product("DEPENDENT-" + kind);
        var (_, receipt) = Receive(product, each, 2m, 10m);
        var source = receipt.Id;
        Action reverseSource = () => Commit(work => purchasing.ReverseReceipt(work, receipt.Id, receipt.Revision, Guid.NewGuid(), Reason));
        if (kind == Sales)
        {
            var (_, delivery) = Deliver(product, each, 2m);
            source = delivery.Id;
            reverseSource = () => Commit(work => selling.ReverseDelivery(work, delivery.Id, delivery.Revision, Guid.NewGuid(), Reason));
        }

        var draft = Save(kind, source, new CommercialReturnDraftLine(1, each, 1m));
        Reject($"05A-REV-01 {kind} pending Draft blocks reversing the source", "InventoryReversalHasDependents", reverseSource);
        var confirmed = Commit(work => returns.Confirm(work, draft.Id, draft.Revision));
        Reject($"05A-REV-01 {kind} pending Confirmed blocks reversing the source", "InventoryReversalHasDependents", reverseSource);
        Commit(work => returns.Cancel(work, confirmed.Id, confirmed.Revision));

        var posted = Post(Confirm(kind, source, new CommercialReturnDraftLine(1, each, 2m)));
        Reject($"05A-REV-01 {kind} effective return blocks reversing the source", "InventoryReversalHasDependents", reverseSource);
        var reversed = Reverse(posted);
        var sign = kind == Purchase ? 1m : -1m;
        Check($"05A-REV-01 {kind} compensation links and offsets the immutable return",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger AS compensation
                JOIN dbo.InventoryLedger AS posting ON posting.Id = compensation.ReversesLedgerId
                WHERE compensation.OperationId = @Reverse AND posting.OperationId = @Post
                    AND compensation.QuantityDelta = @Quantity AND compensation.ValueDelta = @Value
                    AND posting.QuantityDelta = -@Quantity AND posting.ValueDelta = -@Value;
                """, ("@Reverse", reversed.OperationId), ("@Post", posted.OperationId), ("@Quantity", sign * 2m), ("@Value", sign * 20m)) is 1);
        var replacement = Post(Confirm(kind, source, new CommercialReturnDraftLine(1, each, 2m)));
        AssertMovement(replacement, source, 1, product, -sign * 2m, -sign * 20m,
            $"05A-REV-01 {kind} reversal frees the exact quantity and original value");
        Reverse(replacement);
        reverseSource();
        Check($"05A-REV-01 {kind} source reverses after all returns are resolved", Execute(observer,
            "SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id = @Id AND State = 5;", ("@Id", source)) is 1);
        RejectBusiness($"05A-STATE-01 {kind} cannot return against reversed source", () => Save(kind, source, new CommercialReturnDraftLine(1, each, 1m)));
    }

    private void VerifyCapAndRollback()
    {
        var first = Product("MULTI-A");
        var second = Product("MULTI-B");
        var (_, receipt) = Receive([new(1, first, each, 2m, 8m), new(2, second, each, 2m, 5m)],
            [new(11, 1, each, 2m), new(21, 2, each, 2m)]);
        var (_, other) = Receive(Product("WRONG-LINE"), each, 1m, 3m);
        RejectBusiness("05A-QTY-01 purchase return rejects duplicate source line", () =>
            Save(Purchase, receipt.Id, new CommercialReturnDraftLine(11, each, 1m), new CommercialReturnDraftLine(11, each, 1m)));
        RejectBusiness("05A-QTY-01 purchase return rejects line from a different source", () =>
            Save(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m)));
        RejectBusiness("05A-QTY-01 sales return cannot select a purchase receipt", () =>
            Save(Sales, other.Id, new CommercialReturnDraftLine(1, each, 1m)));
        var invalid = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(11, each, 1m), new CommercialReturnDraftLine(21, each, 2m));
        Post(Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(21, each, 1m)));
        Stock(second, 1m, 5m);
        var broken = Guid.NewGuid();
        Reject("05A-QTY-01 late overreturn on second line rejects the entire posting", "InvalidInventoryReturn", () => Post(invalid, broken));
        AssertUnposted(invalid, broken, "05A-TXN-01 rejection leaves the whole multi-line return Confirmed");
        AssertBalance(first, 2m, 0m, 16m, "05A-TXN-01 rejection leaves the first stock key unchanged");
        AssertBalance(second, 2m, 0m, 10m, "05A-TXN-01 rejection leaves the second stock key unchanged");

        var valid = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(11, each, 1m), new CommercialReturnDraftLine(21, each, 1m));
        var failAtSeal = Guid.NewGuid();
        Execute(observer, $"ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_05A_ReturnFault CHECK (PostedOperationId <> '{failAtSeal:D}');");
        try
        {
            using var connection = OpenConnection(connectionString);
            Execute(connection, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(connection);
            RejectSql("05A-TXN-01 SQL fault at document seal after inventory writes", 547, () =>
                returns.Post(work, valid.Id, valid.Revision, failAtSeal));
            Check("05A-TXN-01 the outer transaction remains committable", Execute(connection, "SELECT CONVERT(int, XACT_STATE());") is 1);
            work.Commit();
        }
        finally
        {
            Execute(observer, "ALTER TABLE dbo.InventoryDocument DROP CONSTRAINT CK_05A_ReturnFault;");
        }
        AssertUnposted(valid, failAtSeal, "05A-TXN-01 savepoint rolls back operation, movements and return state");
        AssertBalance(first, 2m, 0m, 16m, "05A-TXN-01 failed seal leaves first stock key unchanged");
        AssertBalance(second, 2m, 0m, 10m, "05A-TXN-01 failed seal leaves second stock key unchanged");
        var posted = Post(valid, failAtSeal);
        AssertMovement(posted, receipt.Id, 11, first, -1m, -8m, "05A-TXN-01 exact retry posts the first line once");
        AssertMovement(posted, receipt.Id, 21, second, -1m, -5m, "05A-TXN-01 exact retry posts the second line once");
    }

    private void VerifyReservationsAndDeficits()
    {
        var reserved = Product("RESERVED");
        var (_, incoming) = Receive(reserved, each, 2m, 10m);
        var order = ConfirmSales(reserved, each, 2m);
        var outbound = Confirm(Purchase, incoming.Id, new CommercialReturnDraftLine(1, each, 1m));
        Reject("05A-RES-01 purchase return cannot consume active sales reservation", "ReservedStockProtected", () => Post(outbound));
        AssertBalance(reserved, 2m, 2m, 20m, "05A-RES-01 rejected purchase return leaves reservations and valuation intact");
        Commit(work => selling.Cancel(work, order.Id, OrderRevision("SalesOrder", order.Id)));

        var scarce = Product("SCARCE");
        var (_, scarceReceipt) = Receive(scarce, each, 2m, 5m);
        Stock(scarce, -2m);
        Commit(work => SetNegativePolicy(work, scarce));
        Reject("05A-NEG-01 purchase return cannot use negative-adjustment policy", "InsufficientOnHand", () =>
            Post(Confirm(Purchase, scarceReceipt.Id, new CommercialReturnDraftLine(1, each, 1m))));

        var residual = Product("RESIDUAL");
        var (_, original) = Receive(residual, each, 1m, 5m);
        Stock(residual, 1m, 1m);
        Stock(residual, -1m);
        Reject("05A-VAL-01 purchase return cannot leave value at zero quantity", "InventoryReturnValuationConflict", () =>
            Post(Confirm(Purchase, original.Id, new CommercialReturnDraftLine(1, each, 1m))));
        AssertBalance(residual, 1m, 0m, 3m, "05A-VAL-01 a valuation conflict leaves current stock unchanged");

        var deficit = Product("DEFICIT");
        Receive(deficit, each, 2m, 5m);
        var (sale, delivery) = Deliver(deficit, each, 1m);
        Commit(work => selling.Cancel(work, sale.Id, OrderRevision("SalesOrder", sale.Id)));
        Stock(deficit, 1m, 1m);
        Commit(work => SetNegativePolicy(work, deficit));
        var issue = Stock(deficit, -3m, documentType: "NegativeAdjustment", reason: "05A physical count deficit");
        var returned = Post(Confirm(Sales, delivery.Id, new CommercialReturnDraftLine(1, each, 1m)));
        AssertMovement(returned, delivery.Id, 1, deficit, 1m, 5m, "05A-VAL-01 sales return retains original valuation into a deficit after SO cancellation");
        Check("05A-VAL-01 one unit with provisional value 3 and sale return value 5 creates a negative 2 settlement",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryValueAdjustment AS adjustment
                JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
                JOIN dbo.InventoryLedger AS issue ON issue.Id = adjustment.IssueLedgerId
                WHERE receipt.OperationId = @Return AND issue.OperationId = @Issue AND adjustment.CoveredQuantity = 1
                  AND adjustment.ProvisionalValue = 3 AND adjustment.ReceiptValue = 5 AND adjustment.ValueDelta = -2;
                """, ("@Return", returned.OperationId), ("@Issue", issue.OperationId)) is 1);
        AssertBalance(deficit, 0m, 0m, 0m, "05A-VAL-01 sales return and linked value adjustment restore a zero balance");
        Reject("05A-REV-01 reversing a sales return cannot recreate deficit", "InventoryReversalWouldCreateDeficit", () => Reverse(returned));

        var latest = Product("LATER");
        Receive(latest, each, 2m, 2m);
        var (_, latestDelivery) = Deliver(latest, each, 1m);
        var latestReturn = Post(Confirm(Sales, latestDelivery.Id, new CommercialReturnDraftLine(1, each, 1m)));
        Stock(latest, 1m, 2m);
        Reject("05A-REV-01 later effective valuation blocks return reversal", "InventoryReversalNotLatest", () => Reverse(latestReturn));

        var reallocated = Product("REALLOCATED");
        Receive(reallocated, each, 1m, 4m);
        var (_, reallocatedDelivery) = Deliver(reallocated, each, 1m);
        var reallocatedReturn = Post(Confirm(Sales, reallocatedDelivery.Id, new CommercialReturnDraftLine(1, each, 1m)));
        ConfirmSales(reallocated, each, 1m);
        Reject("05A-REV-01 reversing sales return cannot consume another order's allocation", "ReservedStockProtected", () => Reverse(reallocatedReturn));
        AssertBalance(reallocated, 1m, 1m, 4m, "05A-RES-01 rejection preserves returned valuation and new order's reservation");
    }

    private void VerifyScope()
    {
        var (_, receipt) = Receive(Product("SCOPE"), each, 2m, 4m);
        var draft = new CommercialReturnDraft(Purchase, receipt.Id, Date, [new CommercialReturnDraftLine(1, each, 1m)]);
        var actor = CreateUser(observer, "whms-05a-wrong-warehouse");
        AddGrant(observer, actor, otherWarehouse);
        var denied = new CommercialReturns(FullContext(actor));
        RejectBusiness("05A-SEC-01 hidden source warehouse denies Create", () => Commit(work => denied.Save(work, null, null, draft)));
        var pending = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m));
        var operation = Guid.NewGuid();
        var readOnly = new CommercialReturns(new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.View));
        RejectBusiness("05A-SEC-01 View alone cannot post", () => Commit(work => readOnly.Post(work, pending.Id, pending.Revision, operation)));
        RejectBusiness("05A-SEC-01 hidden return denies command inspection", () =>
            Commit(work => denied.Inspect(work, pending.Id, pending.Revision, operation, null, reverse: false)));
        Post(pending, operation);
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;",
            ("@User", user), ("@Warehouse", warehouse));
        RejectBusiness("05A-SEC-01 same request context observes revocation on exact Post replay", () => Post(pending, operation));
        AddGrant(observer, user, warehouse);
    }

    private void VerifyConcurrentReturn()
    {
        var product = Product("RACE");
        var (_, receipt) = Receive(product, each, 1m, 10m);
        Stock(product, 1m, 10m);
        var first = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m));
        var second = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m));
        var competingOperation = Guid.NewGuid();
        InventoryDocumentResult posted = null!;
        var rejection = CallConcurrently(
            "05A-CONC-01 SQL observes competing return waiting on the first writer",
            work => posted = returns.Post(work, first.Id, first.Revision, Guid.NewGuid()),
            work => returns.Post(work, second.Id, second.Revision, competingOperation));
        Check("05A-CONC-01 competing submission checks the source line cap after the winner commits", rejection == "InvalidInventoryReturn");
        AssertUnposted(second, competingOperation, "05A-CONC-01 second return leaves no operation or ledger effect");
        AssertMovement(posted, receipt.Id, 1, product, -1m, -10m, "05A-CONC-01 winner consumes exactly the last returnable unit and its value");
        AssertBalance(product, 1m, 0m, 10m, "05A-CONC-01 exact reconciliation after simultaneous requests");
    }

    private void VerifyConcurrentSourceReversal()
    {
        var product = Product("SOURCE-RACE");
        var (_, receipt) = Receive(product, each, 2m, 3m);
        var pending = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m));
        var reversalId = Guid.NewGuid();
        InventoryDocumentResult posted = null!;
        var rejection = CallConcurrently(
            "05A-CONC-01 SQL observes source reversal wait for a posting return",
            work => posted = returns.Post(work, pending.Id, pending.Revision, Guid.NewGuid()),
            work => purchasing.ReverseReceipt(work, receipt.Id, receipt.Revision, reversalId, Reason));
        Check("05A-CONC-01 source reversal rechecks the effective return after posting commits", rejection == "InventoryReversalHasDependents");
        Check("05A-TXN-01 source stays Posted and failed reversal does not claim its command ID", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id = @Id AND State = 3 AND ReversalOperationId IS NULL
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @Reverse);
            """, ("@Id", receipt.Id), ("@Reverse", reversalId)) is 1);
        AssertMovement(posted, receipt.Id, 1, product, -1m, -3m, "05A-CONC-01 concurrent source reversal preserves the committed return");
        AssertBalance(product, 1m, 0m, 3m, "05A-CONC-01 only the return affects stock when source reversal races");
    }

    private string? CallConcurrently(string waitingLabel, Action<IUnitOfWork> stage, Action<IUnitOfWork> attempt)
    {
        using var writer = OpenConnection(connectionString);
        using var waiter = OpenConnection(connectionString);
        var writerSession = (int)Execute(writer, "SELECT CONVERT(int, @@SPID);")!;
        var waiterSession = (int)Execute(waiter, "SELECT CONVERT(int, @@SPID);")!;
        using var leading = BusinessUnitOfWork.Begin(writer);
        stage(leading);
        var pending = Task.Run(() =>
        {
            using var work = BusinessUnitOfWork.Begin(waiter);
            try
            {
                attempt(work);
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
                    SELECT 1 FROM sys.dm_exec_requests WHERE session_id = @Waiter AND blocking_session_id = @Writer
                        AND LEFT(wait_type, 6) = 'LCK_M_';
                    """, ("@Waiter", waiterSession), ("@Writer", writerSession)) is 1;
                if (blocked)
                    break;
                Thread.Sleep(25);
            }
            Check(waitingLabel, blocked);
            leading.Commit();
        }
        finally
        {
            leading.Dispose();
            pending.WaitAsync(TimeSpan.FromSeconds(20)).GetAwaiter().GetResult();
        }
        return pending.GetAwaiter().GetResult();
    }

    private void SeedRestart()
    {
        var product = Product("RESTART", 3m);
        var (_, receipt) = Receive(product, carton, 1m, 100m);
        var confirmed = Confirm(Purchase, receipt.Id, new CommercialReturnDraftLine(1, each, 1m));
        Check("05A-REC-01 eligible command starts Unknown", Commit(work =>
            returns.Inspect(work, confirmed.Id, confirmed.Revision, RestartPost, null, reverse: false)) == "Unknown");
        var occupied = receipt.OperationId!.Value;
        Check("05A-IDEMP-01 inspecting a receipt-owned GUID for a return reports a conflict", Commit(work =>
            returns.Inspect(work, confirmed.Id, confirmed.Revision, occupied, null, reverse: false)) == "Conflicted");
        Reject("05A-IDEMP-01 an existing receipt's GUID cannot be claimed by a return", "InventoryReplayConflict", () => Post(confirmed, occupied));
        var posted = Post(confirmed, RestartPost);
        Reverse(posted, RestartReverse);
        AssertBalance(product, 3m, 0m, 100m, "05A-REC-01 committed Post and Reverse leave the exact original balance before restart");
    }

    private void AssertClosedSalesFacts(SalesOrderResult sale, long delivery) => Check(
        "05A-RES-01 closed sales order, effective delivery and reservation quantities remain consistent", Execute(observer, """
            SELECT COUNT(*) FROM dbo.SalesOrder AS orders
            JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = orders.ReservationOrderId
            JOIN dbo.SalesDelivery AS delivery ON delivery.SalesOrderId = orders.Id
            JOIN dbo.InventoryDocument AS doc ON doc.Id = delivery.DocumentId
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = doc.PostedOperationId
            WHERE orders.Id = @Order AND orders.State = 3 AND doc.Id = @Delivery AND doc.State = 3
              AND reservation.OriginalQuantity = 3 AND reservation.RemainingQuantity = 0 AND reservation.ReleasedQuantity = 0
              AND movement.QuantityDelta = -3 AND movement.ValueDelta = -100;
            """, ("@Order", sale.Id), ("@Delivery", delivery)) is 1);

    private void AssertMovement(InventoryDocumentResult posted, long source, long sourceLine, int product, decimal quantity,
        decimal value, string label) => Check(label, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryLedger AS movement
            JOIN dbo.InventoryDocument AS returned ON returned.PostedOperationId = movement.OperationId
            JOIN dbo.InventoryLedger AS original ON original.Id = movement.OriginalLedgerId
            JOIN dbo.InventoryDocument AS source ON source.PostedOperationId = original.OperationId
            WHERE returned.Id = @Id AND returned.DependsOnDocumentId = source.Id AND returned.State = 3
                AND movement.OperationId = @Op AND source.Id = @Source AND original.LineId = @Line
                AND movement.ProductId = @Product AND movement.WarehouseId = @Warehouse AND movement.BaseUnitMeasureId = @Unit
                AND original.ProductId = movement.ProductId AND original.WarehouseId = movement.WarehouseId
                AND movement.QuantityDelta = @Quantity AND movement.ValueDelta = @Value
                AND movement.ReservationOrderId IS NULL AND movement.ReservationLineId IS NULL;
            """, ("@Id", posted.Id), ("@Op", posted.OperationId), ("@Source", source), ("@Line", sourceLine), ("@Product", product),
            ("@Warehouse", warehouse), ("@Unit", each), ("@Quantity", quantity), ("@Value", value)) is 1);

    private void AssertBalance(int product, decimal quantity, decimal reserved, decimal value, string label) => Check(label,
        Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryBalance AS balance
            WHERE balance.WarehouseId = @Warehouse AND balance.ProductId = @Product AND balance.BaseUnitMeasureId = @Unit
                AND balance.OnHandQuantity = @Quantity AND balance.ReservedQuantity = @Reserved AND balance.InventoryValue = @Value
                AND (SELECT SUM(QuantityDelta) FROM dbo.InventoryLedger WHERE WarehouseId = @Warehouse AND ProductId = @Product) = @Quantity
                AND (SELECT CONVERT(decimal(28,6), SUM(ValueDelta)) FROM dbo.InventoryLedger WHERE WarehouseId = @Warehouse AND ProductId = @Product)
                    + COALESCE((SELECT CONVERT(decimal(28,6), SUM(adjustment.ValueDelta)) FROM dbo.InventoryValueAdjustment AS adjustment
                        JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
                        WHERE receipt.WarehouseId = @Warehouse AND receipt.ProductId = @Product), 0) = @Value;
            """, ("@Warehouse", warehouse), ("@Product", product), ("@Unit", each), ("@Quantity", quantity), ("@Reserved", reserved),
            ("@Value", value)) is 1);

    private void AssertSnapshot(long id, int unit, decimal quantity, decimal factor, decimal baseQuantity, string label) => Check(label,
        Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = @Id AND UnitMeasureId = @Unit AND Quantity = @Quantity
                AND SnapshotBaseUnitMeasureId = @BaseUnit AND SnapshotFactor = @Factor AND SnapshotBaseQuantity = @BaseQuantity;
            """, ("@Id", id), ("@Unit", unit), ("@Quantity", quantity), ("@BaseUnit", each), ("@Factor", factor),
            ("@BaseQuantity", baseQuantity)) is 1);

    private void AssertUnposted(InventoryDocumentResult expected, Guid operation, string label) => Check(label, Execute(observer, """
        SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id = @Id AND State = 2 AND Revision = @Revision AND PostedOperationId IS NULL
            AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @Operation)
            AND NOT EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE OperationId = @Operation);
        """, ("@Id", expected.Id), ("@Revision", expected.Revision), ("@Operation", operation)) is 1);

    private (PurchaseOrderResult, PurchaseReceiptResult) Receive(int product, int unit, decimal quantity, decimal price) =>
        Receive([new(1, product, unit, quantity, price)], [new(1, 1, unit, quantity)]);

    private (PurchaseOrderResult, PurchaseReceiptResult) Receive(IReadOnlyList<PurchaseOrderDraftLine> orderLines,
        IReadOnlyList<PurchaseReceiptDraftLine> receiptLines) => Commit(work =>
    {
        var draft = purchasing.Save(work, null, null, new(warehouse, vendor, Date, null, orderLines));
        var order = purchasing.Confirm(work, draft.Id, draft.Revision);
        var saved = purchasing.SaveReceipt(work, null, null, new(order.Id, Date, receiptLines));
        var receipt = purchasing.ConfirmReceipt(work, saved.Id, saved.Revision);
        return (order, purchasing.PostReceipt(work, receipt.Id, receipt.Revision, Guid.NewGuid()));
    });

    private (SalesOrderResult, InventoryDocumentResult) Deliver(int product, int unit, decimal quantity)
    {
        var order = ConfirmSales(product, unit, quantity);
        return Commit(work =>
        {
            var saved = selling.SaveDelivery(work, null, null, new(order.Id, Date, [new(1, 1, unit, quantity)]));
            var delivery = selling.ConfirmDelivery(work, saved.Id, saved.Revision);
            return (order, selling.PostDelivery(work, delivery.Id, delivery.Revision, Guid.NewGuid()));
        });
    }

    private SalesOrderResult ConfirmSales(int product, int unit, decimal quantity) => Commit(work =>
    {
        var draft = selling.Save(work, null, null, new(warehouse, customer, Date, null, [new(1, product, unit, quantity, 20m)]));
        return selling.Confirm(work, draft.Id, draft.Revision);
    });

    private InventoryDocumentResult Save(string kind, long source, params CommercialReturnDraftLine[] lines) =>
        Commit(work => returns.Save(work, null, null, new(kind, source, Date, lines)));

    private InventoryDocumentResult Confirm(string kind, long source, params CommercialReturnDraftLine[] lines)
    {
        var saved = Save(kind, source, lines);
        return Commit(work => returns.Confirm(work, saved.Id, saved.Revision));
    }

    private InventoryDocumentResult Post(InventoryDocumentResult document, Guid? operation = null) =>
        Commit(work => returns.Post(work, document.Id, document.Revision, operation ?? Guid.NewGuid()));

    private InventoryDocumentResult Reverse(InventoryDocumentResult document, Guid? operation = null) =>
        Commit(work => returns.Reverse(work, document.Id, document.Revision, operation ?? Guid.NewGuid(), Reason));

    private QuantityPostResult Stock(int product, decimal quantity, decimal? cost = null,
        string documentType = "ReturnFixtureStock", string? reason = null) => Commit(work => new QuantityPosting(context).Post(work,
        new(Guid.NewGuid(), documentType, ++directSourceId, Date, [new(1, warehouse, product, each, quantity, AcquisitionUnitCost: cost)],
            NegativeAdjustmentReason: reason)));

    private bool SetNegativePolicy(IUnitOfWork work, int product)
    {
        new NegativeStockPolicy(context).Set(work, warehouse, product, true, "05A fixture approval");
        return true;
    }

    private long OrderRevision(string table, long id) =>
        (long)Execute(observer, $"SELECT Revision FROM dbo.{table} WHERE Id = @Id;", ("@Id", id))!;

    private T Commit<T>(Func<IUnitOfWork, T> action)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = action(work);
        work.Commit();
        return result;
    }

    private int Partner(string kind)
    {
        var partnerGroup = InsertName(kind + "Group", "05A Partner Group");
        var category = InsertName(kind + "Category", "05A Partner Category");
        return (int)Execute(observer, $"""
            INSERT dbo.{kind} (Number, Name, Street, City, State, ZipCode, Country, PhoneNumber, EmailAddress, {kind}GroupId, {kind}CategoryId)
            OUTPUT inserted.Id VALUES ('05A-PARTNER', '05A Partner', 'Fixture Street', 'City', 'Province', '00000', 'VN',
                '0000000000', 'whms-05a@example.test', @Group, @Category);
            """, ("@Group", partnerGroup), ("@Category", category))!;
    }

    private int InsertName(string table, string name) => (int)Execute(observer,
        $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

    private int Product(string name, decimal? caseFactor = null)
    {
        var product = CreateProduct(observer, "05A-" + name, each, group);
        if (caseFactor is decimal factor)
            Execute(observer, "INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Unit, @Factor);",
                ("@Product", product), ("@Unit", carton), ("@Factor", factor));
        return product;
    }

    private static InventoryFixtureContext FullContext(int user) => new(Principal(user), WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post,
        WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Close, WarehousePermissionKeys.Reverse,
        NegativeStockPolicy.ManagePermission, NegativeStockPolicy.DepletePermission);

    private static void RejectBusiness(string label, Action action)
    {
        try
        {
            action();
        }
        catch (ValidationError error)
        {
            Check($"{label} rejected with {error.ErrorCode}", true);
            return;
        }
        Check(label + " must reject", false);
    }

    public void Dispose() => observer.Dispose();

    private sealed record RestartFacts(long Id, long Revision, string PostedAt, string ReversedAt);
}
