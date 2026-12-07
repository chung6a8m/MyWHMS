using System.Data;
using System.Diagnostics;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Sales;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class SalesWorkflowContracts : IDisposable
{
    private const string Actor = "whms-03b-sales-writer";
    private const string Reason = "Correct a posted delivery";
    private const long LegacyReservation = 1000000000000000000L;
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid RestartPost = Guid.Parse("fbb93e4f-9122-4c24-9a6f-a0921d7663b1");
    private static readonly Guid RestartReverse = Guid.Parse("fbb93e4f-9122-4c24-9a6f-a0921d7663b2");
    private readonly string connectionString;
    private readonly IDbConnection observer;
    private readonly InventoryFixtureContext account;
    private readonly SalesOrders orders;
    private readonly int warehouse;
    private readonly int otherWarehouse;
    private readonly int each;
    private readonly int carton;
    private readonly int alternate;
    private readonly int group;
    private readonly int customer;
    private readonly int tax;
    private readonly int user;
    private long stockSourceId;

    private SalesWorkflowContracts(string connectionString)
    {
        this.connectionString = connectionString;
        observer = OpenConnection(connectionString);
        warehouse = CreateWarehouse(observer, "03B main warehouse");
        otherWarehouse = CreateWarehouse(observer, "03B other warehouse");
        user = CreateUser(observer, Actor);
        AddGrant(observer, user, warehouse);
        AddGrant(observer, user, otherWarehouse);
        account = Context(user);
        orders = new(account);
        each = InsertName("UnitMeasure", "03B Each");
        carton = InsertName("UnitMeasure", "03B Case");
        alternate = InsertName("UnitMeasure", "03B Shipping Unit");
        group = InsertName("ProductGroup", "03B Stock");
        var customerGroup = InsertName("CustomerGroup", "03B Customers");
        var customerCategory = InsertName("CustomerCategory", "03B Category");
        customer = (int)Execute(observer, """
            INSERT dbo.Customer (Number, Name, Street, City, State, ZipCode, Country, PhoneNumber,
                EmailAddress, CustomerGroupId, CustomerCategoryId) OUTPUT inserted.Id
            VALUES ('CST-03B', '03B Customer', 'Fixture Street', 'City', 'Province', '00000', 'VN',
                '0000000000', 'whms-03b@example.test', @Group, @Category);
            """, ("@Group", customerGroup), ("@Category", customerCategory))!;
        tax = (int)Execute(observer, "INSERT dbo.Tax (Name, Percentage) OUTPUT inserted.Id VALUES ('03B Ten Percent', 10);")!;
    }

    public static void Run(string connectionString)
    {
        using var fixture = new SalesWorkflowContracts(connectionString);
        fixture.VerifyLegacyReservationIdentity();
        fixture.VerifyAllOrNothing();
        fixture.VerifyFulfillmentAndMovingAverage();
        fixture.VerifyExactRounding();
        fixture.VerifyTerminalRelease(close: true);
        fixture.VerifyTerminalRelease(close: false);
        fixture.VerifyCompetingConfirmations();
        fixture.VerifyCompetingDeliveryCommands();
        fixture.VerifyTransactionFailures();
        fixture.VerifyScope();
        fixture.SeedRestart();
    }

    public static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @User;", ("@User", Actor))!;
        var saved = observer.Query<RestartFacts>("""
            SELECT inventory.Id, inventory.Revision, sales.State AS OrderState, sales.ReservationOrderId,
                CONVERT(varchar(33), posted.PostedAtUtc, 126) AS PostedAtUtc,
                CONVERT(varchar(33), reversed.PostedAtUtc, 126) AS ReversedAtUtc
            FROM dbo.SalesDelivery AS delivery
            JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
            JOIN dbo.InventoryDocument AS inventory ON inventory.Id = delivery.DocumentId
            JOIN dbo.InventoryOperation AS posted ON posted.OperationId = inventory.PostedOperationId
            JOIN dbo.InventoryOperation AS reversed ON reversed.OperationId = inventory.ReversalOperationId
            WHERE posted.OperationId = @RestartPost AND reversed.OperationId = @RestartReverse;
            """, new { RestartPost, RestartReverse }).Single();
        using var writer = OpenConnection(connectionString);
        using (var work = BusinessUnitOfWork.Begin(writer))
        {
            var service = new SalesOrders(Context(user));
            var post = service.PostDelivery(work, saved.Id, saved.Revision - 2, RestartPost);
            var reverse = service.ReverseDelivery(work, saved.Id, saved.Revision - 1, RestartReverse, Reason);
            Check("03B-REC-01 new process replays a posted delivery after reversal and order cancellation", saved.OrderState == 4 &&
                post == new InventoryDocumentResult(saved.Id, saved.Revision - 1, InventoryDocumentState.Posted, RestartPost, Replayed: true));
            Check("03B-REC-01 new process replays original delivery compensation", reverse ==
                new InventoryDocumentResult(saved.Id, saved.Revision, InventoryDocumentState.Reversed, RestartReverse, Replayed: true));
            work.Commit();
        }
        Check("03B-REC-01 timestamps, signed values and released reservation are preserved", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryLedger AS original
            JOIN dbo.InventoryOperation AS post ON post.OperationId = original.OperationId
            JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = original.Id
            JOIN dbo.InventoryOperation AS reverse ON reverse.OperationId = compensation.OperationId
            JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = original.ReservationOrderId
                AND reservation.LineId = original.ReservationLineId
            WHERE post.OperationId = @Post AND reverse.OperationId = @Reverse
                AND CONVERT(varchar(33), post.PostedAtUtc, 126) = @PostedAtUtc AND CONVERT(varchar(33), reverse.PostedAtUtc, 126) = @ReversedAtUtc
                AND original.QuantityDelta = -1 AND original.ValueDelta = -8 AND compensation.QuantityDelta = 1 AND compensation.ValueDelta = 8
                AND original.ReservationOrderId = @Reservation AND reservation.RemainingQuantity = 0 AND reservation.ReleasedQuantity = 2;
            """, ("@Post", RestartPost), ("@Reverse", RestartReverse), ("@PostedAtUtc", saved.PostedAtUtc),
            ("@ReversedAtUtc", saved.ReversedAtUtc), ("@Reservation", saved.ReservationOrderId)) is 1);
    }

    public static void SeedTerminalReservations(string connectionString)
    {
        using var fixture = new SalesWorkflowContracts(connectionString);
        fixture.VerifyTerminalRelease(close: true);
        fixture.VerifyTerminalRelease(close: false);
    }

    private void VerifyLegacyReservationIdentity()
    {
        var product = AddProduct("LEGACY");
        Receive(product, 6m, 2m);
        Commit(work => new InventoryReservations(account).Confirm(work, LegacyReservation, [new(1, warehouse, product, each, 2m)]));
        var draft = SaveOrder([new(1, product, each, 3m, 5m)]);
        RejectSql("03B-MIG-01 a sales order cannot adopt an existing legacy reservation at the SQL boundary", 51115, () =>
            Execute(observer, "INSERT dbo.SalesReservationClaim (ReservationOrderId, SalesOrderId) VALUES (@Legacy, @Sales);",
                ("@Legacy", LegacyReservation), ("@Sales", draft.Id)));
        var order = Confirm(draft);
        Check("03B-MIG-01 new sales order uses a separate durable key when a legacy reservation already owns the first sequence value",
            order.ReservationOrderId is > LegacyReservation && order.Id != order.ReservationOrderId);
        AssertReservation(LegacyReservation, 1, 2m, 2m, 0m, "03B-MIG-01 legacy reservation remains unchanged");
        AssertReservation(order.ReservationOrderId!.Value, 1, 3m, 3m, 0m, "03B-RES-01 new order owns its allocation");
        AssertStock(product, 6m, 5m, 12m, "03B-MIG-01 both legacy and new reservations are counted");
        var core = new InventoryReservations(account);
        Reject("03B-RES-01 generic reserve cannot replay or adopt a commercial-owned allocation", "InventoryReservationConflict", () =>
            Commit(work => core.Confirm(work, order.ReservationOrderId.Value, [new(1, warehouse, product, each, 3m)])));
        Reject("03B-RES-03 generic release cannot bypass the owning sales order lifecycle", "InventoryReservationConflict", () =>
            Commit(work => core.Release(work, order.ReservationOrderId.Value, ReservationRelease.Cancel)));
        Check("03B-RES-03 rejected generic release leaves order and reservation active", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder AS sales
            JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = sales.ReservationOrderId
            WHERE sales.Id = @Order AND sales.State = 2 AND reservation.ReleaseAction IS NULL;
            """, ("@Order", order.Id)) is 1);
        var refused = Guid.NewGuid();
        RejectSql("03B-RES-01 an unbound Core movement cannot consume a sales-owned reservation", 51114, () =>
            Commit(work => new QuantityPosting(account).Post(work, new(refused, "Delivery", ++stockSourceId, Date,
                [new(1, warehouse, product, each, -1m, Reservation: new ReservationUse(order.ReservationOrderId.Value, 1))]))));
        Check("03B-RES-01 rejected unbound movement retains both reservation owners", OperationCount(refused) == 0);
        AssertReservation(order.ReservationOrderId.Value, 1, 3m, 3m, 0m, "03B-RES-01 rejected stock movement cannot consume the sale");
        AssertStock(product, 6m, 5m, 12m, "03B-RES-03 denied core commands preserve the quantity and value projection");
    }

    private void VerifyAllOrNothing()
    {
        var first = AddProduct("AGGREGATE");
        var second = AddProduct("SHORTAGE");
        Receive(first, 5m, 7m);
        Receive(second, 1m, 11m);
        var draft = SaveOrder([new(1, first, each, 3m, 0.000001m), new(2, first, each, 3m, 0.000001m), new(3, second, each, 1m, 0m)], tax);
        var counts = Counts();
        Check("03B-STATE-01 SO draft number and revision persist", draft is { State: SalesOrderState.Draft, Revision: 1 } && Execute(observer,
            "SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND Number LIKE 'SO-%';", ("@Id", draft.Id)) is 1);
        Reject("03B-RES-01 individually affordable repeated-product lines exceed stock when aggregated", "InsufficientAvailableStock", () => Confirm(draft));
        AssertNoConfirmation(draft, counts, "03B-RES-01 duplicate-product shortage preserves the whole draft and every stock projection");
        var secondDraft = Commit(work => orders.Save(work, draft.Id, draft.Revision, Order(
            [new(1, first, each, 3m, 0.000001m), new(2, first, each, 2m, 0.000001m), new(3, second, each, 2m, 0m)], tax)));
        Reject("03B-STATE-01 stale sales-order edit", "SalesOrderRevisionConflict", () => Confirm(draft));
        Reject("03B-RES-01 one uncovered product denies all lines", "InsufficientAvailableStock", () => Confirm(secondDraft));
        AssertNoConfirmation(secondDraft, counts, "03B-RES-01 second-product shortage neither commits snapshots nor creates allocations");
        AssertStock(first, 5m, 0m, 35m, "03B-RES-01 no reservation on first product after either failed confirmation");
        AssertStock(second, 1m, 0m, 11m, "03B-RES-01 no reservation on second product after either failed confirmation");

        var corrected = Commit(work => orders.Save(work, secondDraft.Id, secondDraft.Revision, Order(
            [new(1, first, each, 3m, 0.000001m), new(2, first, each, 2m, 0.000001m), new(3, second, each, 1m, 0.000001m)], tax)));
        var confirmed = Confirm(corrected);
        var reservation = confirmed.ReservationOrderId!.Value;
        Check("03B-RES-01 successful confirmation writes allocations without writing a physical ledger event", confirmed.State == SalesOrderState.Confirmed &&
            confirmed.Revision == corrected.Revision + 1 && Counts().Ledger == counts.Ledger);
        AssertReservation(reservation, 1, 3m, 3m, 0m, "03B-RES-01 first repeated-product line reserves its exact quantity");
        AssertReservation(reservation, 2, 2m, 2m, 0m, "03B-RES-01 second repeated-product line keeps a distinct allocation");
        AssertReservation(reservation, 3, 1m, 1m, 0m, "03B-RES-01 secondary stock qualifies atomically");
        AssertStock(first, 5m, 5m, 35m, "03B-RES-01 aggregate reserved quantity is the sum across source lines");
        AssertStock(second, 1m, 1m, 11m, "03B-RES-01 secondary stock is reserved without changing valuation");
        Check("03B-TAX-01 tax rounds once on 0.000006 subtotal after rounding each extension", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND TaxRate = 10 AND Subtotal = 0.000006 AND TaxAmount = 0.000001 AND Total = 0.000007;
            """, ("@Id", corrected.Id)) is 1);
        Reject("03B-STATE-01 confirmed sale fields are immutable", "SalesOrderTransitionInvalid", () => Commit(work => orders.Save(work,
            confirmed.Id, confirmed.Revision, Order([new(1, first, each, 1m, 3m)]))));
        Reject("03B-RES-01 unrelated issue cannot take a reserved unit", "ReservedStockProtected", () => Issue(first, 1m));
    }

    private void VerifyFulfillmentAndMovingAverage()
    {
        var product = AddProduct("VALUATION");
        Convert(product, carton, 3m);
        Convert(product, alternate, 2m);
        Receive(product, 2m, 4m);
        Receive(product, 4m, 10m);
        Receive(product, 1m, 99m, otherWarehouse);
        var order = ConfirmOrder([new(1, product, carton, 1m, 100m), new(2, product, each, 2m, 50m)], tax);
        var competitor = ConfirmOrder([new(1, product, each, 1m, 80m)]);
        var own = order.ReservationOrderId!.Value;
        var other = competitor.ReservationOrderId!.Value;
        var draft = SaveDelivery(order.Id, [new(10, 1, alternate, 1m)]);
        Check("03B-STATE-01 delivery has an independent ID, number and managed source order", draft.Revision == 1 && Execute(observer, """
            SELECT 1 FROM dbo.SalesDelivery WHERE DocumentId = @Id AND SalesOrderId = @SalesOrder AND Number LIKE 'DO-%';
            """, ("@Id", draft.Id), ("@SalesOrder", order.Id)) is 1);
        RejectBusiness("03B-STATE-01 a draft delivery cannot move to a different source order", () => Commit(work => orders.SaveDelivery(work,
            draft.Id, draft.Revision, Delivery(competitor.Id, [new(10, 1, each, 1m)]))));
        var updated = Commit(work => orders.SaveDelivery(work, draft.Id, draft.Revision, Delivery(order.Id, [new(10, 1, alternate, 1m)])));
        Reject("03B-STATE-01 stale delivery revision is rejected", "InventoryDocumentRevisionConflict", () => Commit(work =>
            orders.ConfirmDelivery(work, draft.Id, draft.Revision)));
        Reject("03B-STATE-01 draft delivery cannot post prior to confirmation", "InventoryDocumentTransitionInvalid", () => Post(updated));
        var confirmed = Commit(work => orders.ConfirmDelivery(work, updated.Id, updated.Revision));
        Execute(observer, """
            UPDATE dbo.ProductUnitConversion SET Factor = 4 WHERE ProductId = @Product AND UnitMeasureId = @Case;
            DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Shipping;
            UPDATE dbo.Tax SET Percentage = 19 WHERE Id = @Tax;
            """, ("@Product", product), ("@Case", carton), ("@Shipping", alternate), ("@Tax", tax));
        var first = Post(confirmed);
        AssertMovement(first, 10, own, 1, -2m, -16m, 8m, "03B-VAL-01 partial delivery values the frozen warehouse quantity at moving average");
        Check("03B-UOM-01 purchase-independent sales price, tax and both source conversions remain frozen", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder AS sales
            JOIN dbo.SalesOrderLine AS source ON source.SalesOrderId = sales.Id AND source.LineId = 1
            JOIN dbo.Tax AS tax ON tax.Id = sales.TaxId
            JOIN dbo.InventoryDocumentLine AS delivery ON delivery.DocumentId = @Delivery AND delivery.LineId = 10
            WHERE sales.Id = @Id AND sales.TaxRate = 10 AND tax.Percentage = 19 AND sales.Subtotal = 200 AND sales.TaxAmount = 20
                AND sales.Total = 220 AND source.SnapshotFactor = 3 AND source.SnapshotBaseQuantity = 3 AND source.UnitPrice = 100
                AND delivery.UnitMeasureId = @Shipping AND delivery.SnapshotBaseQuantity = 2 AND delivery.SnapshotFactor = 2;
            """, ("@Delivery", confirmed.Id), ("@Id", order.Id), ("@Shipping", alternate)) is 1);
        Execute(observer, "UPDATE dbo.Tax SET Percentage = 10 WHERE Id = @Tax;", ("@Tax", tax));
        AssertReservation(own, 1, 3m, 1m, 0m, "03B-RES-02 delivery consumes only the originating sales line");
        AssertReservation(own, 2, 2m, 2m, 0m, "03B-RES-02 second source line for the same product is untouched");
        AssertReservation(other, 1, 1m, 1m, 0m, "03B-RES-02 another order's same stock allocation is untouched");
        AssertStock(product, 4m, 4m, 32m, "03B-QTY-01 on hand and allocated stock decrease by the same posted quantity");
        AssertStock(product, 1m, 0m, 99m, "03B-VAL-01 alternate warehouse value does not affect moving cost", otherWarehouse);
        RejectBusiness("03B-STATE-01 duplicate source lines in the same delivery", () => SaveDelivery(order.Id,
            [new(1, 1, each, 0.5m), new(2, 1, each, 0.5m)]));

        var excess = ConfirmDelivery(order.Id, [new(1, 2, each, 0.5m), new(2, 1, each, 2m)]);
        var excessOp = Guid.NewGuid();
        Reject("03B-RES-02 overdelivery fails even when another sales line has enough reserved quantity", "InvalidReservationConsumption", () => Post(excess, excessOp));
        AssertUnposted(excess, excessOp, "03B-TXN-01 invalid second delivery line commits no partial quantity or operation");
        AssertReservation(own, 2, 2m, 2m, 0m, "03B-TXN-01 valid first line keeps its full allocation after rejection");
        Commit(work => orders.CancelDelivery(work, excess.Id, excess.Revision));

        var next = ConfirmDelivery(order.Id, [new(20, 2, each, 2m), new(10, 1, each, 1m)]);
        var second = Post(next);
        AssertMovement(second, 10, own, 1, -1m, -8m, 8m, "03B-VAL-01 second delivery finishes the first source line");
        AssertMovement(second, 20, own, 2, -2m, -16m, 8m, "03B-VAL-01 second delivery finishes the second source line");
        AssertReservation(own, 1, 3m, 0m, 0m, "03B-STATE-01 first order line fully fulfilled");
        AssertReservation(own, 2, 2m, 0m, 0m, "03B-STATE-01 second order line fully fulfilled");
        AssertStock(product, 1m, 1m, 8m, "03B-QTY-01 fulfilled sale leaves only the competing order's stock");
        Reject("03B-REV-01 older delivery cannot reverse while a later effective valuation remains", "InventoryReversalNotLatest", () => Reverse(first));
        var reverseOp = Guid.NewGuid();
        var reverted = Reverse(second, reverseOp);
        AssertMovement(reverted, 10, own, 1, 1m, 8m, 8m, "03B-REV-01 reversal compensates the first source line exactly");
        AssertMovement(reverted, 20, own, 2, 2m, 16m, 8m, "03B-REV-01 reversal compensates the second source line exactly");
        AssertReservation(own, 1, 3m, 1m, 0m, "03B-REV-01 first origin's allocation restored while SO open");
        AssertReservation(own, 2, 2m, 2m, 0m, "03B-REV-01 second origin's allocation restored while SO open");
        AssertReservation(other, 1, 1m, 1m, 0m, "03B-REV-01 reversal leaves other order unaffected");
        Check("03B-IDEMP-01 exact Post retry after Reverse returns the historical Posted revision",
            Post(next, second.OperationId) == second with { Replayed = true });
        Check("03B-IDEMP-01 exact reversal retry normalizes reason and returns original revision",
            Reverse(second, reverseOp, $" {Reason} ") == reverted with { Replayed = true });
        Reject("03B-IDEMP-01 new OperationId cannot replay posted command", "InventoryReplayConflict", () => Post(next));
        Reject("03B-IDEMP-01 changed input revision cannot replay committed Post", "InventoryDocumentRevisionConflict", () =>
            Post(next with { Revision = second.Revision }, second.OperationId));
        Reject("03B-IDEMP-01 changed reason cannot replay committed Reverse", "InventoryReversalConflict", () => Reverse(second, reverseOp, "Different reason"));
        var repeat = Post(ConfirmDelivery(order.Id, [new(1, 1, each, 1m), new(2, 2, each, 2m)]));
        AssertMovement(repeat, 1, own, 1, -1m, -8m, 8m, "03B-REV-01 replacement delivery can consume restored quantity");
        AssertStock(product, 1m, 1m, 8m, "03B-IDEMP-01 retries do not change other order stock");
    }

    private void VerifyTerminalRelease(bool close)
    {
        var action = close ? "Close" : "Cancel";
        var product = AddProduct(close ? "CLOSE" : "CANCEL");
        Receive(product, 4m, 6m);
        var order = ConfirmOrder([new(1, product, each, 3m, 30m)]);
        var reservation = order.ReservationOrderId!.Value;
        var first = ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]);
        var posted = Post(first);
        var pendingDraft = SaveDelivery(order.Id, [new(1, 1, each, 0.5m)]);
        var pendingConfirm = ConfirmDelivery(order.Id, [new(1, 1, each, 0.5m)]);
        Reject($"03B-STATE-02 {action} blocks while Draft and Confirmed deliveries remain", "SalesOrderPendingDeliveries", () => Finish(order.Id, close));
        Commit(work => orders.CancelDelivery(work, pendingDraft.Id, pendingDraft.Revision));
        Reject($"03B-STATE-02 {action} still blocks on the Confirmed delivery", "SalesOrderPendingDeliveries", () => Finish(order.Id, close));
        Commit(work => orders.CancelDelivery(work, pendingConfirm.Id, pendingConfirm.Revision));
        var stock = Counts();
        var ended = Finish(order.Id, close);
        Check($"03B-STATE-02 {action} reaches terminal state and preserves the physical ledger", ended.State ==
            (close ? SalesOrderState.Closed : SalesOrderState.Cancelled) && Counts() == stock);
        Check($"03B-RES-03 {action} records the release action and its durable reservation identity", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder AS sales
            JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = sales.ReservationOrderId
            WHERE sales.Id = @Order AND reservation.OrderId = @Reservation AND reservation.ReleaseAction = @Action;
            """, ("@Order", order.Id), ("@Reservation", reservation), ("@Action", close ? 2 : 1)) is 1);
        AssertReservation(reservation, 1, 3m, 0m, 2m, $"03B-RES-03 {action} releases only unconsumed quantity");
        AssertStock(product, 3m, 0m, 18m, $"03B-RES-03 {action} changes availability without shipping or repricing stock");
        Reject($"03B-STATE-02 {action} prevents new delivery drafts", "SalesOrderTransitionInvalid", () =>
            SaveDelivery(order.Id, [new(1, 1, each, 1m)]));
        Reject($"03B-REV-02 {action} prevents new delivery reversals", "SalesOrderTransitionInvalid", () => Reverse(posted));
        Check($"03B-IDEMP-01 {action} still allows authorized exact delivery Post replay", Post(first, posted.OperationId) == posted with { Replayed = true });

        if (!close)
        {
            var draft = SaveOrder([new(1, product, each, 1m, 10m)]);
            var draftCounts = Counts();
            var cancelled = Finish(draft.Id, close: false);
            Check("03B-STATE-02 cancelling an SO Draft never creates a reservation", cancelled is { State: SalesOrderState.Cancelled, ReservationOrderId: null } &&
                Counts() == draftCounts);
        }
    }

    private void VerifyExactRounding()
    {
        var a = AddProduct("TIE-A");
        var b = AddProduct("TIE-B");
        Receive(a, 1m, 0m);
        Receive(b, 1m, 1m);
        var quarter = (int)Execute(observer, "INSERT dbo.Tax (Name, Percentage) OUTPUT inserted.Id VALUES ('03B Quarter Rate', 25);")!;
        var even = ConfirmOrder([new(1, a, each, 0.5m, 0.000001m), new(2, b, each, 0.5m, 0.000003m)], quarter);
        Check("03B-TAX-01 exact sales-line midpoints round to even before subtotal tax", Execute(observer, """
            SELECT COUNT(*) FROM dbo.SalesOrderLine WHERE SalesOrderId = @Id AND
                ((LineId = 1 AND LineAmount = 0) OR (LineId = 2 AND LineAmount = 0.000002));
            """, ("@Id", even.Id)) is 2);
        Check("03B-TAX-01 0.0000005 subtotal tax rounds to even zero", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND Subtotal = 0.000002 AND TaxAmount = 0 AND Total = 0.000002;
            """, ("@Id", even.Id)) is 1);
        var odd = ConfirmOrder([new(1, a, each, 0.5m, 0.000011m)], quarter);
        Check("03B-TAX-01 0.0000015 subtotal tax rounds to the next even micro-unit", Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND Subtotal = 0.000006 AND TaxAmount = 0.000002 AND Total = 0.000008;
            """, ("@Id", odd.Id)) is 1);

        var depleted = AddProduct("FULL-VALUE");
        Receive(depleted, 1m, 1m);
        Receive(depleted, 2m, 0m);
        var finalOrder = ConfirmOrder([new(1, depleted, each, 3m, 20m)]);
        var delivered = Post(ConfirmDelivery(finalOrder.Id, [new(1, 1, each, 3m)]));
        AssertMovement(delivered, 1, finalOrder.ReservationOrderId!.Value, 1, -3m, -1m, 0.333333m,
            "03B-VAL-01 full depletion uses the exact remaining value despite rounded unit cost");
        AssertStock(depleted, 0m, 0m, 0m, "03B-VAL-01 fully delivered stock has no value residual");
    }

    private void VerifyCompetingConfirmations()
    {
        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "RESERVE-ROLLBACK" : "RESERVE-COMMIT");
            Receive(product, 3m, 7m);
            var first = SaveOrder([new(1, product, each, 2m, 9m)]);
            var second = SaveOrder([new(1, product, each, 2m, 10m)]);
            SalesOrderResult? winner = null;
            SalesOrderResult? follower = null;
            var error = Race($"03B-CONC-01 competing SO confirmations (rollback={rollback})", work =>
                winner = orders.Confirm(work, first.Id, first.Revision), work => follower = orders.Confirm(work, second.Id, second.Revision), rollback);
            Check("03B-CONC-01 follower rechecks available stock after leader transaction outcome", rollback
                ? error is null && follower?.State == SalesOrderState.Confirmed
                : error == "InsufficientAvailableStock" && follower is null);
            var unconfirmed = rollback ? first : second;
            Check("03B-CONC-01 losing order stays Draft with no reservation identity", Execute(observer, """
                SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND State = 1 AND Revision = @Revision AND ReservationOrderId IS NULL;
                """, ("@Id", unconfirmed.Id), ("@Revision", unconfirmed.Revision)) is 1);
            var confirmed = rollback ? follower! : winner!;
            AssertReservation(confirmed.ReservationOrderId!.Value, 1, 2m, 2m, 0m, "03B-CONC-01 only the winning order owns the allocation");
            AssertStock(product, 3m, 2m, 21m, "03B-CONC-01 concurrent reserve cannot overbook warehouse availability");
        }
    }

    private void VerifyCompetingDeliveryCommands()
    {
        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "POST-TERMINAL-ROLLBACK" : "POST-TERMINAL-COMMIT");
            Receive(product, 4m, 6m);
            var order = ConfirmOrder([new(1, product, each, 3m, 30m)]);
            var delivery = ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]);
            var operation = Guid.NewGuid();
            var outcome = Race($"03R SQL-06 close waits behind delivery Post (rollback={rollback})",
                work => orders.PostDelivery(work, delivery.Id, delivery.Revision, operation),
                work => orders.Close(work, order.Id, order.Revision), rollback);

            Check("03R SQL-06 close observes the committed or rolled-back posting under the parent lock",
                rollback ? outcome == "SalesOrderPendingDeliveries" : outcome is null);
            if (rollback)
                AssertUnposted(delivery, operation, "03R SQL-06 rolled-back Post leaves its Confirmed delivery and no movement");
            else
                Check("03R SQL-06 committed Post has one valued movement before terminal release", Execute(observer, """
                    SELECT 1 FROM dbo.InventoryDocument AS document
                    JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId
                    WHERE document.Id = @Id AND document.State = 3 AND document.Revision = @Revision
                        AND document.PostedOperationId = @OperationId AND movement.QuantityDelta = -1 AND movement.ValueDelta = -6;
                    """, ("@Id", delivery.Id), ("@Revision", delivery.Revision + 1), ("@OperationId", operation)) is 1);
            Check("03R SQL-06 close sets the final order state and revision only after a committed Post",
                Execute(observer, """
                    SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND State = @State AND Revision = @Revision;
                    """, ("@Id", order.Id), ("@State", rollback ? 2 : 3), ("@Revision", order.Revision + (rollback ? 0 : 1))) is 1);
            AssertReservation(order.ReservationOrderId!.Value, 1, 3m, rollback ? 3m : 0m, rollback ? 0m : 2m,
                "03R SQL-06 Post versus close preserves the allocation and releases the correct remainder");
            AssertStock(product, rollback ? 4m : 3m, rollback ? 3m : 0m, rollback ? 24m : 18m,
                "03R SQL-06 Post versus close preserves on-hand quantity, reserved balance and value");
        }

        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "REVERSE-ROLLBACK" : "REVERSE-COMMIT");
            Receive(product, 4m, 6m);
            var order = ConfirmOrder([new(1, product, each, 3m, 30m)]);
            var posted = Post(ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]));
            var competing = Guid.NewGuid();
            var error = Race($"03B-CONC-02 delivery Reverse waits behind order Close (rollback={rollback})", work =>
                orders.Close(work, order.Id, Revision(work.Connection, order.Id)), work =>
                orders.ReverseDelivery(work, posted.Id, posted.Revision, competing, Reason), rollback);
            Check("03B-CONC-02 reversal proceeds only if the terminal command rolls back", rollback
                ? error is null && OperationCount(competing) == 1 : error == "SalesOrderTransitionInvalid" && OperationCount(competing) == 0);
            AssertReservation(order.ReservationOrderId!.Value, 1, 3m, rollback ? 3m : 0m, rollback ? 0m : 2m,
                "03B-CONC-02 terminal and reversal races preserve the winning reservation state");
            AssertStock(product, rollback ? 4m : 3m, rollback ? 3m : 0m, rollback ? 24m : 18m,
                "03B-CONC-02 terminal and reversal races preserve the winning quantity and value");
        }

        var contested = AddProduct("DELIVERY-RACE");
        Receive(contested, 3m, 2m);
        var orderWithOne = ConfirmOrder([new(1, contested, each, 1m, 10m)]);
        var firstPending = ConfirmDelivery(orderWithOne.Id, [new(1, 1, each, 1m)]);
        var secondPending = ConfirmDelivery(orderWithOne.Id, [new(1, 1, each, 1m)]);
        var losing = Guid.NewGuid();
        var denied = Race("03B-CONC-02 competing deliveries for one remaining allocated unit", work =>
            orders.PostDelivery(work, firstPending.Id, firstPending.Revision, Guid.NewGuid()), work =>
            orders.PostDelivery(work, secondPending.Id, secondPending.Revision, losing));
        Check("03B-CONC-02 second delivery rechecks the depleted originating reservation", denied == "InvalidReservationConsumption");
        AssertUnposted(secondPending, losing, "03B-CONC-02 overdelivery race preserves only the first posting");
        AssertStock(contested, 2m, 0m, 4m, "03B-CONC-02 only one unit was delivered from the competed allocation");
    }

    private void VerifyTransactionFailures()
    {
        var product = AddProduct("ROLLBACK");
        Receive(product, 4m, 8m);
        var order = SaveOrder([new(1, product, each, 3m, 70m)]);
        var before = Counts();
        InjectConstraint("SalesOrder", $"Id <> {order.Id} OR State <> 2", work => orders.Confirm(work, order.Id, order.Revision));
        AssertNoConfirmation(order, before, "03B-TXN-01 rejected SO seal rolls reservation, snapshots and header back together");
        AssertStock(product, 4m, 0m, 32m, "03B-TXN-01 failed confirmation does not reserve stock");
        var confirmed = Confirm(order);
        var reservation = confirmed.ReservationOrderId!.Value;
        var delivery = ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]);
        var operation = Guid.NewGuid();
        InjectConstraint("InventoryDocument", $"PostedOperationId <> '{operation:D}'", work =>
            orders.PostDelivery(work, delivery.Id, delivery.Revision, operation));
        AssertUnposted(delivery, operation, "03B-TXN-01 failure sealing the delivery removes its operation, movements and transition");
        AssertReservation(reservation, 1, 3m, 3m, 0m, "03B-TXN-01 delivery failure does not consume the reservation");
        AssertStock(product, 4m, 3m, 32m, "03B-TXN-01 delivery failure preserves on hand and value");
        var successful = Post(delivery, operation);
        Check("03B-TXN-01 exact same operation can post as new after rollback", !successful.Replayed);
        InjectConstraint("SalesOrder", $"Id <> {order.Id} OR State <> 3", work =>
            orders.Close(work, order.Id, Revision(work.Connection, order.Id)));
        AssertReservation(reservation, 1, 3m, 2m, 0m, "03B-TXN-01 failed SO close rolls the release back");
        AssertStock(product, 3m, 2m, 24m, "03B-TXN-01 failed release preserves stock and active allocation");
        Check("03B-TXN-01 failed close leaves the reservation order active", Execute(observer,
            "SELECT 1 FROM dbo.InventoryReservationOrder WHERE OrderId = @Id AND ReleaseAction IS NULL;", ("@Id", reservation)) is 1);
        Finish(order.Id, close: true);

        var drift = AddProduct("PROJECTION");
        Receive(drift, 4m, 3m);
        var existing = ConfirmOrder([new(1, drift, each, 2m, 5m)]);
        var candidate = SaveOrder([new(1, drift, each, 1m, 5m)]);
        before = Counts();
        using (var writer = OpenConnection(connectionString))
        using (var work = BusinessUnitOfWork.Begin(writer))
        {
            Execute(writer, """
                UPDATE dbo.InventoryBalance SET ReservedQuantity = ReservedQuantity - 1
                WHERE WarehouseId = @Warehouse AND ProductId = @Product;
                """, ("@Warehouse", warehouse), ("@Product", drift));
            RejectSql("03B-TXN-01 SQL seal rejects coherent new reservation added to a stale stock projection", 51116, () =>
                orders.Confirm(work, candidate.Id, candidate.Revision));
        }
        AssertNoConfirmation(candidate, before, "03B-TXN-01 stale projection probe rolls back the attempted sales reservation");
        AssertReservation(existing.ReservationOrderId!.Value, 1, 2m, 2m, 0m, "03B-TXN-01 stale projection rollback preserves older reservation");
        AssertStock(drift, 4m, 2m, 12m, "03B-TXN-01 independent reader observes the original quantity, reservation and value");
        Check("03B-TXN-01 same unchanged order can confirm once the SQL projection is coherent", Confirm(candidate).State == SalesOrderState.Confirmed);
    }

    private void VerifyScope()
    {
        var product = AddProduct("SCOPE");
        Receive(product, 2m, 4m);
        var wrongUser = CreateUser(observer, "whms-03b-wrong-warehouse");
        AddGrant(observer, wrongUser, otherWarehouse);
        var limited = new SalesOrders(Context(wrongUser));
        var viewer = new SalesOrders(new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.View));
        var draft = SaveOrder([new(1, product, each, 1m, 20m)]);
        Reject("03B-SEC-01 other warehouse cannot confirm a Draft sale", "WarehouseScopeDenied", () => Commit(work => limited.Confirm(work, draft.Id, draft.Revision)));
        var otherDraft = Commit(work => limited.Save(work, null, null, Order([new(1, product, each, 1m, 20m)]) with { WarehouseId = otherWarehouse }));
        Reject("03B-SEC-01 an update must authorize both old and replacement warehouses", "WarehouseScopeDenied", () => Commit(work => limited.Save(work,
            otherDraft.Id, otherDraft.Revision, Order([new(1, product, each, 1m, 20m)]))));
        var order = Confirm(draft);
        Reject("03B-SEC-01 cannot create a delivery from an inaccessible SO", "WarehouseScopeDenied", () => Commit(work => limited.SaveDelivery(work,
            null, null, Delivery(order.Id, [new(1, 1, each, 1m)]))));
        var pending = ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]);
        var op = Guid.NewGuid();
        Reject("03B-SEC-01 other warehouse cannot post a ready delivery", "WarehouseScopeDenied", () => Commit(work => limited.PostDelivery(work, pending.Id, pending.Revision, op)));
        Reject("03B-SEC-01 read access does not grant Post action permission", "AccessDenied", () => Commit(work => viewer.PostDelivery(work, pending.Id, pending.Revision, op)));
        AssertUnposted(pending, op, "03B-SEC-01 denied Post leaves no mutation");
        var posted = Post(pending, op);
        Reject("03B-SEC-01 wrong warehouse cannot retry an exact operation", "WarehouseScopeDenied", () => Commit(work => limited.PostDelivery(work, pending.Id, pending.Revision, op)));
        var error = Race("03B-SEC-01 authorized exact retry holds grant through commit", work =>
            Check("03B-SEC-01 authorized writer sees historical delivery result", orders.PostDelivery(work, pending.Id, pending.Revision, op).Replayed), work =>
            Execute(work.Connection, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;", ("@User", user), ("@Warehouse", warehouse)));
        Check("03B-SEC-01 grant revocation completes after retry transaction", error is null);
        Reject("03B-SEC-01 revoked grant denies exact retry in the same service context", "WarehouseScopeDenied", () => Post(pending, op));
        Reject("03B-SEC-01 revoked grant denies fresh reversal", "WarehouseScopeDenied", () => Reverse(posted));
        AddGrant(observer, user, warehouse);
        AssertStock(product, 1m, 0m, 4m, "03B-SEC-01 authorized shipment remains the only stock effect");
    }

    private void SeedRestart()
    {
        var product = AddProduct("RESTART");
        Receive(product, 3m, 8m);
        var order = ConfirmOrder([new(1, product, each, 2m, 20m)]);
        var posted = Post(ConfirmDelivery(order.Id, [new(1, 1, each, 1m)]), RestartPost);
        var reverse = Reverse(posted, RestartReverse);
        Finish(order.Id, close: false);
        AssertMovement(reverse, 1, order.ReservationOrderId!.Value, 1, 1m, 8m, 8m,
            "03B-REC-01 committed compensation is recoverable after its acknowledgement is lost");
    }

    private SalesOrderDraft Order(IReadOnlyList<SalesOrderDraftLine> lines, int? taxId = null) => new(warehouse, customer, Date, taxId, lines);
    private SalesOrderResult SaveOrder(IReadOnlyList<SalesOrderDraftLine> lines, int? taxId = null) => Commit(work => orders.Save(work, null, null, Order(lines, taxId)));
    private SalesOrderResult ConfirmOrder(IReadOnlyList<SalesOrderDraftLine> lines, int? taxId = null) => Confirm(SaveOrder(lines, taxId));
    private SalesOrderResult Confirm(SalesOrderResult draft) => Commit(work => orders.Confirm(work, draft.Id, draft.Revision));
    private SalesOrderResult Finish(long orderId, bool close) => Commit(work => close
        ? orders.Close(work, orderId, Revision(work.Connection, orderId)) : orders.Cancel(work, orderId, Revision(work.Connection, orderId)));

    private static SalesDeliveryDraft Delivery(long orderId, IReadOnlyList<SalesDeliveryDraftLine> lines) => new(orderId, Date, lines);
    private InventoryDocumentResult SaveDelivery(long orderId, IReadOnlyList<SalesDeliveryDraftLine> lines) =>
        Commit(work => orders.SaveDelivery(work, null, null, Delivery(orderId, lines)));
    private InventoryDocumentResult ConfirmDelivery(long orderId, IReadOnlyList<SalesDeliveryDraftLine> lines) => Commit(work =>
    {
        var saved = orders.SaveDelivery(work, null, null, Delivery(orderId, lines));
        return orders.ConfirmDelivery(work, saved.Id, saved.Revision);
    });
    private InventoryDocumentResult Post(InventoryDocumentResult confirmed, Guid? operation = null) => Commit(work =>
        orders.PostDelivery(work, confirmed.Id, confirmed.Revision, operation ?? Guid.NewGuid()));
    private InventoryDocumentResult Reverse(InventoryDocumentResult posted, Guid? operation = null, string reason = Reason) => Commit(work =>
        orders.ReverseDelivery(work, posted.Id, posted.Revision, operation ?? Guid.NewGuid(), reason));

    private void InjectConstraint(string table, string predicate, Action<IUnitOfWork> command)
    {
        Execute(observer, $"ALTER TABLE dbo.{table} ADD CONSTRAINT CK_03B_FixtureFault CHECK ({predicate});");
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            RejectSql($"03B-TXN-01 injected seal failure in {table}", 547, () => command(work));
            Check($"03B-TXN-01 transaction remains committable after {table} rejects", Execute(writer, "SELECT CONVERT(int, XACT_STATE());") is 1);
            work.Commit();
        }
        finally
        {
            Execute(observer, $"ALTER TABLE dbo.{table} DROP CONSTRAINT CK_03B_FixtureFault;");
        }
    }

    private string? Race(string label, Action<IUnitOfWork> stage, Action<IUnitOfWork> run, bool rollback = false)
    {
        using var first = OpenConnection(connectionString);
        using var second = OpenConnection(connectionString);
        var leader = (int)Execute(first, "SELECT CONVERT(int, @@SPID);")!;
        var waiter = (int)Execute(second, "SELECT CONVERT(int, @@SPID);")!;
        using var leading = BusinessUnitOfWork.Begin(first);
        stage(leading);
        var pending = Task.Run(() =>
        {
            using var work = BusinessUnitOfWork.Begin(second);
            try
            {
                run(work);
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
                    SELECT 1 FROM sys.dm_exec_requests WHERE session_id = @Waiter AND blocking_session_id = @Leader AND LEFT(wait_type,6) = 'LCK_M_';
                    """, ("@Waiter", waiter), ("@Leader", leader)) is 1;
                if (blocked)
                    break;
                Thread.Sleep(20);
            }
            Check($"{label}: SQL observed session {waiter} waiting for {leader}", blocked);
            if (!rollback)
                leading.Commit();
        }
        finally
        {
            leading.Dispose();
            pending.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
        }
        return pending.GetAwaiter().GetResult();
    }

    private T Commit<T>(Func<IUnitOfWork, T> action)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = action(work);
        work.Commit();
        return result;
    }

    private void AssertReservation(long reservation, long line, decimal original, decimal remaining, decimal released, string name) => Check(name,
        Execute(observer, """
            SELECT 1 FROM dbo.InventoryReservation WHERE OrderId = @Id AND LineId = @Line AND OriginalQuantity = @Original
                AND RemainingQuantity = @Remaining AND ReleasedQuantity = @Released;
            """, ("@Id", reservation), ("@Line", line), ("@Original", original), ("@Remaining", remaining), ("@Released", released)) is 1);

    private void AssertStock(int product, decimal onHand, decimal reserved, decimal value, string name, int? stockWarehouse = null) => Check(name,
        Execute(observer, """
            SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId = @Warehouse AND ProductId = @Product
            AND BaseUnitMeasureId = @Unit AND OnHandQuantity = @OnHand AND ReservedQuantity = @Reserved AND InventoryValue = @Value;
            """, ("@Warehouse", stockWarehouse ?? warehouse), ("@Product", product), ("@Unit", each), ("@OnHand", onHand), ("@Reserved", reserved), ("@Value", value)) is 1);

    private void AssertMovement(InventoryDocumentResult document, long line, long reservation, long origin, decimal quantity, decimal amount, decimal unitCost, string name)
    {
        var row = observer.Query<Movement>("""
            SELECT ledger.ReservationOrderId AS Reservation, ledger.ReservationLineId AS Origin, ledger.QuantityDelta AS Quantity,
                ledger.ValueDelta AS Amount, ledger.UnitCost, operation.SourceNamespace
            FROM dbo.InventoryLedger AS ledger
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = ledger.OperationId
            WHERE ledger.OperationId = @OperationId AND ledger.LineId = @Line AND operation.DocumentId = @Id;
            """, new { document.OperationId, document.Id, Line = line }).Single();
        Check(FormattableString.Invariant($"{name}: source {row.Origin}, quantity {row.Quantity}, amount {row.Amount}, unit cost {row.UnitCost}"),
            row == new Movement(reservation, origin, quantity, amount, unitCost, 1));
    }

    private void AssertNoConfirmation(SalesOrderResult prior, TableCounts before, string message) => Check(message,
        Counts() == before && Execute(observer, """
            SELECT 1 FROM dbo.SalesOrder WHERE Id = @Id AND State = 1 AND Revision = @Revision AND ReservationOrderId IS NULL
            AND ConfirmedCurrency IS NULL AND NOT EXISTS (
                SELECT 1 FROM dbo.SalesOrderLine WHERE SalesOrderId = @Id AND (SnapshotBaseUnitMeasureId IS NOT NULL
                    OR SnapshotBaseQuantity IS NOT NULL OR SnapshotFactor IS NOT NULL OR LineAmount IS NOT NULL));
            """, ("@Id", prior.Id), ("@Revision", prior.Revision)) is 1);

    private void AssertUnposted(InventoryDocumentResult prior, Guid operation, string message) => Check(message,
        OperationCount(operation) == 0 && Execute(observer, """
            SELECT 1 FROM dbo.InventoryDocument WHERE Id = @Id AND State = 2 AND Revision = @Revision AND PostedOperationId IS NULL;
            """, ("@Id", prior.Id), ("@Revision", prior.Revision)) is 1 && Execute(observer,
        "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Op;", ("@Op", operation)) is 0);

    private TableCounts Counts() => observer.Query<TableCounts>("""
        SELECT (SELECT COUNT(*) FROM dbo.InventoryReservationOrder) AS Orders,
            (SELECT COUNT(*) FROM dbo.InventoryReservation) AS Allocations,
            (SELECT COUNT(*) FROM dbo.InventoryLedger) AS Ledger;
        """).Single();

    private int OperationCount(Guid id) => (int)Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Id;", ("@Id", id))!;
    private static long Revision(IDbConnection connection, long id) => (long)Execute(connection,
        "SELECT Revision FROM dbo.SalesOrder WHERE Id = @Id;", ("@Id", id))!;
    private int InsertName(string table, string name) => (int)Execute(observer, $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;
    private int AddProduct(string tag) => CreateProduct(observer, "03B-" + tag, each, group);

    private void Convert(int product, int unit, decimal factor) => Execute(observer, """
        INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Unit, @Factor);
        """, ("@Product", product), ("@Unit", unit), ("@Factor", factor));

    private QuantityPostResult Receive(int product, decimal quantity, decimal cost, int? stockWarehouse = null) => Commit(work =>
        new QuantityPosting(account).Post(work, new(Guid.NewGuid(), "SalesFixtureOpening", ++stockSourceId, Date,
            [new(1, stockWarehouse ?? warehouse, product, each, quantity, AcquisitionUnitCost: cost)])));

    private QuantityPostResult Issue(int product, decimal quantity) => Commit(work => new QuantityPosting(account).Post(work,
        new(Guid.NewGuid(), "SalesFixtureIssue", ++stockSourceId, Date, [new(1, warehouse, product, each, -quantity)])));

    private static void RejectBusiness(string label, Action run)
    {
        try { run(); }
        catch (ValidationError error) { Check($"{label}: {error.ErrorCode}", true); return; }
        Check(label + " must reject", false);
    }

    private static InventoryFixtureContext Context(int user) => new(Principal(user), WarehousePermissionKeys.View, WarehousePermissionKeys.Create,
        WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post, WarehousePermissionKeys.Cancel,
        WarehousePermissionKeys.Close, WarehousePermissionKeys.Reverse);

    public void Dispose() => observer.Dispose();

    private sealed record TableCounts(int Orders, int Allocations, int Ledger);
    private sealed record Movement(long Reservation, long Origin, decimal Quantity, decimal Amount, decimal UnitCost, byte SourceNamespace);
    private sealed record RestartFacts(long Id, long Revision, byte OrderState, long ReservationOrderId, string PostedAtUtc, string ReversedAtUtc);
}
