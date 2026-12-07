using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using static InventoryFixture;

internal sealed class InventoryValuationContracts(
    string connectionString, IDbConnection observer, int first, int second, int unit, int group,
    QuantityPosting posting, InventoryValuationContracts.FixtureClock clock)
{
    private long documentId = 32000;
    private static readonly DateOnly SourceDate = new(2024, 2, 29);

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var first = CreateWarehouse(observer, "Valuation fixture warehouse A");
        var second = CreateWarehouse(observer, "Valuation fixture warehouse B");
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Valuation base unit');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Valuation fixture');")!;
        var user = CreateUser(observer, "valuation-fixture");
        AddGrant(observer, user, first);
        AddGrant(observer, user, second);
        var context = new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.Post, WarehousePermissionKeys.Confirm,
            NegativeStockPolicy.ManagePermission, NegativeStockPolicy.DepletePermission);
        var clock = new FixtureClock { Now = new DateTimeOffset(2026, 12, 7, 16, 59, 59, TimeSpan.Zero) };
        var fixture = new InventoryValuationContracts(connectionString, observer, first, second, unit, group,
            new QuantityPosting(context, clock), clock);

        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            new NegativeStockPolicy(context).Set(work, first, null, true, "Approved valuation fixture adjustment");
            work.Commit();
        }

        fixture.VerifyMovingAverageAndDates();
        fixture.VerifyDeficitSettlement();
        fixture.VerifyExactLimits();
        fixture.VerifyUnvaluedHistory();
        fixture.VerifyReturns(new InventoryReservations(context));
        fixture.VerifyIndependentTotals();
    }

    private void VerifyMovingAverageAndDates()
    {
        var product = Product("VAL-WAC");
        var earlier = Receipt(first, product, 10m, 10m);
        AssertOperationDate("02C-DATE posted just before Vietnam midnight", earlier, new(2026, 12, 7), clock.Now);
        clock.Now = clock.Now.AddSeconds(1);
        var later = Receipt(first, product, 10m, 14m);
        AssertOperationDate("02C-DATE posted at Vietnam midnight", later, new(2026, 12, 8), clock.Now);
        Check("02C-DATE old source document date is independent from timezone-derived posting date",
            earlier.DocumentDate == SourceDate && later.DocumentDate == SourceDate);
        AssertBalance("02C-VAL warehouse A blends two acquisitions", first, product, 20m, 240m);
        Check("02C-VAL positive valuation retains the exact quantity and value basis",
            Equals(Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse AND ProductId = @product
                    AND BasisQuantity = 20 AND BasisValue = 240;
                """, ("@warehouse", first), ("@product", product)), 1));
        Receipt(second, product, 3m, 99m);
        var issue = Issue(first, product, 5m);
        AssertLedger("02C-VAL issue uses warehouse A weighted average", issue, 12m, -60m, null);
        Check("02C-VAL issue records the prior exact basis",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @id
                    AND PriorBasisQuantity = 20 AND PriorBasisValue = 240;
                """, ("@id", issue.OperationId)) is 1);
        AssertBalance("02C-VAL original warehouse has valued remainder", first, product, 15m, 180m);
        AssertBalance("02C-VAL second warehouse retains its own cost", second, product, 3m, 297m);

        clock.Now = clock.Now.AddDays(2);
        Check("02C-DATE replay on another business day keeps its original valuation", Commit(later).Replayed);
        AssertOperationDate("02C-DATE replay preserves the stored UTC time and business date", later,
            new(2026, 12, 8), new(2026, 12, 7, 17, 0, 0, TimeSpan.Zero));
        RejectPost("02C-IDEMP changed acquisition cost conflicts even with the same quantity", "InventoryReplayConflict",
            later with { Movements = [later.Movements[0] with { AcquisitionUnitCost = 15m }] }, expectExisting: true);
        AssertBalance("02C-IDEMP replay adds no second acquisition", first, product, 15m, 180m);
    }

    private void VerifyDeficitSettlement()
    {
        var item = Product("VAL-DEFICIT");
        Receipt(first, item, 10m, 10m);
        var firstIssue = Deficit(item, 12m);
        var secondIssue = Deficit(item, 3m);
        var firstId = LedgerId(firstIssue);
        var secondId = LedgerId(secondIssue);
        AssertLedger("02C-DEF first issue crosses zero at its retained basis", firstIssue, 10m, -120m, null);
        AssertLedger("02C-DEF subsequent negative issue uses retained positive basis", secondIssue, 10m, -30m, null);
        AssertDeficit("02C-DEF first deficit lot", firstId, 2m, 20m, 2m, 20m);
        AssertDeficit("02C-DEF second deficit lot", secondId, 3m, 30m, 3m, 30m);
        AssertBalance("02C-DEF deficit valuation uses provisional stock basis", first, item, -5m, -50m);

        var partial = Request("GoodsReceive", first, item, 3m, acquisition: 14m);
        using (var work = BusinessUnitOfWork.Begin(observer))
            Check("02C-TXN partial cover stages valuation in the caller's transaction", !posting.Post(work, partial).Replayed);
        CheckAbsent(observer, partial, "02C-TXN rollback of partial cover");
        AssertDeficit("02C-TXN rollback restores the first deficit lot", firstId, 2m, 20m, 2m, 20m);
        AssertDeficit("02C-TXN rollback restores the second deficit lot", secondId, 3m, 30m, 3m, 30m);
        AssertBalance("02C-TXN rollback restores deficit balance and value", first, item, -5m, -50m);

        Check("02C-DEF same receipt retries as a new operation after rollback", !Commit(partial).Replayed);
        var partialId = LedgerId(partial);
        AssertLedger("02C-DEF partial receipt keeps its acquisition valuation in the ledger", partial, 14m, 42m, 14m);
        AssertAdjustment("02C-DEF FIFO covers the older issue in full", partialId, firstId, 2m, 20m, 28m, -8m);
        AssertAdjustment("02C-DEF FIFO covers only one unit of the newer issue", partialId, secondId, 1m, 10m, 14m, -4m);
        AssertDeficit("02C-DEF older lot has no residual", firstId, 2m, 20m, 0m, 0m);
        AssertDeficit("02C-DEF newer lot retains exact provisional remainder", secondId, 3m, 30m, 2m, 20m);
        AssertBalance("02C-DEF partial cover leaves only open provisional value", first, item, -2m, -20m);
        Check("02C-IDEMP repeated partial cover preserves one settlement per issue", Commit(partial).Replayed &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryValueAdjustment WHERE ReceiptLedgerId = @id;", ("@id", partialId)) is 2);

        var crossing = Request("GoodsReceive", first, item, 4m, acquisition: 16m);
        Execute(observer, """
            ALTER TABLE dbo.InventoryValueAdjustment ADD CONSTRAINT CK_ValuationFixtureFault CHECK (ReceiptValue <> 32);
            """);
        try
        {
            using var writer = OpenConnection(connectionString);
            Execute(writer, "SET XACT_ABORT OFF;");
            using var work = BusinessUnitOfWork.Begin(writer);
            RejectSql("02C-TXN forced failure while persisting deficit settlement", 547, () => posting.Post(work, crossing));
            Check("02C-TXN caller can commit after the valuation failure",
                Execute(writer, "SELECT CAST(XACT_STATE() AS int);") is 1);
            work.Commit();
        }
        finally
        {
            Execute(observer, "ALTER TABLE dbo.InventoryValueAdjustment DROP CONSTRAINT CK_ValuationFixtureFault;");
        }
        CheckAbsent(observer, crossing, "02C-TXN failed settlement rolled back its ledger and operation");
        AssertDeficit("02C-TXN failed settlement keeps pending deficit lot", secondId, 3m, 30m, 2m, 20m);
        AssertBalance("02C-TXN failed settlement keeps deficit balance", first, item, -2m, -20m);

        Check("02C-DEF crossing receipt posts once after recovery", !Commit(crossing).Replayed);
        var crossingId = LedgerId(crossing);
        AssertLedger("02C-DEF crossing receipt records full acquisition amount", crossing, 16m, 64m, 16m);
        AssertAdjustment("02C-DEF crossing receipt settles only uncovered quantity", crossingId, secondId, 2m, 20m, 32m, -12m);
        AssertDeficit("02C-DEF last deficit lot settles without residue", secondId, 3m, 30m, 0m, 0m);
        AssertBalance("02C-DEF only uncovered incoming stock remains at acquisition cost", first, item, 2m, 32m);
        Issue(first, item, 2m);
        AssertBalance("02C-VAL depletion leaves no residual inventory value", first, item, 0m, 0m);

        var free = Product("VAL-ZERO-BASIS");
        RejectPost("02C-DEF missing historical basis rejects a new deficit", "InventoryProvisionalCostUnavailable",
            Request("NegativeAdjustment", first, free, -1m, reason: "Missing basis fixture"));
        Check("02C-DEF missing historical basis leaves no projection", Balance(observer, first, free, unit) is null);
        Receipt(first, free, 2m, 0m);
        Issue(first, free, 2m);
        var freeIssue = Deficit(free, 1m);
        AssertDeficit("02C-DEF legitimate zero basis is distinguishable from missing basis",
            LedgerId(freeIssue), 1m, 0m, 1m, 0m);
        var freeCover = Receipt(first, free, 1m, 8m);
        AssertAdjustment("02C-DEF receipt against zero-valued deficit reconciles exactly",
            LedgerId(freeCover), LedgerId(freeIssue), 1m, 0m, 8m, -8m);
        AssertBalance("02C-DEF exact cover of zero-valued deficit leaves no residual", first, free, 0m, 0m);
    }

    private void VerifyExactLimits()
    {
        var ratio = Product("VAL-EXACT-RATIO");
        Receipt(first, ratio, 2m, 1m);
        Receipt(first, ratio, 1m, 0m);
        var partial = Issue(first, ratio, 2m);
        AssertLedger("02C-VAL persisted unit rounding does not feed amount arithmetic", partial, 0.666667m, -1.333333m, null);
        AssertBalance("02C-VAL partial issue leaves exact rounded residual", first, ratio, 1m, 0.666667m);
        var final = Issue(first, ratio, 1m);
        AssertLedger("02C-VAL final issue consumes the entire residual", final, 0.666667m, -0.666667m, null);
        AssertBalance("02C-VAL exact-ratio depletion is zero quantity and value", first, ratio, 0m, 0m);

        var ties = Product("VAL-ROUND-TIES");
        var tieDown = Receipt(first, ties, 0.5m, 0.000001m);
        var tieUp = Receipt(second, ties, 1.5m, 0.000001m);
        AssertLedger("02C-VAL half at the even lower currency quantum rounds down", tieDown, 0.000001m, 0m, 0.000001m);
        AssertLedger("02C-VAL half at the odd currency quantum rounds up", tieUp, 0.000001m, 0.000002m, 0.000001m);
        var unitTie = Product("VAL-UNIT-TIE");
        Receipt(first, unitTie, 1m, 1m);
        Receipt(first, unitTie, 1m, 1.000001m);
        AssertLedger("02C-VAL derived unit and movement amount round midpoint to even",
            Issue(first, unitTie, 1m), 1m, -1m, null);

        var bounds = Product("VAL-AMOUNT-LIMIT");
        RejectPost("02C-VAL acquisition requires an explicit cost", "InventoryAcquisitionCostRequired",
            Request("GoodsReceive", first, bounds, 1m));
        RejectPost("02C-VAL excess input price precision is rejected", "InvalidInventoryCostInput",
            Request("GoodsReceive", first, bounds, 1m, acquisition: 0.0000001m));
        RejectPost("02C-VAL amount overflow on acquisition", "InventoryValuationOverflow",
            Request("GoodsReceive", first, bounds, 10000000000m, acquisition: 1000000000000m));
        Receipt(first, bounds, 10000000000m, 999999999999.999999m);
        AssertBalance("02C-VAL amount below decimal(28,6) ceiling is exact", first, bounds, 10000000000m, 9999999999999999990000m);
        RejectPost("02C-VAL accumulated inventory value overflow", "InventoryValuationOverflow",
            Request("GoodsReceive", first, bounds, 1m, acquisition: 10000m));
        AssertBalance("02C-VAL overflow leaves quantity and bound value untouched", first, bounds, 10000000000m, 9999999999999999990000m);
    }

    private void VerifyUnvaluedHistory()
    {
        var item = Product("VAL-LEGACY-UNKNOWN");
        var legacy = Guid.NewGuid();
        var receipt = Request("GoodsReceive", first, item, 1m, acquisition: 5m);
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            Execute(work.Connection, """
                INSERT dbo.InventoryOperation (OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency)
                VALUES (@legacy, 'LegacyQuantityFixture', 1, DATEFROMPARTS(2024, 2, 29), 'VND');
                INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta)
                VALUES (@legacy, 1, @warehouse, @product, @unit, 1);
                INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity)
                VALUES (@warehouse, @product, @unit, 1);
                """, ("@legacy", legacy), ("@warehouse", first), ("@product", item), ("@unit", unit));
            Reject("02C-VAL a costed receipt cannot start against nonempty unvalued inventory", "InventoryUnvaluedStock",
                () => posting.Post(work, receipt));
            CheckAbsent(work.Connection, receipt, "02C-VAL rejected costed receipt");
            Check("02C-VAL rejected post preserves legacy quantities and unknown monetary fields",
                Execute(work.Connection, """
                    SELECT COUNT(*) FROM dbo.InventoryLedger AS ledger JOIN dbo.InventoryBalance AS balance
                        ON balance.WarehouseId = ledger.WarehouseId AND balance.ProductId = ledger.ProductId
                    WHERE ledger.OperationId = @legacy AND ledger.QuantityDelta = 1 AND ledger.ValueDelta IS NULL
                        AND balance.OnHandQuantity = 1 AND balance.InventoryValue IS NULL;
                    """, ("@legacy", legacy)) is 1);
        }
        Check("02C-VAL legacy test seed stays inside its rolled-back transaction",
            Balance(observer, first, item, unit) is null &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @legacy;", ("@legacy", legacy)) is 0);
    }

    private void VerifyReturns(InventoryReservations reservations)
    {
        var sales = Product("VAL-SALES-RETURN");
        Receipt(first, sales, 4m, 10m);
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            reservations.Confirm(work, 32001, [new(1, first, sales, unit, 3m)]);
            work.Commit();
        }
        var delivery = Request("Delivery", first, sales, -3m, reservation: new(32001, 1));
        Commit(delivery);
        var originalIssue = LedgerId(delivery);
        Receipt(first, sales, 1m, 40m);
        var salesReturn = Request("SalesReturn", first, sales, 1m, original: originalIssue);
        Commit(salesReturn);
        AssertLedger("02C-RET partial sales return uses originating delivery price and value", salesReturn, 10m, 10m, null, originalIssue);
        AssertBalance("02C-RET sales return price differs from the current WAC", first, sales, 3m, 60m);
        Check("02C-RET retry does not count the linked quantity twice", Commit(salesReturn).Replayed);
        var completing = Request("SalesReturn", first, sales, 2m, original: originalIssue);
        Commit(completing);
        AssertLedger("02C-RET remaining sales return exhausts the original linked value", completing, 10m, 20m, null, originalIssue);
        RejectPost("02C-RET cumulative sales returns cannot exceed original movement", "InvalidInventoryReturn",
            Request("SalesReturn", first, sales, 0.000001m, original: originalIssue));
        RejectPost("02C-RET a return must have the opposite sign from its original", "InvalidInventoryReturn",
            Request("SalesReturn", first, sales, -1m, original: originalIssue));

        var purchase = Product("VAL-PURCHASE-RETURN");
        var originalReceipt = LedgerId(Receipt(first, purchase, 2m, 5m));
        Receipt(first, purchase, 2m, 15m);
        var purchaseReturn = Request("PurchaseReturn", first, purchase, -1m, original: originalReceipt);
        Commit(purchaseReturn);
        AssertLedger("02C-RET partial purchase return charges original acquisition cost", purchaseReturn, 5m, -5m, null, originalReceipt);
        AssertBalance("02C-RET purchase return leaves adjusted current inventory value", first, purchase, 3m, 35m);
        RejectPost("02C-RET partial purchase returns are capped cumulatively", "InvalidInventoryReturn",
            Request("PurchaseReturn", first, purchase, -1.000001m, original: originalReceipt));

        var residual = Product("VAL-RETURN-RESIDUAL");
        var low = LedgerId(Receipt(first, residual, 1m, 10m));
        Receipt(first, residual, 1m, 30m);
        Issue(first, residual, 1m);
        RejectPost("02C-RET linked return cannot leave residual value at zero stock", "InventoryReturnValuationConflict",
            Request("PurchaseReturn", first, residual, -1m, original: low));
        AssertBalance("02C-RET rejected return preserves the independent WAC value", first, residual, 1m, 20m);
    }

    private void VerifyIndependentTotals() =>
        Check("02C-VAL SQL sum of valued movements and settlements matches every fixture balance",
            Execute(observer, """
                WITH movements AS (
                    SELECT WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta, ValueDelta FROM dbo.InventoryLedger
                    UNION ALL
                    SELECT receipt.WarehouseId, receipt.ProductId, receipt.BaseUnitMeasureId, 0, adjustment.ValueDelta
                    FROM dbo.InventoryValueAdjustment AS adjustment
                    JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
                ), totals AS (
                    SELECT WarehouseId, ProductId, MIN(BaseUnitMeasureId) AS MinimumUnit,
                        MAX(BaseUnitMeasureId) AS MaximumUnit, SUM(QuantityDelta) AS Quantity, SUM(ValueDelta) AS Value
                    FROM movements GROUP BY WarehouseId, ProductId
                )
                SELECT COUNT(*) FROM dbo.InventoryBalance AS balance
                JOIN dbo.Product AS product ON product.Id = balance.ProductId
                LEFT JOIN totals ON totals.WarehouseId = balance.WarehouseId AND totals.ProductId = balance.ProductId
                WHERE product.ProductGroupId = @group AND (totals.Quantity IS NULL OR totals.Value IS NULL
                    OR totals.Quantity <> balance.OnHandQuantity OR totals.Value <> balance.InventoryValue
                    OR totals.MinimumUnit <> balance.BaseUnitMeasureId OR totals.MaximumUnit <> balance.BaseUnitMeasureId);
                """, ("@group", group)) is 0);

    private int Product(string number) => CreateProduct(observer, number, unit, group);

    private QuantityPost Receipt(int warehouse, int product, decimal quantity, decimal acquisition)
    {
        var receipt = Request("GoodsReceive", warehouse, product, quantity, acquisition: acquisition);
        Commit(receipt);
        return receipt;
    }

    private QuantityPost Issue(int warehouse, int product, decimal quantity)
    {
        var issue = Request("InventoryIssue", warehouse, product, -quantity);
        Commit(issue);
        return issue;
    }

    private QuantityPost Deficit(int product, decimal quantity)
    {
        var issue = Request("NegativeAdjustment", first, product, -quantity, reason: "Valuation fixture count correction");
        Commit(issue);
        return issue;
    }

    private QuantityPost Request(string type, int warehouse, int product, decimal quantity,
        decimal? acquisition = null, long? original = null, ReservationUse? reservation = null, string? reason = null) =>
        new(Guid.NewGuid(), type, ++documentId, SourceDate,
            [new(1, warehouse, product, unit, quantity, reservation, acquisition, original)], reason);

    private QuantityPostResult Commit(QuantityPost request)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = posting.Post(work, request);
        work.Commit();
        return result;
    }

    private void RejectPost(string assertion, string code, QuantityPost request, bool expectExisting = false)
    {
        Reject(assertion, code, () => Commit(request));
        if (!expectExisting)
            CheckAbsent(observer, request, assertion);
    }

    private long LedgerId(QuantityPost request) =>
        (long)Execute(observer, "SELECT Id FROM dbo.InventoryLedger WHERE OperationId = @id;",
            ("@id", request.OperationId))!;

    private void AssertOperationDate(string assertion, QuantityPost request, DateOnly businessDate, DateTimeOffset utc) =>
        Check(assertion, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @id
                AND DocumentDate = @sourceDate AND BusinessDate = @businessDate AND PostedAtUtc = @postedAt;
            """, ("@id", request.OperationId), ("@sourceDate", SourceDate.ToDateTime(TimeOnly.MinValue)),
            ("@businessDate", businessDate.ToDateTime(TimeOnly.MinValue)), ("@postedAt", utc.UtcDateTime)) is 1);

    private void AssertBalance(string assertion, int warehouse, int product, decimal quantity, decimal value) =>
        Check(FormattableString.Invariant($"{assertion} (quantity {quantity}, value {value})"), Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse AND ProductId = @product
                AND OnHandQuantity = @quantity AND InventoryValue = @value;
            """, ("@warehouse", warehouse), ("@product", product), ("@quantity", quantity), ("@value", value)) is 1);

    private void AssertLedger(string assertion, QuantityPost operation, decimal unitCost, decimal value,
        decimal? acquisition, long? original = null) =>
        Check(FormattableString.Invariant($"{assertion} (unit {unitCost}, value {value})"), Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @id AND UnitCost = @unitCost AND ValueDelta = @value
                AND (AcquisitionUnitCost = @acquisition OR (AcquisitionUnitCost IS NULL AND @acquisition IS NULL))
                AND (OriginalLedgerId = @original OR (OriginalLedgerId IS NULL AND @original IS NULL));
            """, ("@id", operation.OperationId), ("@unitCost", unitCost), ("@value", value),
            ("@acquisition", acquisition), ("@original", original)) is 1);

    private void AssertDeficit(string assertion, long issue, decimal initialQuantity, decimal initialValue,
        decimal remainingQuantity, decimal remainingValue) =>
        Check(assertion, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDeficit WHERE IssueLedgerId = @issue
                AND InitialQuantity = @initialQuantity AND InitialValue = @initialValue
                AND RemainingQuantity = @remainingQuantity AND RemainingValue = @remainingValue;
            """, ("@issue", issue), ("@initialQuantity", initialQuantity), ("@initialValue", initialValue),
            ("@remainingQuantity", remainingQuantity), ("@remainingValue", remainingValue)) is 1);

    private void AssertAdjustment(string assertion, long receipt, long issue, decimal covered, decimal provisional,
        decimal receiptValue, decimal delta) =>
        Check(assertion, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryValueAdjustment WHERE ReceiptLedgerId = @receipt AND IssueLedgerId = @issue
                AND CoveredQuantity = @covered AND ProvisionalValue = @provisional
                AND ReceiptValue = @receiptValue AND ValueDelta = @delta;
            """, ("@receipt", receipt), ("@issue", issue), ("@covered", covered), ("@provisional", provisional),
            ("@receiptValue", receiptValue), ("@delta", delta)) is 1);

    internal sealed class FixtureClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; }
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
