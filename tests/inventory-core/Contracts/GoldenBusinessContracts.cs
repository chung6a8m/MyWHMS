using System.Data;
using MyWHMS.Adjustments;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.Purchasing;
using MyWHMS.Returns;
using MyWHMS.Sales;
using MyWHMS.StockCounts;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using static InventoryFixture;

internal sealed class GoldenBusinessContracts
{
    private const string Actor = "whms-06a-golden";
    private const string WarehouseA = "06A Golden A";
    private const string WarehouseB = "06A Golden B";
    private const string GoldenProduct = "06A-GOLDEN";
    private const string CountCorrection = "Correct the posted count";
    private static readonly DateOnly Date = new(2026, 12, 7);
    private static readonly Guid TransferReceipt = Guid.Parse("67a436a0-301a-4769-8a0c-31ed7c3e06a1");
    private static readonly Guid ReturnPost = Guid.Parse("67a436a0-301a-4769-8a0c-31ed7c3e06a2");
    private static readonly Guid CountPost = Guid.Parse("67a436a0-301a-4769-8a0c-31ed7c3e06a3");
    private static readonly Guid CountReverse = Guid.Parse("67a436a0-301a-4769-8a0c-31ed7c3e06a4");
    private readonly string connectionString;
    private readonly IDbConnection observer;
    private readonly int warehouseA;
    private readonly int warehouseB;
    private readonly int actor;
    private readonly int each;
    private readonly int carton;
    private readonly int group;
    private readonly int vendor;
    private readonly int customer;
    private readonly PurchaseOrders purchasing;
    private readonly SalesOrders selling;
    private readonly TransferWorkflow transfers;
    private readonly CommercialReturns returns;
    private readonly StockAdjustmentWorkflow adjustments;
    private readonly StockCountWorkflow counts;

    private GoldenBusinessContracts(string connectionString, IDbConnection observer)
    {
        this.connectionString = connectionString;
        this.observer = observer;
        warehouseA = CreateWarehouse(observer, WarehouseA);
        warehouseB = CreateWarehouse(observer, WarehouseB);
        actor = CreateUser(observer, Actor);
        AddGrant(observer, actor, warehouseA);
        AddGrant(observer, actor, warehouseB);
        each = InsertName("UnitMeasure", "06A Each");
        carton = InsertName("UnitMeasure", "06A Case");
        group = InsertName("ProductGroup", "06A Golden Products");
        vendor = InsertPartner("Vendor");
        customer = InsertPartner("Customer");
        var context = Context(actor);
        purchasing = new(context);
        selling = new(context);
        transfers = new(context);
        returns = new(context);
        adjustments = new(context);
        counts = new(context);
    }

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var fixture = new GoldenBusinessContracts(connectionString, observer);
        fixture.RunGolden();
        fixture.RunVariedCost();
    }

    private void RunGolden()
    {
        var product = CreateProduct(observer, GoldenProduct, each, group);
        Execute(observer, """
            INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Unit, 10);
            """, ("@Product", product), ("@Unit", carton));
        Checkpoint("start", product, 0, 0, 0, 0, 0, 0);

        var purchase = ConfirmPurchase(product, carton, 15, 100000);
        var firstReceipt = Receive(purchase, carton, 10);
        AssertMovement(firstReceipt.OperationId!.Value, firstReceipt.Id, "GoodsReceive", warehouseA, product, 100, 1000000);
        Checkpoint("receive 100", product, 100, 1000000, 0, 0, 0, 1);
        var secondReceipt = Receive(purchase, carton, 5);
        AssertMovement(secondReceipt.OperationId!.Value, secondReceipt.Id, "GoodsReceive", warehouseA, product, 50, 500000);
        Checkpoint("receive 50", product, 150, 1500000, 0, 0, 0, 2);
        var closedPurchase = Commit(work => purchasing.Close(work, purchase.Id, OrderRevision("PurchaseOrder", purchase.Id)));
        Check("06A-STATE purchase is closed with both authoritative receipts linked to its frozen order line",
            closedPurchase.State == PurchaseOrderState.Closed && Execute(observer, """
                SELECT COUNT(*) FROM dbo.PurchaseOrderLine AS source
                JOIN dbo.PurchaseOrder AS orders ON orders.Id = source.PurchaseOrderId
                JOIN dbo.PurchaseReceiptLine AS link ON link.PurchaseOrderId = source.PurchaseOrderId
                    AND link.PurchaseOrderLineId = source.LineId
                JOIN dbo.InventoryDocument AS receipt ON receipt.Id = link.DocumentId
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId = receipt.PostedOperationId AND movement.LineId = link.LineId
                WHERE orders.Id = @Order AND orders.State = 3 AND orders.ConfirmedCurrency = 'VND'
                    AND source.LineId = 1 AND source.UnitMeasureId = @Carton AND source.SnapshotFactor = 10
                    AND source.SnapshotBaseQuantity = 150 AND source.LineAmount = 1500000
                    AND receipt.State = 3 AND movement.ProductId = @Product
                    AND ((receipt.Id = @First AND movement.QuantityDelta = 100 AND movement.ValueDelta = 1000000)
                        OR (receipt.Id = @Second AND movement.QuantityDelta = 50 AND movement.ValueDelta = 500000));
                """, ("@Order", purchase.Id), ("@Carton", carton), ("@Product", product), ("@First", firstReceipt.Id),
                ("@Second", secondReceipt.Id)) is 2);

        var sale = ConfirmSale(product, carton, 6);
        Checkpoint("confirm sale 60", product, 150, 1500000, 0, 0, 60, 2);
        var firstDelivery = Deliver(sale, carton, 4);
        AssertMovement(firstDelivery.OperationId!.Value, firstDelivery.Id, "Delivery", warehouseA, product, -40, -400000);
        Checkpoint("deliver 40", product, 110, 1100000, 0, 0, 20, 3);
        var secondDelivery = Deliver(sale, carton, 2);
        AssertMovement(secondDelivery.OperationId!.Value, secondDelivery.Id, "Delivery", warehouseA, product, -20, -200000);
        Checkpoint("deliver 20", product, 90, 900000, 0, 0, 0, 4);
        Commit(work => selling.Close(work, sale.Id, OrderRevision("SalesOrder", sale.Id)));
        AssertClosedSale(sale, firstDelivery.Id, secondDelivery.Id);

        var transfer = Commit(work => transfers.Save(work, null, null, warehouseA, warehouseB, Date, [new(product, carton, 3)]));
        var confirmedTransfer = Commit(work => transfers.Change(work, transfer.Id, transfer.Revision, TransferAction.Confirm));
        Execute(observer, """
            UPDATE dbo.ProductUnitConversion SET Factor = 12 WHERE ProductId = @Product AND UnitMeasureId = @Unit;
            """, ("@Product", product), ("@Unit", carton));
        var dispatched = Commit(work => transfers.Change(work, transfer.Id, confirmedTransfer.Revision, TransferAction.Dispatch, Guid.NewGuid()));
        var dispatchId = TransferDocument(transfer.Id, receipt: false);
        AssertMovement(dispatched.OperationId!.Value, dispatchId, "TransferOut", warehouseA, product, -30, -300000);
        AssertInTransit(transfer.Id);
        Checkpoint("dispatch 30 with 300000 in transit", product, 60, 600000, 0, 0, 0, 5);

        TransferResult ReceiveTransfer(IUnitOfWork work) =>
            transfers.Change(work, transfer.Id, dispatched.Revision, TransferAction.Receive, TransferReceipt, receiptDate: Date);

        var outsider = new TransferWorkflow(Context(CreateUser(observer, "whms-06a-outsider")));
        Reject("06A-SEC outsider with Post permission lacks warehouse scope", "WarehouseScopeDenied", () =>
            Commit(work => outsider.Change(work, transfer.Id, dispatched.Revision, TransferAction.Receive, TransferReceipt, receiptDate: Date)));
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;",
            ("@User", actor), ("@Warehouse", warehouseB));
        Reject("06A-SEC existing service rechecks the revoked destination grant", "WarehouseScopeDenied", () => Commit(ReceiveTransfer));
        AddGrant(observer, actor, warehouseB);
        using (var writer = OpenConnection(connectionString))
        using (var work = BusinessUnitOfWork.Begin(writer))
            Check("06A-TXN transfer receipt executes inside a transaction that is disposed without commit",
                ReceiveTransfer(work) is { State: TransferState.Received, Replayed: false });
        AssertInTransit(transfer.Id);
        Check("06A-TXN rolled-back receipt leaves no command or operation", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation
            """, ("@Operation", TransferReceipt)) is 0 && Execute(observer, """
                SELECT COUNT(*) FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation;
                """, ("@Operation", TransferReceipt)) is 0);
        Checkpoint("transfer receipt rollback", product, 60, 600000, 0, 0, 0, 5);
        var received = Commit(ReceiveTransfer);
        Check("06A-IDEMP same GUID after rollback commits once and exact retry recovers its result",
            received is { State: TransferState.Received, Replayed: false } &&
            Commit(ReceiveTransfer) == received with { Replayed = true });
        var receiptId = TransferDocument(transfer.Id, receipt: true);
        AssertMovement(TransferReceipt, receiptId, "TransferIn", warehouseB, product, 30, 300000);
        Check("06A-UOM transfer receipt depends on its dispatch and carries the original case conversion",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
                JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
                JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = receipt.Id
                JOIN dbo.ProductUnitConversion AS conversion ON conversion.ProductId = line.ProductId AND conversion.UnitMeasureId = line.UnitMeasureId
                WHERE transfer.Id = @Transfer AND transfer.State = 4 AND receipt.DependsOnDocumentId = transfer.DispatchDocumentId
                    AND line.UnitMeasureId = @Carton AND line.SnapshotBaseUnitMeasureId = @Each
                    AND line.Quantity = 3 AND line.SnapshotFactor = 10 AND line.SnapshotBaseQuantity = 30 AND conversion.Factor = 12;
                """, ("@Transfer", transfer.Id), ("@Carton", carton), ("@Each", each)) is 1);
        Checkpoint("receive transfer 30", product, 60, 600000, 30, 300000, 0, 6);

        var returnDraft = Commit(work => returns.Save(work, null, null,
            new("SalesReturn", firstDelivery.Id, Date, [new(1, carton, 0.5m)])));
        var confirmedReturn = Commit(work => returns.Confirm(work, returnDraft.Id, returnDraft.Revision));
        Reject("06A-IDEMP sales return cannot claim a transfer command's GUID", "InventoryReplayConflict", () =>
            Commit(work => returns.Post(work, confirmedReturn.Id, confirmedReturn.Revision, TransferReceipt)));
        var customerReturn = Commit(work => returns.Post(work, confirmedReturn.Id, confirmedReturn.Revision, ReturnPost));
        AssertMovement(ReturnPost, customerReturn.Id, "SalesReturn", warehouseA, product, 5, 50000);
        Check("06A-REV sales return binds to the original delivery line with its frozen conversion and original value",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS returned
                JOIN dbo.InventoryDocument AS source ON source.Id = returned.DependsOnDocumentId
                JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId = returned.PostedOperationId AND movement.LineId = line.LineId
                JOIN dbo.InventoryLedger AS original ON original.Id = movement.OriginalLedgerId AND original.OperationId = source.PostedOperationId
                WHERE returned.Id = @Return AND source.Id = @Source AND line.SnapshotFactor = 10
                    AND line.OriginalLedgerId = original.Id AND original.LineId = 1
                    AND original.QuantityDelta = -40 AND original.ValueDelta = -400000;
                """, ("@Return", customerReturn.Id), ("@Source", firstDelivery.Id)) is 1);
        AssertClosedSale(sale, firstDelivery.Id, secondDelivery.Id);
        Checkpoint("return 5", product, 65, 650000, 30, 300000, 0, 7);

        var adjusted = PostAdjustment(StockAdjustmentKind.Negative, warehouseB, product, 2);
        AssertMovement(adjusted.OperationId!.Value, adjusted.Id, "NegativeAdjustment", warehouseB, product, -2, -20000);
        Checkpoint("adjust B by -2", product, 65, 650000, 28, 280000, 0, 8);
        var scrapped = PostAdjustment(StockAdjustmentKind.Scrap, warehouseA, product, 3);
        AssertMovement(scrapped.OperationId!.Value, scrapped.Id, "Scrapping", warehouseA, product, -3, -30000);
        Checkpoint("scrap A by -3", product, 62, 620000, 28, 280000, 0, 9);

        var count = Commit(work => counts.Save(work, null, null, warehouseB, Date, [new(product, each, 30)]));
        var confirmedCount = Commit(work => counts.Change(work, count.Id, count.Revision, StockCountAction.Confirm));
        Check("06A-COUNT confirmation captures book quantity, value and the last movement on the B stock key",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.StockCountLine AS line
                JOIN dbo.InventoryLedger AS movement ON movement.Id = line.SnapshotLedgerId
                WHERE line.CountId = @Count AND line.ProductId = @Product AND line.SnapshotBaseQuantity = 30
                    AND line.SnapshotOnHandQuantity = 28 AND line.SnapshotInventoryValue = 280000
                    AND line.SnapshotAcquisitionAmount = 20000 AND movement.OperationId = @Adjustment;
                """, ("@Count", count.Id), ("@Product", product), ("@Adjustment", adjusted.OperationId)) is 1);
        Checkpoint("count confirmation", product, 62, 620000, 28, 280000, 0, 9);
        var postedCount = Commit(work => counts.Change(work, count.Id, confirmedCount.Revision, StockCountAction.Post, CountPost));
        var varianceId = (long)Execute(observer, "SELECT VarianceDocumentId FROM dbo.StockCount WHERE Id = @Id;", ("@Id", count.Id))!;
        AssertMovement(CountPost, varianceId, "StockCountVariance", warehouseB, product, 2, 20000);
        Checkpoint("count B at 30", product, 62, 620000, 30, 300000, 0, 10);
        var reversedCount = Commit(work => counts.Change(work, count.Id, postedCount.Revision, StockCountAction.Reverse, CountReverse, CountCorrection));
        Check("06A-REV stock count compensation links the original immutable movement",
            reversedCount.State == InventoryDocumentState.Reversed && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger AS original
                JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = original.Id
                JOIN dbo.InventoryDocument AS variance ON variance.PostedOperationId = original.OperationId
                    AND variance.ReversalOperationId = compensation.OperationId
                JOIN dbo.StockCount AS countHeader ON countHeader.VarianceDocumentId = variance.Id
                WHERE original.OperationId = @Post AND compensation.OperationId = @Reverse AND countHeader.Id = @Count
                    AND countHeader.State = 5 AND original.QuantityDelta = 2 AND original.ValueDelta = 20000
                    AND compensation.QuantityDelta = -2 AND compensation.ValueDelta = -20000;
                """, ("@Post", CountPost), ("@Reverse", CountReverse), ("@Count", count.Id)) is 1);
        Checkpoint("reverse count B", product, 62, 620000, 28, 280000, 0, 11);
    }

    private void RunVariedCost()
    {
        var product = CreateProduct(observer, "06A-VARIED", each, group);
        Receive(ConfirmPurchase(product, each, 100, 10000), each, 100);
        Receive(ConfirmPurchase(product, each, 50, 11000), each, 50);
        Checkpoint("varied cost before issue", product, 150, 1550000, 0, 0, 0, 2);
        var sale = ConfirmSale(product, each, 150);
        Checkpoint("varied cost sale reserves 150", product, 150, 1550000, 0, 0, 150, 2);
        var first = Deliver(sale, each, 1);
        AssertMovement(first.OperationId!.Value, first.Id, "Delivery", warehouseA, product, -1, -10333.333333m);
        Checkpoint("varied cost rounds first issue", product, 149, 1539666.666667m, 0, 0, 149, 3);
        var remainder = Deliver(sale, each, 149);
        AssertMovement(remainder.OperationId!.Value, remainder.Id, "Delivery", warehouseA, product, -149, -1539666.666667m);
        Checkpoint("varied cost full depletion uses exact remaining value", product, 0, 0, 0, 0, 0, 4);
    }

    private void AssertClosedSale(SalesOrderResult sale, long firstDelivery, long secondDelivery) =>
        Check("06A-RES closed sale retains its 60 fulfilled units, original line ownership and zero remaining allocation", Execute(observer, """
            SELECT COUNT(*) FROM dbo.SalesOrder AS orderHeader
            JOIN dbo.SalesOrderLine AS line ON line.SalesOrderId = orderHeader.Id
            JOIN dbo.InventoryReservationOrder AS reserveHeader ON reserveHeader.OrderId = orderHeader.ReservationOrderId
            JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = reserveHeader.OrderId AND reservation.LineId = line.LineId
            JOIN dbo.SalesDelivery AS delivery ON delivery.SalesOrderId = orderHeader.Id
            JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId
                AND movement.ReservationOrderId = reservation.OrderId AND movement.ReservationLineId = reservation.LineId
            WHERE orderHeader.Id = @Sale AND orderHeader.State = 3 AND orderHeader.ConfirmedCurrency = 'VND'
                AND line.SnapshotBaseQuantity = 60 AND line.SnapshotFactor = 10 AND line.UnitMeasureId = @Carton
                AND reservation.OriginalQuantity = 60 AND reservation.RemainingQuantity = 0 AND reservation.ReleasedQuantity = 0
                AND reserveHeader.ReleaseAction = 2 AND document.State = 3
                AND ((document.Id = @First AND movement.QuantityDelta = -40) OR (document.Id = @Second AND movement.QuantityDelta = -20));
            """, ("@Sale", sale.Id), ("@Carton", carton), ("@First", firstDelivery), ("@Second", secondDelivery)) is 2);

    private void AssertInTransit(long transferId) =>
        Check("06A-VAL dispatched transfer has no receipt and carries 30 base units worth 300000", Execute(observer, """
            SELECT COUNT(*) FROM dbo.WarehouseTransfer AS transfer
            JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = transfer.DispatchDocumentId
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = dispatch.PostedOperationId
            WHERE transfer.Id = @Transfer AND transfer.State = 3 AND transfer.ReceiptDocumentId IS NULL
                AND dispatch.State = 3 AND movement.QuantityDelta = -30 AND movement.ValueDelta = -300000;
            """, ("@Transfer", transferId)) is 1);

    private long TransferDocument(long transferId, bool receipt) =>
        (long)Execute(observer, receipt
            ? "SELECT ReceiptDocumentId FROM dbo.WarehouseTransfer WHERE Id = @Id;"
            : "SELECT DispatchDocumentId FROM dbo.WarehouseTransfer WHERE Id = @Id;", ("@Id", transferId))!;

    private void AssertMovement(Guid operation, long document, string sourceType, int warehouse, int product,
        decimal quantity, decimal value) =>
        Check(FormattableString.Invariant($"06A-SOURCE {sourceType} document={document} operation={operation} stock={quantity} value={value}"),
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryOperation AS operation
                JOIN dbo.InventoryDocument AS document ON document.Id = operation.DocumentId AND document.PostedOperationId = operation.OperationId
                JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id AND line.LineId = 1
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId = operation.OperationId AND movement.LineId = line.LineId
                WHERE operation.OperationId = @Operation AND operation.SourceNamespace = 1 AND operation.DocumentType = @Type
                    AND document.Id = @Document AND document.State = 3 AND operation.BaseCurrency = 'VND'
                    AND movement.WarehouseId = @Warehouse AND movement.ProductId = @Product AND movement.BaseUnitMeasureId = @Each
                    AND movement.QuantityDelta = @Quantity AND movement.ValueDelta = @Value;
                """, ("@Operation", operation), ("@Type", sourceType), ("@Document", document), ("@Warehouse", warehouse),
                ("@Product", product), ("@Each", each), ("@Quantity", quantity), ("@Value", value)) is 1);

    private void Checkpoint(string label, int product, decimal quantityA, decimal valueA, decimal quantityB,
        decimal valueB, decimal reserved, int movements)
    {
        var a = ReadStock(observer, product, warehouseA);
        var b = ReadStock(observer, product, warehouseB);
        CheckStock(label + " A", a, quantityA, valueA, reserved);
        CheckStock(label + " B", b, quantityB, valueB, 0);
        var counts = observer.Query<MovementCounts>("""
            SELECT COUNT(*) AS Movements, COUNT(DISTINCT OperationId) AS Operations, COUNT(ValueDelta) AS Valued
            FROM dbo.InventoryLedger WHERE ProductId = @Product;
            """, new { Product = product }).Single();
        Check(FormattableString.Invariant($"06A-LEDGER {label} warehouse inventory value expected={valueA + valueB} actual={a.BalanceValue + b.BalanceValue}, expected movements={movements} actual={counts.Movements} valued={counts.Valued} operations={counts.Operations}"),
            a.BalanceValue + b.BalanceValue == valueA + valueB && counts.Movements == movements &&
            counts.Valued == movements && counts.Operations == movements);
    }

    private static StockTotals ReadStock(IDbConnection observer, int product, int warehouse) =>
        observer.Query<StockTotals>("""
            SELECT
                COALESCE((SELECT OnHandQuantity FROM dbo.InventoryBalance WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS BalanceQuantity,
                COALESCE((SELECT InventoryValue FROM dbo.InventoryBalance WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS BalanceValue,
                COALESCE((SELECT ReservedQuantity FROM dbo.InventoryBalance WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS BalanceReserved,
                COALESCE((SELECT SUM(QuantityDelta) FROM dbo.InventoryLedger WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS LedgerQuantity,
                COALESCE((SELECT SUM(ValueDelta) FROM dbo.InventoryLedger WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS LedgerValue,
                COALESCE((SELECT SUM(RemainingQuantity) FROM dbo.InventoryReservation WHERE ProductId = @Product AND WarehouseId = @Warehouse), 0) AS AllocationReserved;
            """, new { Product = product, Warehouse = warehouse }).Single();

    private static void CheckStock(string label, StockTotals actual, decimal quantity, decimal value, decimal reserved) =>
        Check(FormattableString.Invariant($"06A-STOCK {label} expected qty/value/reserved={quantity}/{value}/{reserved} balance={actual.BalanceQuantity}/{actual.BalanceValue}/{actual.BalanceReserved} ledger/allocations={actual.LedgerQuantity}/{actual.LedgerValue}/{actual.AllocationReserved}"),
            actual.BalanceQuantity == quantity && actual.LedgerQuantity == quantity && actual.BalanceValue == value &&
            actual.LedgerValue == value && actual.BalanceReserved == reserved && actual.AllocationReserved == reserved);

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var actor = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @Actor;", ("@Actor", Actor))!;
        var a = (int)Execute(observer, "SELECT Id FROM dbo.Warehouse WHERE Name = @Name;", ("@Name", WarehouseA))!;
        var b = (int)Execute(observer, "SELECT Id FROM dbo.Warehouse WHERE Name = @Name;", ("@Name", WarehouseB))!;
        var product = (int)Execute(observer, "SELECT Id FROM dbo.Product WHERE Number = @Number;", ("@Number", GoldenProduct))!;
        var transfer = (long)Execute(observer, "SELECT TransferId FROM dbo.WarehouseTransferCommand WHERE OperationId = @Operation;",
            ("@Operation", TransferReceipt))!;
        var returned = (long)Execute(observer, "SELECT DocumentId FROM dbo.CommercialReturn AS metadata JOIN dbo.InventoryDocument AS document ON document.Id = metadata.DocumentId WHERE document.PostedOperationId = @Operation;",
            ("@Operation", ReturnPost))!;
        var count = (long)Execute(observer, "SELECT CountId FROM dbo.StockCountAudit WHERE OperationId = @Operation;",
            ("@Operation", CountPost))!;
        var before = OperationFacts(observer, product);
        var context = Context(actor);
        using (var writer = OpenConnection(connectionString))
        using (var work = BusinessUnitOfWork.Begin(writer))
        {
            var transfers = new TransferWorkflow(context);
            var returns = new CommercialReturns(context);
            var counts = new StockCountWorkflow(context);
            Check("06A-REC new process recovers the historical transfer receipt", transfers.Change(work, transfer, 3,
                TransferAction.Receive, TransferReceipt, receiptDate: Date) == new TransferResult(transfer, 4, TransferState.Received, TransferReceipt, true));
            Check("06A-REC new process recovers the historical sales return", returns.Post(work, returned, 2, ReturnPost) ==
                new InventoryDocumentResult(returned, 3, InventoryDocumentState.Posted, ReturnPost, true));
            Check("06A-REC new process recovers the original stock count post and its reversal",
                counts.Change(work, count, 2, StockCountAction.Post, CountPost) ==
                    new StockCountResult(count, 3, InventoryDocumentState.Posted, CountPost, true) &&
                counts.Change(work, count, 3, StockCountAction.Reverse, CountReverse, CountCorrection) ==
                    new StockCountResult(count, 4, InventoryDocumentState.Reversed, CountReverse, true));
            work.Commit();
        }
        Check("06A-REC replay preserves all 11 operation identities, audit dates and immutable ledger facts",
            before.Count == 11 && before.SequenceEqual(OperationFacts(observer, product)));
        CheckStock("restart A", ReadStock(observer, product, a), 62, 620000, 0);
        CheckStock("restart B", ReadStock(observer, product, b), 28, 280000, 0);
    }

    private static List<string> OperationFacts(IDbConnection observer, int product) =>
        observer.Query<string>("""
            SELECT CONCAT(operation.OperationId, '|', operation.DocumentType, '|', operation.DocumentId, '|',
                CONVERT(varchar(33), operation.PostedAtUtc, 126), '|', CONVERT(varchar(10), operation.BusinessDate, 23), '|',
                movement.Id, '|', movement.QuantityDelta, '|', movement.ValueDelta, '|',
                movement.ReservationOrderId, '|', movement.OriginalLedgerId, '|', movement.ReversesLedgerId)
            FROM dbo.InventoryLedger AS movement
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
            WHERE movement.ProductId = @Product ORDER BY movement.Id;
            """, new { Product = product }).ToList();

    private PurchaseOrderResult ConfirmPurchase(int product, int unit, decimal quantity, decimal unitPrice)
    {
        var draft = Commit(work => purchasing.Save(work, null, null, new(warehouseA, vendor, Date, null, [new(1, product, unit, quantity, unitPrice)])));
        return Commit(work => purchasing.Confirm(work, draft.Id, draft.Revision));
    }

    private PurchaseReceiptResult Receive(PurchaseOrderResult order, int unit, decimal quantity)
    {
        var draft = Commit(work => purchasing.SaveReceipt(work, null, null, new(order.Id, Date, [new(1, 1, unit, quantity)])));
        var confirmed = Commit(work => purchasing.ConfirmReceipt(work, draft.Id, draft.Revision));
        return Commit(work => purchasing.PostReceipt(work, confirmed.Id, confirmed.Revision, Guid.NewGuid()));
    }

    private SalesOrderResult ConfirmSale(int product, int unit, decimal quantity)
    {
        var draft = Commit(work => selling.Save(work, null, null, new(warehouseA, customer, Date, null, [new(1, product, unit, quantity, 200000)])));
        return Commit(work => selling.Confirm(work, draft.Id, draft.Revision));
    }

    private InventoryDocumentResult Deliver(SalesOrderResult order, int unit, decimal quantity)
    {
        var draft = Commit(work => selling.SaveDelivery(work, null, null, new(order.Id, Date, [new(1, 1, unit, quantity)])));
        var confirmed = Commit(work => selling.ConfirmDelivery(work, draft.Id, draft.Revision));
        return Commit(work => selling.PostDelivery(work, confirmed.Id, confirmed.Revision, Guid.NewGuid()));
    }

    private InventoryDocumentResult PostAdjustment(StockAdjustmentKind kind, int warehouse, int product, decimal quantity)
    {
        var draft = Commit(work => adjustments.Save(work, null, null, kind, Date, kind == StockAdjustmentKind.Scrap ? warehouse : null,
            "06A stock audit", [new(warehouse, product, each, quantity)]));
        var confirmed = Commit(work => adjustments.Change(work, draft.Id, draft.Revision, StockAdjustmentAction.Confirm));
        return Commit(work => adjustments.Change(work, confirmed.Id, confirmed.Revision, StockAdjustmentAction.Post, Guid.NewGuid()));
    }

    private long OrderRevision(string table, long id) => (long)Execute(observer, $"SELECT Revision FROM dbo.{table} WHERE Id = @Id;", ("@Id", id))!;

    private int InsertName(string table, string name) => (int)Execute(observer,
        $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

    private int InsertPartner(string kind)
    {
        var group = InsertName(kind + "Group", "06A Partner Group");
        var category = InsertName(kind + "Category", "06A Partner Category");
        return (int)Execute(observer, $"""
            INSERT dbo.{kind} (Number, Name, Street, City, State, ZipCode, Country, PhoneNumber, EmailAddress, {kind}GroupId, {kind}CategoryId)
            OUTPUT inserted.Id VALUES ('06A-PARTNER', '06A Partner', 'Fixture Street', 'City', 'Province', '00000', 'VN',
                '0000000000', 'whms-06a@example.test', @Group, @Category);
            """, ("@Group", group), ("@Category", category))!;
    }

    private T Commit<T>(Func<IUnitOfWork, T> command)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = command(work);
        work.Commit();
        return result;
    }

    private static InventoryFixtureContext Context(int user) => new(Principal(user),
        WarehousePermissionKeys.View, WarehousePermissionKeys.Create, WarehousePermissionKeys.Confirm,
        WarehousePermissionKeys.Post, WarehousePermissionKeys.Close, WarehousePermissionKeys.Reverse);

    private sealed class StockTotals
    {
        public decimal BalanceQuantity { get; set; }
        public decimal BalanceValue { get; set; }
        public decimal BalanceReserved { get; set; }
        public decimal LedgerQuantity { get; set; }
        public decimal LedgerValue { get; set; }
        public decimal AllocationReserved { get; set; }
    }

    private sealed class MovementCounts
    {
        public int Movements { get; set; }
        public int Operations { get; set; }
        public int Valued { get; set; }
    }
}
