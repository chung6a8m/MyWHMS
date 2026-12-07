using System.Data;
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.Purchasing;
using MyWHMS.WarehouseSecurity;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions.DependencyInjection;
using Serenity.Localization;
using Serenity.Services;
using static InventoryFixture;

internal sealed class PurchaseWorkflowContracts : IDisposable
{
    private static readonly DateOnly DocumentDate = new(2026, 12, 7);
    private static readonly Guid RestartPost = Guid.Parse("79c51ee6-1998-431b-bc12-2513c7f84ac1");
    private static readonly Guid RestartReverse = Guid.Parse("79c51ee6-1998-431b-bc12-2513c7f84ac2");
    private const string Reason = "Purchase fixture correction";
    private const string RestartUser = "whms-03a-purchase-writer";
    private const decimal LargestQuantity = 9999999999999.999999m;
    private readonly string connectionString;
    private readonly IDbConnection observer;
    private readonly PurchaseOrders orders;
    private readonly int warehouse;
    private readonly int otherWarehouse;
    private readonly int vendor;
    private readonly int each;
    private readonly int carton;
    private readonly int alternate;
    private readonly int group;
    private readonly int tax;
    private readonly int user;

    private PurchaseWorkflowContracts(string connectionString) : this(connectionString, OpenConnection(connectionString))
    {
    }

    private PurchaseWorkflowContracts(string connectionString, IDbConnection observer)
    {
        this.connectionString = connectionString;
        this.observer = observer;
        warehouse = CreateWarehouse(observer, "03A main warehouse");
        otherWarehouse = CreateWarehouse(observer, "03A other warehouse");
        user = CreateUser(observer, RestartUser);
        AddGrant(observer, user, warehouse);
        AddGrant(observer, user, otherWarehouse);
        orders = new(FullContext(user));
        each = InsertName("UnitMeasure", "03A Each");
        carton = InsertName("UnitMeasure", "03A Case");
        alternate = InsertName("UnitMeasure", "03A Alternate");
        group = InsertName("ProductGroup", "03A Products");
        var vendorGroup = InsertName("VendorGroup", "03A Vendors");
        var vendorCategory = InsertName("VendorCategory", "03A Category");
        vendor = (int)Execute(observer, """
            INSERT dbo.Vendor (Number, Name, Street, City, State, ZipCode, Country, PhoneNumber,
                EmailAddress, VendorGroupId, VendorCategoryId) OUTPUT inserted.Id
            VALUES ('VND-03A', '03A Vendor', 'Fixture Street', 'City', 'Province', '00000', 'VN',
                '0000000000', 'whms-03a@example.test', @Group, @Category);
            """, ("@Group", vendorGroup), ("@Category", vendorCategory))!;
        tax = (int)Execute(observer, "INSERT dbo.Tax (Name, Percentage) OUTPUT inserted.Id VALUES ('03A Ten Percent', 10);")!;
    }

    internal static void RunBeforeHistory(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        Check("03A-UOM-01 currency and PO snapshot guards start before inventory history",
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryOperation;") is 0);
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            var fixture = new PurchaseWorkflowContracts(connectionString, observer);
            var product = fixture.AddProduct("PRE-HISTORY", 3m);
            var order = fixture.orders.Save(work, null, null, fixture.Order([new(1, product, fixture.carton, 1m, 100m)]));
            order = fixture.orders.Confirm(work, order.Id, order.Revision);
            fixture.VerifyOrderBaseUnitGuard(work, product);
            var receipt = fixture.orders.SaveReceipt(work, null, null, Receipt(order.Id, [new(1, 1, fixture.each, 1m)]));
            Execute(observer, "UPDATE dbo.CompanySettings SET BaseCurrency = 'USD' WHERE Id = 1;");
            Reject("03A-UOM-01 receipt cannot confirm against a PO in the prior currency", "PurchaseCurrencyMismatch", () =>
                fixture.orders.ConfirmReceipt(work, receipt.Id, receipt.Revision));
            Execute(observer, "UPDATE dbo.CompanySettings SET BaseCurrency = 'VND' WHERE Id = 1;");
            var confirmed = fixture.orders.ConfirmReceipt(work, receipt.Id, receipt.Revision);
            Execute(observer, "UPDATE dbo.CompanySettings SET BaseCurrency = 'USD' WHERE Id = 1;");
            var refused = Guid.NewGuid();
            Reject("03A-UOM-01 receipt cannot post in a different current currency", "InventoryCurrencyMismatch", () =>
                fixture.orders.PostReceipt(work, confirmed.Id, confirmed.Revision, refused));
            fixture.AssertAbsent(confirmed, refused, "03A-UOM-01 currency mismatch leaves exact confirmed receipt without an allocation");
        }
        Check("03A-UOM-01 before-history probe rolls back configuration and both business documents",
            Execute(observer, "SELECT COUNT(*) FROM dbo.PurchaseOrder;") is 0 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.PurchaseReceipt;") is 0 &&
            Execute(observer, "SELECT BaseCurrency FROM dbo.CompanySettings WHERE Id = 1;") is "VND");
    }

    private void VerifyOrderBaseUnitGuard(IUnitOfWork work, int product)
    {
        var services = new ServiceCollection();
        services.AddTypeSource([typeof(ProductRow).Assembly, typeof(SaveRequest<>).Assembly]);
        services.AddServiceHandlers();
        using var provider = services.BuildServiceProvider();
        provider.AddBaseTexts();
        var previous = RowFieldsProvider.SetLocalFrom(provider);
        try
        {
            var principal = Principal(user);
            var master = new MasterContext(provider.GetRequiredService<IBehaviorProvider>(),
                provider.GetRequiredService<ITwoLevelCache>(), provider.GetRequiredService<ITextLocalizer>(), principal,
                new InventoryFixtureContext(principal, MasterDataPermissionKeys.Manage).Permissions);
            Reject("03A-UOM-01 confirmed PO protects the product base unit before any receipt exists", "InventoryBaseUnitLocked", () =>
                new ProductSaveHandler(master).UpdateAsync(work, new() { EntityId = product, Entity = new() { BaseUnitMeasureId = alternate } })
                    .GetAwaiter().GetResult());
        }
        finally
        {
            RowFieldsProvider.SetLocal(previous);
        }
    }

    internal static void Run(string connectionString)
    {
        using var fixture = new PurchaseWorkflowContracts(connectionString);
        fixture.VerifyCumulativeTaxAndReversal();
        fixture.VerifyFrozenUnitsAndPrecision();
        fixture.VerifyMultipleLinesAndBounds();
        fixture.VerifyShortCloseAndCancel();
        fixture.VerifyConcurrentReceipts();
        fixture.VerifyLifecycleRaces();
        fixture.VerifyRollback();
        fixture.VerifyWarehouseAuthorization();
        fixture.VerifyDependentGuards();
        fixture.SeedRestart();
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = @User;", ("@User", RestartUser))!;
        var facts = observer.Query<RestartFacts>("""
            SELECT doc.Id, doc.Revision, p.State AS OrderState, operation.BusinessDate,
                CONVERT(varchar(33), operation.PostedAtUtc, 126) AS PostedAtUtc
            FROM dbo.InventoryDocument AS doc
            JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = doc.Id
            JOIN dbo.PurchaseOrder AS p ON p.Id = receipt.PurchaseOrderId
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = doc.PostedOperationId
            WHERE doc.PostedOperationId = @RestartPost AND doc.ReversalOperationId = @RestartReverse;
            """, new { RestartPost, RestartReverse }).Single();
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        var service = new PurchaseOrders(FullContext(user));
        var post = service.PostReceipt(work, facts.Id, facts.Revision - 2, RestartPost);
        var reverse = service.ReverseReceipt(work, facts.Id, facts.Revision - 1, RestartReverse, Reason);
        Check("03A-REC-01 new process replays exact Post after Reversed and PO Cancelled",
            facts.OrderState == (byte)PurchaseOrderState.Cancelled && post.Replayed && post.OperationId == RestartPost &&
            post.State == InventoryDocumentState.Posted && post.Revision == facts.Revision - 1 &&
            post.Amounts.Single() == new PurchaseReceiptAmount(1, 33.333333m));
        Check("03A-REC-01 new process replays exact reversal of the original operation",
            reverse.Replayed && reverse.OperationId == RestartReverse && reverse.State == InventoryDocumentState.Reversed &&
            reverse.Revision == facts.Revision);
        work.Commit();
        Check("03A-REC-01 replay preserves posting timestamps and signed movements", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryOperation AS operation
            JOIN dbo.InventoryLedger AS original ON original.OperationId = operation.OperationId
            JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = original.Id
            WHERE operation.OperationId = @Post AND compensation.OperationId = @Reverse
              AND operation.BusinessDate = @BusinessDate AND CONVERT(varchar(33), operation.PostedAtUtc, 126) = @PostedAtUtc
              AND original.QuantityDelta = 1 AND original.ValueDelta = 33.333333
              AND compensation.QuantityDelta = -1 AND compensation.ValueDelta = -33.333333;
            """, ("@Post", RestartPost), ("@Reverse", RestartReverse), ("@BusinessDate", facts.BusinessDate),
            ("@PostedAtUtc", facts.PostedAtUtc)) is 1);
    }

    private void VerifyCumulativeTaxAndReversal()
    {
        var product = AddProduct("CUMULATIVE", 3m);
        var draft = Order([new(1, product, carton, 1m, 100m)], tax);
        var saved = Commit(work => orders.Save(work, null, null, draft));
        Check("03A-STATE-01 saved PO starts Draft with revision one and a persisted number",
            saved is { State: PurchaseOrderState.Draft, Revision: 1 } && Execute(observer,
                "SELECT 1 FROM dbo.PurchaseOrder WHERE Id = @Id AND Number LIKE 'PO-%';", ("@Id", saved.Id)) is 1);
        var edited = Commit(work => orders.Save(work, saved.Id, saved.Revision, draft));
        RejectBusiness("03A-STATE-01 stale order update", () => Commit(work => orders.Save(work, saved.Id, saved.Revision, draft)));
        RejectBusiness("03A-STATE-01 receipt cannot be saved against a Draft order", () => SaveReceipt(saved.Id, [new(1, 1, each, 1m)]));
        var order = Commit(work => orders.Confirm(work, saved.Id, edited.Revision));
        RejectBusiness("03A-STATE-01 confirmed order inputs are frozen", () => Commit(work => orders.Save(work, order.Id, order.Revision, draft)));
        Check("03A-TAX-01 confirmation stores tax-exclusive subtotal 100, tax 10 and total 110", Execute(observer, """
            SELECT 1 FROM dbo.PurchaseOrder AS p JOIN dbo.PurchaseOrderLine AS l ON l.PurchaseOrderId = p.Id
            WHERE p.Id = @Id AND p.ConfirmedCurrency = 'VND' AND p.TaxRate = 10 AND p.Subtotal = 100
                AND p.TaxAmount = 10 AND p.Total = 110 AND l.LineAmount = 100
                AND l.Quantity = 1 AND l.SnapshotFactor = 3 AND l.SnapshotBaseQuantity = 3;
            """, ("@Id", order.Id)) is 1);
        Execute(observer, "UPDATE dbo.Tax SET Percentage = 19 WHERE Id = @Tax;", ("@Tax", tax));

        var firstDraft = SaveReceipt(order.Id, [new(1, 1, each, 1m)]);
        var receiptUpdated = Commit(work => orders.SaveReceipt(work, firstDraft.Id, firstDraft.Revision,
            Receipt(order.Id, [new(1, 1, each, 1m)])));
        RejectBusiness("03A-STATE-01 receipt stale edit is rejected", () => Commit(work => orders.SaveReceipt(work, firstDraft.Id,
            firstDraft.Revision, Receipt(order.Id, [new(1, 1, each, 1m)]))));
        RejectBusiness("03A-STATE-01 receipt Post before Confirm is rejected", () => Post(receiptUpdated));
        var confirmed = Commit(work => orders.ConfirmReceipt(work, receiptUpdated.Id, receiptUpdated.Revision));
        var second = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var third = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var excess = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        RejectBusiness("03A-STATE-01 receipt Confirm rejects the stale revision", () => Commit(work =>
            orders.ConfirmReceipt(work, confirmed.Id, receiptUpdated.Revision)));
        var a = Post(confirmed);
        AssertGross(a, 1, 1m, 33.333333m, 33.333333m, "03A-ALLOC-01 first receipt");
        AssertEffective(order.Id, 1m, 33.333333m, "03A-ALLOC-01 first cumulative amount");
        var b = Post(second);
        AssertGross(b, 1, 1m, 33.333334m, 33.333334m, "03A-ALLOC-01 second receipt");
        AssertEffective(order.Id, 2m, 66.666667m, "03A-ALLOC-01 second cumulative amount");
        var c = Post(third);
        AssertGross(c, 1, 1m, 33.333333m, 33.333333m, "03A-ALLOC-01 third receipt");
        AssertEffective(order.Id, 3m, 100m, "03A-ALLOC-01 full fulfillment reconciles to the frozen line total");
        AssertBalance(product, 3m, 100m, "03A-ALLOC-01 full receipt stock valuation excludes tax");
        Check("03A-TAX-01 subsequent tax editing does not modify the confirmed PO rate or totals", Execute(observer, """
            SELECT 1 FROM dbo.PurchaseOrder AS p JOIN dbo.Tax AS t ON t.Id = p.TaxId
            WHERE p.Id = @Id AND p.TaxRate = 10 AND t.Percentage = 19 AND p.TaxAmount = 10 AND p.Total = 110;
            """, ("@Id", order.Id)) is 1);
        Execute(observer, "UPDATE dbo.Tax SET Percentage = 10 WHERE Id = @Tax;", ("@Tax", tax));
        var overflow = Guid.NewGuid();
        RejectBusiness("03A-STATE-01 overreceipt", () => Post(excess, overflow));
        AssertAbsent(excess, overflow, "03A-STATE-01 overreceipt rollback");
        Commit(work => orders.CancelReceipt(work, excess.Id, excess.Revision));

        Reject("03A-REV-01 first receipt cannot reverse behind two effective receipts", "PurchaseReceiptReversalOrder", () => Reverse(a));
        Reject("03A-REV-01 second receipt cannot reverse behind the effective third receipt", "PurchaseReceiptReversalOrder", () => Reverse(b));
        AssertEffective(order.Id, 3m, 100m, "03A-REV-01 rejected reversals preserve full fulfillment");
        var reverseId = Guid.NewGuid();
        var reversed = Reverse(c, reverseId);
        AssertCompensation(c, reversed, -1m, -33.333333m, "03A-REV-01 third receipt compensation");
        AssertEffective(order.Id, 2m, 66.666667m, "03A-REV-01 reverse restores effective prefix");
        AssertCompensation(b, Reverse(b), -1m, -33.333334m, "03A-REV-01 second receipt compensation");
        AssertEffective(order.Id, 1m, 33.333333m, "03A-REV-01 reverse restores first prefix");
        var replacement = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
        AssertGross(replacement, 1, 1m, 33.333334m, 33.333334m, "03A-REV-01 reallocation after reversal");
        var last = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
        AssertGross(last, 1, 1m, 33.333333m, 33.333333m, "03A-REV-01 final reallocation after reversal");
        var replay = Post(third, c.OperationId);
        Check("03A-IDEMP-01 exact Post retry after Reverse preserves original acquisition and revision",
            replay.Replayed && replay.OperationId == c.OperationId && replay.State == c.State && replay.Revision == c.Revision &&
            replay.Amounts.SequenceEqual(c.Amounts));
        var replayReverse = Reverse(c, reverseId, $" {Reason} ");
        Check("03A-IDEMP-01 exact normalized-Reason Reverse retry returns the original receipt",
            replayReverse.Replayed && replayReverse.OperationId == reversed.OperationId && replayReverse.Revision == reversed.Revision);
        RejectBusiness("03A-IDEMP-01 conflicting revision after reversal", () => Post(third with { Revision = c.Revision }, c.OperationId));
        RejectBusiness("03A-IDEMP-01 conflicting operation after reversal", () => Post(third));
        RejectBusiness("03A-IDEMP-01 conflicting reversal reason", () => Reverse(c, reverseId, "Other reason"));
        RejectBusiness("03A-IDEMP-01 conflicting reversal operation", () => Reverse(c));
        AssertEffective(order.Id, 3m, 100m, "03A-IDEMP-01 exact and conflicting retries preserve fulfillment");
    }

    private void VerifyFrozenUnitsAndPrecision()
    {
        var product = AddProduct("UOM", 6m);
        SetConversion(product, alternate, 2m);
        var order = ConfirmOrder([new(1, product, carton, 2m, 10m)]);
        var receipt = ConfirmReceipt(order.Id, [new(1, 1, alternate, 6m)]);
        Execute(observer, """
            UPDATE dbo.ProductUnitConversion SET Factor = 7 WHERE ProductId = @Product AND UnitMeasureId = @Case;
            DELETE dbo.ProductUnitConversion WHERE ProductId = @Product AND UnitMeasureId = @Alternate;
            """, ("@Product", product), ("@Case", carton), ("@Alternate", alternate));
        var posted = Post(receipt);
        AssertGross(posted, 1, 12m, 20m, 1.666667m, "03A-ALLOC-02 uses amount 20 although rounded base cost yields 20.000004");
        Check("03A-UOM-01 persisted PO and receipt retain distinct frozen conversions", Execute(observer, """
            SELECT 1 FROM dbo.PurchaseOrderLine AS p
            JOIN dbo.PurchaseReceiptLine AS link ON link.PurchaseOrderId = p.PurchaseOrderId AND link.PurchaseOrderLineId = p.LineId
            JOIN dbo.InventoryDocumentLine AS g ON g.DocumentId = link.DocumentId AND g.LineId = link.LineId
            WHERE p.PurchaseOrderId = @OrderId AND g.DocumentId = @ReceiptId AND p.UnitMeasureId = @Case AND p.SnapshotFactor = 6
              AND g.UnitMeasureId = @Other AND g.Quantity = 6 AND g.SnapshotFactor = 2 AND g.SnapshotBaseQuantity = 12;
            """, ("@OrderId", order.Id), ("@ReceiptId", receipt.Id), ("@Case", carton), ("@Other", alternate)) is 1);
        AssertBalance(product, 12m, 20m, "03A-UOM-01 persisted balance reflects frozen source quantity");

        var tiny = AddProduct("MIDPOINT");
        var tinyOrder = ConfirmOrder([new(1, tiny, each, 1m, 0.000001m)]);
        var zero = Post(ConfirmReceipt(tinyOrder.Id, [new(1, 1, each, 0.5m)]));
        AssertGross(zero, 1, 0.5m, 0m, 0m, "03A-ALLOC-03 even midpoint rounds down to explicit zero");
        var quantum = Post(ConfirmReceipt(tinyOrder.Id, [new(1, 1, each, 0.5m)]));
        AssertGross(quantum, 1, 0.5m, 0.000001m, 0.000002m, "03A-ALLOC-03 remainder goes to second effective receipt");
        var odd = AddProduct("ODD-MIDPOINT");
        var oddOrder = ConfirmOrder([new(1, odd, each, 0.5m, 0.000003m)]);
        AssertGross(Post(ConfirmReceipt(oddOrder.Id, [new(1, 1, each, 0.5m)])), 1, 0.5m, 0.000002m, 0.000004m,
            "03A-ALLOC-03 odd midpoint rounds up to even");
    }

    private void VerifyMultipleLinesAndBounds()
    {
        var first = AddProduct("MULTI-A");
        var second = AddProduct("MULTI-B");
        var order = ConfirmOrder([new(10, first, each, 1m, 0.000003m), new(20, second, each, 1m, 0.000003m)], tax);
        Check("03A-TAX-01 calculate tax once from the rounded-line subtotal", Execute(observer, """
            SELECT 1 FROM dbo.PurchaseOrder WHERE Id = @OrderId AND Subtotal = 0.000006 AND TaxAmount = 0.000001 AND Total = 0.000007;
            """, ("@OrderId", order.Id)) is 1);
        RejectBusiness("03A-ALLOC-04 duplicate source line in one receipt", () => SaveReceipt(order.Id,
            [new(1, 10, each, 0.5m), new(2, 10, each, 0.5m)]));
        var accepted = Post(ConfirmReceipt(order.Id, [new(2, 20, each, 1m), new(1, 10, each, 0.5m)]));
        AssertGross(accepted, 1, 0.5m, 0.000002m, 0.000004m, "03A-ALLOC-04 first linked line");
        AssertGross(accepted, 2, 1m, 0.000003m, 0.000003m, "03A-ALLOC-04 second linked line");
        var invalid = ConfirmReceipt(order.Id, [new(1, 10, each, 0.25m), new(2, 20, each, 0.25m)]);
        var op = Guid.NewGuid();
        RejectBusiness("03A-ALLOC-04 invalid second line rolls back entire operation", () => Post(invalid, op));
        AssertAbsent(invalid, op, "03A-ALLOC-04 invalid second line");
        var later = Post(ConfirmReceipt(order.Id, [new(1, 10, each, 0.5m)]));
        AssertGross(later, 1, 0.5m, 0.000001m, 0.000002m, "03A-ALLOC-04 later receipt uses remaining line amount");
        RejectBusiness("03A-REV-02 a later receipt on either source line blocks the whole multi-line reversal", () => Reverse(accepted));
        AssertBalance(second, 1m, 0.000003m, "03A-REV-02 untouched line after whole-receipt rejection");

        var bounds = AddProduct("BOUNDS");
        RejectBusiness("03A-ALLOC-03 required input price", () => ConfirmOrder([new(1, bounds, each, 1m, null)]));
        RejectBusiness("03A-ALLOC-03 line extension overflows decimal(28,6)", () => ConfirmOrder([new(1, bounds, each, LargestQuantity, LargestQuantity)]));
        RejectBusiness("03A-ALLOC-03 sub-scale price", () => ConfirmOrder([new(1, bounds, each, 1m, 0.0000001m)]));
        var free = ConfirmOrder([new(1, bounds, each, LargestQuantity, 0m)]);
        AssertGross(Post(ConfirmReceipt(free.Id, [new(1, 1, each, LargestQuantity)])), 1, LargestQuantity, 0m, 0m,
            "03A-ALLOC-03 largest exact quantity and explicit zero price");

        var wide = AddProduct("WIDE-RATIO", 1000000000m);
        var wideOrder = ConfirmOrder([new(1, wide, carton, 5000m, LargestQuantity)]);
        AssertGross(Post(ConfirmReceipt(wideOrder.Id, [new(1, 1, each, 4000000000000m)])),
            1, 4000000000000m, 39999999999999999.996m, 10000m, "03A-ALLOC-03 exact cumulative numerator beyond 38 digits");
        AssertGross(Post(ConfirmReceipt(wideOrder.Id, [new(1, 1, each, 1000000000000m)])),
            1, 1000000000000m, 9999999999999999.999m, 10000m, "03A-ALLOC-03 exact residual at wide amount bounds");
    }

    private void VerifyShortCloseAndCancel()
    {
        var product = AddProduct("SHORT", 3m);
        var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
        var first = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
        var second = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
        var pending = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        RejectBusiness("03A-STATE-01 close requires resolving Confirmed receipts", () => Commit(work => orders.Close(work, order.Id, CurrentOrderRevision(order.Id))));
        Commit(work => orders.CancelReceipt(work, pending.Id, pending.Revision));
        RejectBusiness("03A-STATE-01 cannot cancel a PO with effective receipts", () => Commit(work => orders.Cancel(work, order.Id, CurrentOrderRevision(order.Id))));
        var movementCount = Count("dbo.InventoryLedger");
        var operationCount = Count("dbo.InventoryOperation");
        var adjustmentCount = Count("dbo.InventoryValueAdjustment");
        var closed = Commit(work => orders.Close(work, order.Id, CurrentOrderRevision(order.Id)));
        Check("03A-CLOSE-01 closes short without a new operation, ledger movement or valuation adjustment",
            closed.State == PurchaseOrderState.Closed && Count("dbo.InventoryOperation") == operationCount &&
            Count("dbo.InventoryLedger") == movementCount && Count("dbo.InventoryValueAdjustment") == adjustmentCount);
        AssertEffective(order.Id, 2m, 66.666667m, "03A-CLOSE-01 close preserves previously allocated amounts");
        Check("03A-CLOSE-01 original line records remaining commercial obligation of 1 unit and 33.333333", Execute(observer, """
            SELECT 1 FROM dbo.PurchaseOrderLine AS ord
            CROSS APPLY (
                SELECT SUM(l.SnapshotBaseQuantity) AS BaseQuantity, SUM(a.Amount) AS Amount
                FROM dbo.PurchaseReceiptLine AS receiptLine
                JOIN dbo.InventoryDocument AS d ON d.Id = receiptLine.DocumentId AND d.State = 3
                JOIN dbo.InventoryDocumentLine AS l ON l.DocumentId = receiptLine.DocumentId AND l.LineId = receiptLine.LineId
                JOIN dbo.InventoryDocumentReceiptAmount AS a ON a.DocumentId = l.DocumentId AND a.LineId = l.LineId
                WHERE receiptLine.PurchaseOrderId = ord.PurchaseOrderId AND receiptLine.PurchaseOrderLineId = ord.LineId
            ) AS effective
            WHERE ord.PurchaseOrderId = @OrderId AND ord.SnapshotBaseQuantity - effective.BaseQuantity = 1
                AND ord.LineAmount - effective.Amount = 33.333333;
            """, ("@OrderId", order.Id)) is 1);
        AssertBalance(product, 2m, 66.666667m, "03A-CLOSE-01 short close does not alter stock");
        RejectBusiness("03A-STATE-01 closed order cannot accept new receipts", () => SaveReceipt(order.Id, [new(1, 1, each, 1m)]));
        RejectBusiness("03A-STATE-01 closed order cannot reverse latest receipt", () => Reverse(second));
        Check("03A-IDEMP-01 closed order permits authorized exact Post replay", Commit(work =>
            orders.PostReceipt(work, first.Id, first.Revision - 1, first.OperationId!.Value)).Replayed);

        var empty = ConfirmOrder([new(1, product, each, 1m, 3m)]);
        var draft = SaveReceipt(empty.Id, [new(1, 1, each, 1m)]);
        RejectBusiness("03A-STATE-01 cancel requires resolving Draft receipts", () => Commit(work =>
            orders.Cancel(work, empty.Id, CurrentOrderRevision(empty.Id))));
        Commit(work => orders.CancelReceipt(work, draft.Id, draft.Revision));
        Check("03A-STATE-01 zero-effective PO cancels once pending receipt is cancelled", Commit(work =>
            orders.Cancel(work, empty.Id, CurrentOrderRevision(empty.Id))).State == PurchaseOrderState.Cancelled);
    }

    private void VerifyConcurrentReceipts()
    {
        var product = AddProduct("PARALLEL", 3m);
        var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
        var first = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var second = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var firstOp = Guid.NewGuid();
        var secondOp = Guid.NewGuid();
        PurchaseReceiptResult? firstPost = null;
        PurchaseReceiptResult? secondPost = null;
        var error = Race("03A-CONC-01 sequential allocations under simultaneous SQL commands", work =>
            firstPost = orders.PostReceipt(work, first.Id, first.Revision, firstOp), work =>
            secondPost = orders.PostReceipt(work, second.Id, second.Revision, secondOp));
        Check("03A-CONC-01 both concurrent one-each posts commit", error is null && firstPost is not null && secondPost is not null);
        AssertGross(firstPost!, 1, 1m, 33.333333m, 33.333333m, "03A-CONC-01 durable first amount");
        AssertGross(secondPost!, 1, 1m, 33.333334m, 33.333334m, "03A-CONC-01 durable second amount");
        AssertEffective(order.Id, 2m, 66.666667m, "03A-CONC-01 exact aggregate after concurrent receipts");
        Check("03A-CONC-01 ledger order survives independent read", Execute(observer, """
            SELECT 1 FROM dbo.InventoryLedger AS a CROSS JOIN dbo.InventoryLedger AS b
            WHERE a.OperationId = @First AND b.OperationId = @Second AND a.Id < b.Id;
            """, ("@First", firstOp), ("@Second", secondOp)) is 1);

        var third = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var losing = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var losingOp = Guid.NewGuid();
        error = Race("03A-CONC-01 competing receipts for one remaining unit", work =>
            orders.PostReceipt(work, third.Id, third.Revision, Guid.NewGuid()), work =>
            orders.PostReceipt(work, losing.Id, losing.Revision, losingOp));
        Check("03A-CONC-01 second receipt is rejected on serialized remaining-quantity check", error is not null);
        AssertAbsent(losing, losingOp, "03A-CONC-01 competing overreceipt");
        AssertEffective(order.Id, 3m, 100m, "03A-CONC-01 concurrent overreceipt leaves only one effect");
    }

    private void VerifyLifecycleRaces()
    {
        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "REVERSE-ROLLBACK" : "REVERSE-COMMIT", 3m);
            var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
            var initial = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
            var second = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
            var reversal = Guid.NewGuid();
            PurchaseReceiptResult? posted = null;
            var error = Race($"03A-CONC-02 receipt waits for prior reversal (rollback={rollback})", work =>
                orders.ReverseReceipt(work, initial.Id, initial.Revision, reversal, Reason), work =>
                posted = orders.PostReceipt(work, second.Id, second.Revision, Guid.NewGuid()), rollback);
            Check("03A-CONC-02 receipt posts after reversal outcome is established", error is null && posted is not null);
            var amount = rollback ? 33.333334m : 33.333333m;
            AssertGross(posted!, 1, 1m, amount, amount, "03A-CONC-02 receipt allocates from the committed prefix only");
            Check("03A-CONC-02 reversal success matches the first transaction's outcome", OperationCount(reversal) == (rollback ? 0 : 1));
        }

        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "CLOSE-ROLLBACK" : "CLOSE-COMMIT", 3m);
            var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
            Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
            var second = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
            var secondOp = Guid.NewGuid();
            var error = Race($"03A-CONC-02 close waits for receipt outcome (rollback={rollback})", work =>
                orders.PostReceipt(work, second.Id, second.Revision, secondOp), work =>
                orders.Close(work, order.Id, CurrentOrderRevision(work.Connection, order.Id)), rollback);
            Check("03A-CONC-02 close succeeds only after pending receipt commits", (error is not null) == rollback &&
                Execute(observer, "SELECT CONVERT(int, State) FROM dbo.PurchaseOrder WHERE Id = @Id;", ("@Id", order.Id)) is int state &&
                state == (rollback ? (int)PurchaseOrderState.Confirmed : (int)PurchaseOrderState.Closed));
            AssertEffective(order.Id, rollback ? 1m : 2m, rollback ? 33.333333m : 66.666667m,
                "03A-CONC-02 close race fulfillment follows transaction outcome");
            Check("03A-CONC-02 Post operation matches transaction outcome", OperationCount(secondOp) == (rollback ? 0 : 1));
            if (rollback)
                Commit(work => orders.CancelReceipt(work, second.Id, second.Revision));
        }

        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "CANCEL-ROLLBACK" : "CANCEL-COMMIT");
            var order = ConfirmOrder([new(1, product, each, 1m, 5m)]);
            var pending = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
            var competing = Guid.NewGuid();
            var error = Race($"03A-CONC-02 receipt Post waits for Cancel outcome (rollback={rollback})", work =>
            {
                orders.CancelReceipt(work, pending.Id, pending.Revision);
                orders.Cancel(work, order.Id, CurrentOrderRevision(work.Connection, order.Id));
            }, work => orders.PostReceipt(work, pending.Id, pending.Revision, competing), rollback);
            Check("03A-CONC-02 concurrent Post can proceed only when order Cancel rolls back",
                error == (rollback ? null : "InventoryDocumentRevisionConflict") && OperationCount(competing) == (rollback ? 1 : 0));
            AssertEffective(order.Id, rollback ? 1m : 0m, rollback ? 5m : 0m,
                "03A-CONC-02 cancel race fulfillment follows transaction outcome");
        }

        foreach (var rollback in new[] { false, true })
        {
            var product = AddProduct(rollback ? "TERMINAL-ROLLBACK" : "TERMINAL-COMMIT");
            var order = ConfirmOrder([new(1, product, each, 1m, 5m)]);
            var posted = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
            var competing = Guid.NewGuid();
            var error = Race($"03A-CONC-02 Reverse waits for Close outcome (rollback={rollback})", work =>
                orders.Close(work, order.Id, CurrentOrderRevision(work.Connection, order.Id)), work =>
                orders.ReverseReceipt(work, posted.Id, posted.Revision, competing, Reason), rollback);
            Check("03A-CONC-02 concurrent reversal can proceed only when Close rolls back",
                error == (rollback ? null : "PurchaseOrderTransitionInvalid") && OperationCount(competing) == (rollback ? 1 : 0));
            AssertEffective(order.Id, rollback ? 0m : 1m, rollback ? 0m : 5m,
                "03A-CONC-02 close-reverse race preserves fulfillment of the winning command");
        }
    }

    private void VerifyRollback()
    {
        var product = AddProduct("ROLLBACK", 3m);
        var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
        var confirmed = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var op = Guid.NewGuid();
        using (var writer = OpenConnection(connectionString))
        using (var work = BusinessUnitOfWork.Begin(writer))
        {
            var tentative = orders.PostReceipt(work, confirmed.Id, confirmed.Revision, op);
            Check("03A-TXN-01 both acquisition and stock projection are staged in the active unit of work", tentative.Amounts.Single().Amount == 33.333333m &&
                Execute(writer, "SELECT COUNT(*) FROM dbo.InventoryDocumentReceiptAmount WHERE DocumentId = @Id;", ("@Id", confirmed.Id)) is 1 &&
                Execute(writer, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Op;", ("@Op", op)) is 1 &&
                Balance(writer, warehouse, product, each) == 1m);
            RejectSql("03A-TXN-01 injected error after all writes", 51094, () => Execute(writer,
                "THROW 51094, 'Injected failure after purchase posting', 1;"));
        }
        AssertAbsent(confirmed, op, "03A-TXN-01 rollback after all writes");
        Check("03A-TXN-01 independent reader finds no stock projection", Balance(observer, warehouse, product, each) is null);

        foreach (var (table, predicate) in new[]
        {
            ("InventoryOperation", $"OperationId <> '{op:D}'"),
            ("InventoryDocument", $"PostedOperationId <> '{op:D}'")
        })
        {
            Execute(observer, $"ALTER TABLE dbo.{table} ADD CONSTRAINT CK_03A_ReceiptFault CHECK ({predicate});");
            try
            {
                using var writer = OpenConnection(connectionString);
                Execute(writer, "SET XACT_ABORT OFF;");
                using var work = BusinessUnitOfWork.Begin(writer);
                RejectSql($"03A-TXN-01 injected SQL fault at {table}", 547, () =>
                    orders.PostReceipt(work, confirmed.Id, confirmed.Revision, op));
                Check($"03A-TXN-01 caller can still commit after {table} constraint rejection", Execute(writer, "SELECT CONVERT(int, XACT_STATE());") is 1);
                work.Commit();
            }
            finally
            {
                Execute(observer, $"ALTER TABLE dbo.{table} DROP CONSTRAINT CK_03A_ReceiptFault;");
            }
            AssertAbsent(confirmed, op, $"03A-TXN-01 no partial rows after {table} fault");
            Check($"03A-TXN-01 no stock projection after {table} fault", Balance(observer, warehouse, product, each) is null);
        }
        AssertGross(Post(confirmed, op), 1, 1m, 33.333333m, 33.333333m, "03A-TXN-01 same identity retries as a new posting after rollback");
    }

    private void VerifyWarehouseAuthorization()
    {
        var product = AddProduct("SCOPE");
        var order = ConfirmOrder([new(1, product, each, 1m, 5m)]);
        var pending = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var limitedUser = CreateUser(observer, "whms-03a-other-warehouse");
        AddGrant(observer, limitedUser, otherWarehouse);
        var limited = new PurchaseOrders(FullContext(limitedUser));
        var viewOnly = new PurchaseOrders(new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.View));
        var op = Guid.NewGuid();
        RejectBusiness("03A-SEC-01 cross-warehouse scope denies Post", () => Commit(work => limited.PostReceipt(work, pending.Id, pending.Revision, op)));
        RejectBusiness("03A-SEC-01 View does not grant Post", () => Commit(work => viewOnly.PostReceipt(work, pending.Id, pending.Revision, op)));
        RejectBusiness("03A-SEC-01 warehouse scope denies creating a receipt from a hidden order", () => Commit(work => limited.SaveReceipt(work,
            null, null, Receipt(order.Id, [new(1, 1, each, 1m)]))));
        AssertAbsent(pending, op, "03A-SEC-01 rejected commands");
        var posted = Post(pending, op);
        RejectBusiness("03A-IDEMP-01 wrong warehouse denies a matching Post replay", () => Commit(work => limited.PostReceipt(work,
            pending.Id, pending.Revision, op)));
        RejectBusiness("03A-IDEMP-01 missing action permission denies exact replay", () => Commit(work => viewOnly.PostReceipt(work,
            pending.Id, pending.Revision, op)));
        var grantRace = Race("03A-SEC-01 grant revocation blocks authorized replay until the transaction commits", work =>
            Check("03A-SEC-01 previously authorized replay is visible to the writer", orders.PostReceipt(work, pending.Id, pending.Revision, op).Replayed),
            work => Execute(work.Connection, "DELETE dbo.UserWarehouseGrant WHERE UserId = @User AND WarehouseId = @Warehouse;",
                ("@User", user), ("@Warehouse", warehouse)));
        Check("03A-SEC-01 grant revocation commits after the authorized command", grantRace is null);
        RejectBusiness("03A-IDEMP-01 revoked scope denies exact retry in existing service context", () => Post(pending, op));
        RejectBusiness("03A-SEC-01 revoked scope denies Reverse", () => Reverse(posted));
        AddGrant(observer, user, warehouse);
        AssertEffective(order.Id, 1m, 5m, "03A-SEC-01 rejected requests preserve stock and fulfillment");
    }

    private void VerifyDependentGuards()
    {
        var product = AddProduct("LATEST");
        var order = ConfirmOrder([new(1, product, each, 1m, 7m)]);
        var posted = Post(ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]));
        Commit(work => new QuantityPosting(FullContext(user)).Post(work, new(Guid.NewGuid(), "PurchaseFixtureLater", 1,
            DocumentDate, [new(1, warehouse, product, each, 1m, AcquisitionUnitCost: 11m)])));
        Reject("03A-REV-02 later unrelated movement blocks reversal despite latest PO-line receipt", "InventoryReversalNotLatest", () => Reverse(posted));
        AssertEffective(order.Id, 1m, 7m, "03A-REV-02 rejected Q-10 reversal leaves effective acquisition");
        AssertBalance(product, 2m, 18m, "03A-REV-02 rejected Q-10 reversal leaves valuation");

        var stock = new QuantityPosting(FullContext(user));
        var dependent = AddProduct("DEPENDENT");
        Commit(work => stock.Post(work, new(Guid.NewGuid(), "PurchaseFixtureOpening", 1, DocumentDate,
            [new(1, warehouse, dependent, each, 2m, AcquisitionUnitCost: 4m)])));
        var documents = new InventoryDocuments(FullContext(user));
        var child = Commit(work => documents.Create(work, new("Issue", DocumentDate,
            [new(1, warehouse, dependent, each, 1m)], DependsOnDocumentId: posted.Id)));
        child = Commit(work => documents.Confirm(work, child.Id, child.Revision));
        Commit(work => documents.Post(work, child.Id, child.Revision, Guid.NewGuid()));
        Reject("03A-REV-02 posted dependent stock document blocks receipt reversal", "InventoryReversalHasDependents", () => Reverse(posted));

        var reserved = AddProduct("RESERVED");
        var reservedOrder = ConfirmOrder([new(1, reserved, each, 1m, 7m)]);
        var reservedReceipt = Post(ConfirmReceipt(reservedOrder.Id, [new(1, 1, each, 1m)]));
        Commit(work => new InventoryReservations(FullContext(user)).Confirm(work, 930001, [new(1, warehouse, reserved, each, 1m)]));
        Reject("03A-REV-02 receipt reversal cannot consume another order's reservation", "ReservedStockProtected", () => Reverse(reservedReceipt));
        Check("03A-REV-02 denied reversal preserves reservation and valued on-hand stock", Execute(observer, """
            SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId = @Warehouse AND ProductId = @Product
              AND OnHandQuantity = 1 AND ReservedQuantity = 1 AND InventoryValue = 7;
            """, ("@Warehouse", warehouse), ("@Product", reserved)) is 1);

        var deficit = AddProduct("DEFICIT");
        Commit(work => stock.Post(work, new(Guid.NewGuid(), "PurchaseFixtureOpening", 2, DocumentDate,
            [new(1, warehouse, deficit, each, 2m, AcquisitionUnitCost: 3m)])));
        Commit(work =>
        {
            new NegativeStockPolicy(FullContext(user)).Set(work, warehouse, deficit, true, "Purchase fixture deficit allowed");
            return stock.Post(work, new(Guid.NewGuid(), "NegativeAdjustment", 930001, DocumentDate,
                [new(1, warehouse, deficit, each, -3m)], NegativeAdjustmentReason: "Purchase fixture physical count"));
        });
        var coveringOrder = ConfirmOrder([new(1, deficit, each, 1m, 5m)]);
        var covering = Post(ConfirmReceipt(coveringOrder.Id, [new(1, 1, each, 1m)]));
        AssertGross(covering, 1, 1m, 5m, 5m, "03A-REV-02 gross acquisition amount before separate deficit settlement");
        Check("03A-REV-02 deficit settling adjustment remains separate from gross acquisition", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryValueAdjustment AS adjust
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjust.ReceiptLedgerId
            WHERE receipt.OperationId = @Operation AND adjust.ValueDelta = -2;
            """, ("@Operation", covering.OperationId)) is 1);
        AssertBalance(deficit, 0m, 0m, "03A-REV-02 deficit settlement reconciles net stock to zero");
        Reject("03A-REV-02 receipt reversal cannot recreate a previously settled deficit", "InventoryReversalWouldCreateDeficit", () => Reverse(covering));
        AssertEffective(coveringOrder.Id, 1m, 5m, "03A-REV-02 deficit protection leaves original allocation unchanged");
    }

    private void SeedRestart()
    {
        var product = AddProduct("RESTART", 3m);
        var order = ConfirmOrder([new(1, product, carton, 1m, 100m)]);
        var confirmed = ConfirmReceipt(order.Id, [new(1, 1, each, 1m)]);
        var posted = Post(confirmed, RestartPost);
        var reversed = Reverse(posted, RestartReverse);
        Commit(work => orders.Cancel(work, order.Id, CurrentOrderRevision(order.Id)));
        AssertCompensation(posted, reversed, -1m, -33.333333m, "03A-REC-01 committed response can be lost before the process restarts");
    }

    private PurchaseOrderDraft Order(IReadOnlyList<PurchaseOrderDraftLine> lines, int? taxId = null) =>
        new(warehouse, vendor, DocumentDate, taxId, lines);

    private PurchaseOrderResult ConfirmOrder(IReadOnlyList<PurchaseOrderDraftLine> lines, int? taxId = null) => Commit(work =>
    {
        var saved = orders.Save(work, null, null, Order(lines, taxId));
        return orders.Confirm(work, saved.Id, saved.Revision);
    });

    private static PurchaseReceiptDraft Receipt(long orderId, IReadOnlyList<PurchaseReceiptDraftLine> lines) => new(orderId, DocumentDate, lines);

    private PurchaseReceiptResult SaveReceipt(long orderId, IReadOnlyList<PurchaseReceiptDraftLine> lines) =>
        Commit(work => orders.SaveReceipt(work, null, null, Receipt(orderId, lines)));

    private PurchaseReceiptResult ConfirmReceipt(long orderId, IReadOnlyList<PurchaseReceiptDraftLine> lines) => Commit(work =>
    {
        var saved = orders.SaveReceipt(work, null, null, Receipt(orderId, lines));
        return orders.ConfirmReceipt(work, saved.Id, saved.Revision);
    });

    private PurchaseReceiptResult Post(PurchaseReceiptResult confirmed, Guid? operation = null) => Commit(work =>
        orders.PostReceipt(work, confirmed.Id, confirmed.Revision, operation ?? Guid.NewGuid()));

    private PurchaseReceiptResult Reverse(PurchaseReceiptResult posted, Guid? operation = null, string? reason = null) => Commit(work =>
        orders.ReverseReceipt(work, posted.Id, posted.Revision, operation ?? Guid.NewGuid(), reason ?? Reason));

    private T Commit<T>(Func<IUnitOfWork, T> action)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = action(work);
        work.Commit();
        return result;
    }

    private string? Race(string name, Action<IUnitOfWork> lead, Action<IUnitOfWork> trail, bool rollback = false)
    {
        using var writer = OpenConnection(connectionString);
        var writerId = (int)Execute(writer, "SELECT CONVERT(int, @@SPID);")!;
        var waiterId = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
        Task<string?>? contender = null;
        try
        {
            using var work = BusinessUnitOfWork.Begin(writer);
            lead(work);
            contender = Task.Run(() =>
            {
                using var other = OpenConnection(connectionString);
                waiterId.SetResult((int)Execute(other, "SELECT CONVERT(int, @@SPID);")!);
                using var waitingWork = BusinessUnitOfWork.Begin(other);
                try
                {
                    trail(waitingWork);
                    waitingWork.Commit();
                    return (string?)null;
                }
                catch (ValidationError error)
                {
                    return error.ErrorCode;
                }
            });
            var waiter = waiterId.Task.WaitAsync(TimeSpan.FromSeconds(5)).GetAwaiter().GetResult();
            var watch = Stopwatch.StartNew();
            var blocked = false;
            while (!contender.IsCompleted && watch.Elapsed < TimeSpan.FromSeconds(5))
            {
                blocked = Execute(observer, """
                    SELECT 1 FROM sys.dm_exec_requests WHERE session_id = @Waiter AND blocking_session_id = @Writer
                    AND wait_type LIKE 'LCK_M_%';
                    """, ("@Waiter", waiter), ("@Writer", writerId)) is 1;
                if (blocked)
                    break;
                Thread.Sleep(20);
            }
            Check($"{name}: SQL DMV observed blocking session {writerId} for {waiter}", blocked);
            if (!rollback)
                work.Commit();
        }
        finally
        {
            contender?.WaitAsync(TimeSpan.FromSeconds(15)).GetAwaiter().GetResult();
        }
        return contender!.GetAwaiter().GetResult();
    }

    private void AssertGross(PurchaseReceiptResult receipt, long line, decimal quantity, decimal amount, decimal unitCost, string message)
    {
        var row = observer.Query<LedgerFacts>("""
            SELECT l.QuantityDelta AS Quantity, l.ValueDelta AS Amount, l.UnitCost,
                a.Amount AS ReceiptAmount, op.SourceNamespace
            FROM dbo.InventoryLedger AS l
            JOIN dbo.InventoryOperation AS op ON op.OperationId = l.OperationId
            JOIN dbo.InventoryDocumentReceiptAmount AS a ON a.DocumentId = @Id AND a.LineId = l.LineId
            WHERE l.OperationId = @OperationId AND l.LineId = @Line AND op.DocumentId = @Id AND op.DocumentType = 'GoodsReceive';
            """, new { receipt.Id, receipt.OperationId, Line = line }).Single();
        Check(FormattableString.Invariant($"{message}: quantity {row.Quantity}, gross {row.Amount}, stored {row.ReceiptAmount}, unit {row.UnitCost}"),
            row == new LedgerFacts(quantity, amount, unitCost, amount, 1) &&
            receipt.Amounts.Single(x => x.LineId == line).Amount == amount);
    }

    private void AssertCompensation(PurchaseReceiptResult posted, PurchaseReceiptResult reversed, decimal quantity, decimal amount, string message) =>
        Check(message, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryLedger AS compensation
            JOIN dbo.InventoryLedger AS movement ON movement.Id = compensation.ReversesLedgerId
            JOIN dbo.InventoryOperation AS operation ON operation.OperationId = compensation.OperationId
            WHERE movement.OperationId = @Post AND compensation.OperationId = @Reverse AND operation.ReversesOperationId = @Post
              AND compensation.QuantityDelta = @Quantity AND compensation.ValueDelta = @Amount AND compensation.UnitCost = movement.UnitCost;
            """, ("@Post", posted.OperationId), ("@Reverse", reversed.OperationId), ("@Quantity", quantity), ("@Amount", amount)) is 1);

    private void AssertEffective(long orderId, decimal expectedQuantity, decimal expectedValue, string message)
    {
        var actual = observer.Query<Aggregate>("""
            SELECT COALESCE(SUM(l.SnapshotBaseQuantity), 0) AS Quantity, COALESCE(SUM(a.Amount), 0) AS Amount
            FROM dbo.PurchaseReceipt AS r
            JOIN dbo.InventoryDocument AS d ON d.Id = r.DocumentId AND d.State = 3
            JOIN dbo.InventoryDocumentLine AS l ON l.DocumentId = d.Id
            JOIN dbo.InventoryDocumentReceiptAmount AS a ON a.DocumentId = l.DocumentId AND a.LineId = l.LineId
            WHERE r.PurchaseOrderId = @OrderId;
            """, new { OrderId = orderId }).Single();
        Check(FormattableString.Invariant($"{message}: effective quantity {actual.Quantity} and value {actual.Amount}"),
            actual == new Aggregate(expectedQuantity, expectedValue));
    }

    private void AssertBalance(int product, decimal quantity, decimal value, string message) => Check(message, Execute(observer, """
        SELECT 1 FROM dbo.InventoryBalance WHERE WarehouseId = @Warehouse AND ProductId = @Product
        AND BaseUnitMeasureId = @Unit AND OnHandQuantity = @Quantity AND InventoryValue = @Value;
        """, ("@Warehouse", warehouse), ("@Product", product), ("@Unit", each), ("@Quantity", quantity), ("@Value", value)) is 1);

    private void AssertAbsent(PurchaseReceiptResult prior, Guid operationId, string label) => Check(label,
        OperationCount(operationId) == 0 && Execute(observer, """
            SELECT 1 FROM dbo.InventoryDocument WHERE Id = @Id AND State = 2 AND Revision = @Revision AND PostedOperationId IS NULL
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentReceiptAmount WHERE DocumentId = @Id);
            """, ("@Id", prior.Id), ("@Revision", prior.Revision)) is 1);

    private long CurrentOrderRevision(long id) => CurrentOrderRevision(observer, id);

    private static long CurrentOrderRevision(IDbConnection connection, long id) => (long)Execute(connection,
        "SELECT Revision FROM dbo.PurchaseOrder WHERE Id = @Id;", ("@Id", id))!;

    private int OperationCount(Guid id) => (int)Execute(observer,
        "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation;", ("@Operation", id))!;

    private int Count(string table) => (int)Execute(observer, $"SELECT COUNT(*) FROM {table};")!;

    private int InsertName(string table, string name) => (int)Execute(observer,
        $"INSERT dbo.{table} (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

    private int AddProduct(string tag, decimal? caseFactor = null)
    {
        var product = CreateProduct(observer, $"03A-{tag}", each, group);
        if (caseFactor is decimal factor)
            SetConversion(product, carton, factor);
        return product;
    }

    private void SetConversion(int product, int unit, decimal factor) => Execute(observer, """
        INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@Product, @Unit, @Factor);
        """, ("@Product", product), ("@Unit", unit), ("@Factor", factor));

    private static void RejectBusiness(string name, Action action)
    {
        try
        {
            action();
        }
        catch (ValidationError error)
        {
            Check($"{name}: {error.ErrorCode}", true);
            return;
        }
        Check(name + " must reject", false);
    }

    private static InventoryFixtureContext FullContext(int user) => new(Principal(user),
        WarehousePermissionKeys.View, WarehousePermissionKeys.Create, WarehousePermissionKeys.Update,
        WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post, WarehousePermissionKeys.Cancel,
        WarehousePermissionKeys.Close, WarehousePermissionKeys.Reverse, NegativeStockPolicy.ManagePermission,
        NegativeStockPolicy.DepletePermission);

    public void Dispose() => observer.Dispose();

    private sealed record LedgerFacts(decimal Quantity, decimal Amount, decimal UnitCost, decimal ReceiptAmount, byte SourceNamespace);
    private sealed record Aggregate(decimal Quantity, decimal Amount);
    private sealed record RestartFacts(long Id, long Revision, byte OrderState, DateTime BusinessDate, string PostedAtUtc);
    private sealed record MasterContext(IBehaviorProvider Behaviors, ITwoLevelCache Cache, ITextLocalizer Localizer,
        ClaimsPrincipal User, IPermissionService Permissions) : IRequestContext;
}
