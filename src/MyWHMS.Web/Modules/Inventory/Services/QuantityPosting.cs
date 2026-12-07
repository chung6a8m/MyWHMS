using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public sealed record QuantityPost(Guid OperationId, string DocumentType, long DocumentId,
    DateOnly DocumentDate, IReadOnlyList<QuantityMovement> Movements, string? NegativeAdjustmentReason = null,
    string? ExpectedBaseCurrency = null);

public sealed record QuantityMovement(long LineId, int WarehouseId, int ProductId,
    int BaseUnitMeasureId, decimal QuantityDelta, ReservationUse? Reservation = null,
    decimal? AcquisitionUnitCost = null, long? OriginalLedgerId = null)
{
    internal decimal? AcquisitionAmount { get; init; }
}

public sealed record ReservationUse(long OrderId, long LineId);

public sealed record QuantityPostResult(Guid OperationId, bool Replayed);

internal enum InventoryPostingSource : byte
{
    External = 0,
    ManagedDocument = 1
}

/// <summary>Appends quantity movements and updates their balance in the caller's transaction.</summary>
public sealed class QuantityPosting(IRequestContext context, TimeProvider? clock = null)
{
    private const decimal MaxQuantity = 9999999999999.999999m;

    public QuantityPostResult Post(IUnitOfWork unitOfWork, QuantityPost request) =>
        Post(unitOfWork, request, InventoryPostingSource.External);

    internal QuantityPostResult PostDocument(IUnitOfWork unitOfWork, QuantityPost request) =>
        Post(unitOfWork, request, InventoryPostingSource.ManagedDocument);

    private QuantityPostResult Post(IUnitOfWork unitOfWork, QuantityPost request, InventoryPostingSource source)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ArgumentNullException.ThrowIfNull(request);
        if (request.NegativeAdjustmentReason is { } reason)
            request = request with { NegativeAdjustmentReason = new NegativeStockPolicy(context).NormalizeReason(reason) };
        var movements = request.Movements?.ToArray();
        ValidateRequest(request, movements, source);
        var orderedLines = movements!.OrderBy(x => x.LineId).ToArray();
        var requestedWarehouses = orderedLines.Select(x => x.WarehouseId).Distinct().ToArray();
        var scope = new WarehouseScope(context);
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, requestedWarehouses);

        InventoryOperationIdentity.Lock(connection, request.OperationId, context.Localizer);
        InventoryOperationIdentity.RejectAuditOnlyBinding(connection, request.OperationId, context.Localizer);
        InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Document:{(byte)source}:{request.DocumentType}:{request.DocumentId}"),
            context.Localizer);
        if (VerifyReplay(unitOfWork, scope, request, source, orderedLines, requestedWarehouses))
            return new(request.OperationId, Replayed: true);

        if (source == InventoryPostingSource.External &&
            request.DocumentType is InventoryDocuments.TransferDispatchType or InventoryDocuments.TransferReceiptType
                or InventoryDocuments.PositiveAdjustmentType or InventoryDocuments.ScrappingType or InventoryDocuments.StockCountVarianceType)
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);

        foreach (var orderId in orderedLines.Select(x => x.Reservation?.OrderId).OfType<long>().Distinct().Order())
            InventoryLocks.Acquire(connection, InventoryReservations.OrderResource(orderId), context.Localizer);
        NegativeStockPolicy.LockForPosting(connection, requestedWarehouses, context.Localizer);

        var company = InventoryMasterData.LockCompany(connection);
        if (request.ExpectedBaseCurrency is { } expectedCurrency && expectedCurrency != company.BaseCurrency)
            throw Error(nameof(InventoryTexts.InventoryCurrencyMismatch), InventoryTexts.InventoryCurrencyMismatch);
        foreach (var product in orderedLines.GroupBy(x => x.ProductId).OrderBy(x => x.Key))
        {
            var identity = InventoryMasterData.LockProduct(connection, product.Key);
            if (identity is not { Physical: true })
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            if (product.Any(x => x.BaseUnitMeasureId != identity.BaseUnitMeasureId))
                throw Error(nameof(InventoryTexts.InventoryBaseUnitMismatch), InventoryTexts.InventoryBaseUnitMismatch);
        }

        var allocations = new Dictionary<ReservationUse, Allocation>();
        var balances = CalculateBalances(unitOfWork, request, orderedLines, allocations);
        var (postedAt, businessDate) = InventoryMasterData.GetPostingTime(company.BusinessTimeZone, clock);
        Persist(connection, request, source, company, postedAt, businessDate, orderedLines, balances, allocations);
        return new(request.OperationId, Replayed: false);
    }

    private void ValidateRequest(QuantityPost request, QuantityMovement[]? movements, InventoryPostingSource source)
    {
        if (request.OperationId == Guid.Empty || request.DocumentId <= 0 || request.DocumentDate == default ||
            request.DocumentType is not { Length: > 0 and <= 40 } ||
            request.DocumentType.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('-' or '_')) ||
            request.DocumentType == InventoryReversals.DocumentType ||
            (request.NegativeAdjustmentReason is not null && request.DocumentType != NegativeStockPolicy.AdjustmentDocumentType) ||
            movements is not { Length: > 0 } || movements.Any(x => x is null || x.LineId <= 0 ||
                x.WarehouseId <= 0 || x.ProductId <= 0 || x.BaseUnitMeasureId <= 0 ||
                x.QuantityDelta is < -MaxQuantity or > MaxQuantity or 0 ||
                decimal.Round(x.QuantityDelta, 6) != x.QuantityDelta ||
                (request.DocumentType == "Delivery") != (x.Reservation is not null) ||
                (x.Reservation is not null && (x.Reservation.OrderId <= 0 || x.Reservation.LineId <= 0 || x.QuantityDelta >= 0)) ||
                (request.DocumentType == NegativeStockPolicy.AdjustmentDocumentType && x.QuantityDelta >= 0)) ||
            movements.Select(x => x.LineId).Distinct().Count() != movements.Length)
        {
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);
        }

        var managed = source == InventoryPostingSource.ManagedDocument;
        if (managed && (request.DocumentType is InventoryDocuments.TransferDispatchType or InventoryDocuments.ScrappingType) &&
            movements.Any(x => x.QuantityDelta >= 0m || x.AcquisitionUnitCost is not null || x.OriginalLedgerId is not null))
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);

        if (managed && request.DocumentType == InventoryDocuments.PositiveAdjustmentType &&
            movements.Any(x => x.QuantityDelta <= 0m || x.AcquisitionUnitCost is null or < 0m || x.OriginalLedgerId is not null))
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);

        if (managed && request.DocumentType == InventoryDocuments.StockCountVarianceType)
        {
            if (!ValidCountVarianceMovements(movements))
                throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);
        }
        else if (((managed && request.DocumentType == InventoryDocuments.TransferReceiptType) ||
            movements.Any(x => x.AcquisitionAmount.HasValue)) &&
            (!managed || request.DocumentType is not ("GoodsReceive" or InventoryDocuments.TransferReceiptType) ||
                movements.Any(x => x.QuantityDelta <= 0m || x.AcquisitionUnitCost is not null || x.OriginalLedgerId is not null ||
                    x.AcquisitionAmount is not decimal amount || !InventoryValuation.IsValidAcquisitionAmount(amount))))
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);
    }

    internal static bool ValidCountVarianceMovements(QuantityMovement[] lines) =>
        lines.All(line => line is not null && line.LineId > 0 && line.WarehouseId > 0 && line.ProductId > 0 &&
            line.BaseUnitMeasureId > 0 && line.QuantityDelta is >= -MaxQuantity and <= MaxQuantity and not 0 &&
            decimal.Round(line.QuantityDelta, 6) == line.QuantityDelta &&
            line.Reservation is null && line.OriginalLedgerId is null &&
            (line.QuantityDelta > 0m
                ? line.AcquisitionUnitCost is decimal cost && cost is >= 0m and <= MaxQuantity && decimal.Round(cost, 6) == cost &&
                    line.AcquisitionAmount is decimal amount && InventoryValuation.IsValidAcquisitionAmount(amount)
                : line.AcquisitionUnitCost is null && line.AcquisitionAmount is null)) &&
        lines.Select(line => line.LineId).Distinct().Count() == lines.Length &&
        lines.Select(line => (line.WarehouseId, line.ProductId)).Distinct().Count() == lines.Length;

    private bool VerifyReplay(IUnitOfWork unitOfWork, WarehouseScope scope, QuantityPost request,
        InventoryPostingSource source, QuantityMovement[] orderedLines, int[] requestedWarehouses)
    {
        var connection = unitOfWork.Connection;
        var existing = connection.Query<StoredOperation>("""
            SELECT OperationId, SourceNamespace, DocumentType, DocumentId, COALESCE(DocumentDate, BusinessDate) AS DocumentDate,
                NegativeAdjustmentReason, BaseCurrency
            FROM dbo.InventoryOperation
            WHERE OperationId = @OperationId
            UNION
            SELECT OperationId, SourceNamespace, DocumentType, DocumentId, COALESCE(DocumentDate, BusinessDate) AS DocumentDate,
                NegativeAdjustmentReason, BaseCurrency
            FROM dbo.InventoryOperation
            WHERE SourceNamespace = @sourceNamespace AND DocumentType = CAST(@DocumentType AS varchar(40)) AND DocumentId = @DocumentId;
            """, new { request.OperationId, request.DocumentType, request.DocumentId, sourceNamespace = (byte)source }).ToArray();
        if (existing.Length == 0)
            return false;

        foreach (var operation in existing)
        {
            var otherWarehouses = connection.Query<int>("""
                SELECT DISTINCT WarehouseId FROM dbo.InventoryLedger WHERE OperationId = @OperationId;
                """, new { operation.OperationId }).Except(requestedWarehouses).ToArray();
            if (otherWarehouses.Length > 0)
                scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, otherWarehouses);
        }

        if (existing.Length != 1 || existing[0] != new StoredOperation(request.OperationId, (byte)source,
                request.DocumentType, request.DocumentId, request.DocumentDate.ToDateTime(TimeOnly.MinValue),
                request.NegativeAdjustmentReason, request.ExpectedBaseCurrency ?? existing[0].BaseCurrency) ||
            (source == InventoryPostingSource.External && connection.Query<int>("""
                SELECT 1 FROM dbo.InventoryDocument WHERE PostedOperationId = @OperationId;
                """, new { request.OperationId }).Any()))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);

        var storedLines = connection.Query<StoredMovement>("""
            SELECT ledger.LineId, ledger.WarehouseId, ledger.ProductId, ledger.BaseUnitMeasureId, ledger.QuantityDelta,
                ledger.ReservationOrderId, ledger.ReservationLineId, ledger.AcquisitionUnitCost, ledger.OriginalLedgerId,
                CASE WHEN document.UsesAcquisitionAmounts = 1 OR
                    (document.DocumentType = 'StockCountVariance' AND ledger.QuantityDelta > 0) THEN ledger.ValueDelta END AS AcquisitionAmount
            FROM dbo.InventoryLedger AS ledger
            LEFT JOIN dbo.InventoryDocument AS document ON @managed = 1 AND document.Id = @DocumentId
            WHERE ledger.OperationId = @OperationId ORDER BY ledger.LineId;
            """, new { request.OperationId, request.DocumentId, managed = source == InventoryPostingSource.ManagedDocument }).Select(x => x.ToMovement());
        if (!storedLines.SequenceEqual(orderedLines))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
        return true;
    }

    private List<Balance> CalculateBalances(IUnitOfWork unitOfWork, QuantityPost request,
        QuantityMovement[] orderedLines, Dictionary<ReservationUse, Allocation> allocations)
    {
        var connection = unitOfWork.Connection;
        var policy = new NegativeStockPolicy(context);
        var valuationService = new InventoryValuation(context.Localizer);
        var balances = new List<Balance>();
        var groups = orderedLines.GroupBy(x => (x.WarehouseId, x.ProductId))
            .OrderBy(group => group.Key.WarehouseId).ThenBy(group => group.Key.ProductId);
        foreach (var group in groups)
        {
            var key = group.Key;
            // This lock also serializes creation when the balance row does not exist.
            InventoryLocks.Acquire(connection, FormattableString.Invariant($"Inventory:Balance:{key.WarehouseId}:{key.ProductId}"),
                context.Localizer);
            var current = connection.Query<StockQuantities>("""
                SELECT OnHandQuantity, ReservedQuantity, InventoryValue, BasisQuantity, BasisValue FROM dbo.InventoryBalance
                WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                """, new { key.WarehouseId, key.ProductId }).SingleOrDefault();
            var quantity = current?.OnHandQuantity ?? 0m;
            if (request.DocumentType == InventoryDocuments.StockCountVarianceType)
            {
                if (quantity < 0m)
                    throw Error(nameof(InventoryTexts.InsufficientOnHand), InventoryTexts.InsufficientOnHand);
                var movement = group.Single();
                if (movement.QuantityDelta > 0m)
                {
                    if (quantity != 0m && current?.InventoryValue is null)
                        throw Error(nameof(InventoryValuationTexts.InventoryUnvaluedStock), InventoryValuationTexts.InventoryUnvaluedStock);
                    var currentValue = current?.InventoryValue ?? 0m;
                    var price = movement.AcquisitionUnitCost;
                    if (price != valuationService.CountAcquisitionUnitCost(quantity, currentValue, price) ||
                        movement.AcquisitionAmount != valuationService.CountAcquisitionAmount(movement.QuantityDelta, quantity, currentValue, price))
                        throw Error(nameof(InventoryValuationTexts.InvalidInventoryCostInput), InventoryValuationTexts.InvalidInventoryCostInput);
                }
            }
            var reserved = current?.ReservedQuantity ?? 0m;
            foreach (var movement in group)
            {
                if (movement.Reservation is { } use)
                {
                    Consume(connection, movement, use, allocations);
                    reserved += movement.QuantityDelta;
                }

                quantity += movement.QuantityDelta;
                if (reserved > 0 && quantity < reserved)
                    throw Error(nameof(InventoryTexts.ReservedStockProtected), InventoryTexts.ReservedStockProtected);
                if (quantity is < -MaxQuantity or > MaxQuantity)
                    throw Error(nameof(InventoryTexts.InventoryQuantityOverflow), InventoryTexts.InventoryQuantityOverflow);
                if (quantity < 0 && movement.QuantityDelta < 0)
                    policy.RequireForDepletion(unitOfWork, key.WarehouseId, key.ProductId, request.DocumentType,
                        request.NegativeAdjustmentReason);
            }
            var valuation = valuationService.Plan(connection, request.DocumentType,
                current?.OnHandQuantity ?? 0, current?.InventoryValue, current?.BasisQuantity, current?.BasisValue, group.ToArray());
            balances.Add(new(key.WarehouseId, key.ProductId, group.First().BaseUnitMeasureId,
                quantity, reserved, current is not null, valuation));
        }
        return balances;
    }

    private void Consume(IDbConnection connection, QuantityMovement movement, ReservationUse use,
        Dictionary<ReservationUse, Allocation> allocations)
    {
        if (!allocations.TryGetValue(use, out var allocation))
        {
            allocation = connection.Query<Allocation>("""
                SELECT reservation.WarehouseId, reservation.ProductId, reservation.BaseUnitMeasureId, reservation.RemainingQuantity
                FROM dbo.InventoryReservation AS reservation
                JOIN dbo.InventoryReservationOrder AS salesOrder ON salesOrder.OrderId = reservation.OrderId
                WHERE reservation.OrderId = @OrderId AND reservation.LineId = @LineId AND salesOrder.ReleaseAction IS NULL;
                """, use).SingleOrDefault();
        }

        if (allocation is null || allocation.WarehouseId != movement.WarehouseId ||
            allocation.ProductId != movement.ProductId || allocation.BaseUnitMeasureId != movement.BaseUnitMeasureId ||
            allocation.RemainingQuantity < -movement.QuantityDelta)
            throw Error(nameof(InventoryTexts.InvalidReservationConsumption), InventoryTexts.InvalidReservationConsumption);

        allocations[use] = allocation with { RemainingQuantity = allocation.RemainingQuantity + movement.QuantityDelta };
    }

    private static void Persist(IDbConnection connection, QuantityPost request, InventoryPostingSource source, InventoryMasterData.CompanyIdentity company,
        DateTimeOffset postedAtUtc, DateTime businessDate, QuantityMovement[] orderedLines, List<Balance> balances,
        Dictionary<ReservationUse, Allocation> allocations)
    {
        InventoryWrites.Atomic(connection, "InventoryQuantityPost", () =>
        {
            connection.Execute("""
                INSERT dbo.InventoryOperation
                    (OperationId, SourceNamespace, DocumentType, DocumentId, BusinessDate, BaseCurrency, NegativeAdjustmentReason,
                     DocumentDate, PostedAtUtc)
                VALUES (@OperationId, @sourceNamespace, @DocumentType, @DocumentId, @businessDate, @BaseCurrency, @NegativeAdjustmentReason,
                    CONVERT(date, @documentDate, 23), CAST(@postedAtUtc AS datetime2(7)));
                """, new { request.OperationId, request.DocumentType, request.DocumentId, sourceNamespace = (byte)source,
                    businessDate, company.BaseCurrency, request.NegativeAdjustmentReason,
                    documentDate = request.DocumentDate.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), postedAtUtc });

            var valuations = balances.SelectMany(balance => balance.Valuation.Movements).ToDictionary(line => line.LineId);
            var ledgerIds = new Dictionary<long, long>();
            foreach (var movement in orderedLines)
            {
                var valuation = valuations[movement.LineId];
                ledgerIds.Add(movement.LineId, connection.Query<long>("""
                    INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
                        QuantityDelta, ReservationOrderId, ReservationLineId, AcquisitionUnitCost, OriginalLedgerId,
                        UnitCost, ValueDelta, PriorBasisQuantity, PriorBasisValue)
                    VALUES (@OperationId, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId,
                        @QuantityDelta, @ReservationOrderId, @ReservationLineId, @AcquisitionUnitCost, @OriginalLedgerId,
                        @UnitCost, @ValueDelta, @PriorBasisQuantity, @PriorBasisValue);
                    SELECT CONVERT(bigint, SCOPE_IDENTITY());
                    """, new { request.OperationId, movement.LineId, movement.WarehouseId, movement.ProductId,
                        movement.BaseUnitMeasureId, movement.QuantityDelta, ReservationOrderId = movement.Reservation?.OrderId,
                        ReservationLineId = movement.Reservation?.LineId, movement.AcquisitionUnitCost, movement.OriginalLedgerId,
                        valuation.UnitCost, valuation.ValueDelta, valuation.PriorBasisQuantity, valuation.PriorBasisValue }).Single());
            }

            foreach (var balance in balances)
            {
                var sql = balance.Exists
                    ? """
                        UPDATE dbo.InventoryBalance SET OnHandQuantity = @Quantity, ReservedQuantity = @Reserved,
                            InventoryValue = @Value, BasisQuantity = @BasisQuantity, BasisValue = @BasisValue
                        WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                        """
                    : """
                        INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity, ReservedQuantity,
                            InventoryValue, BasisQuantity, BasisValue)
                        VALUES (@WarehouseId, @ProductId, @BaseUnitMeasureId, @Quantity, @Reserved, @Value, @BasisQuantity, @BasisValue);
                        """;
                connection.Execute(sql, new { balance.WarehouseId, balance.ProductId, balance.BaseUnitMeasureId,
                    balance.Quantity, balance.Reserved, balance.Valuation.Value, balance.Valuation.BasisQuantity, balance.Valuation.BasisValue });
                PersistDeficitEffects(connection, balance.Valuation, ledgerIds);
            }
            foreach (var (use, allocation) in allocations)
            {
                connection.Execute("""
                    UPDATE dbo.InventoryReservation SET RemainingQuantity = @RemainingQuantity
                    WHERE OrderId = @OrderId AND LineId = @LineId;
                    """, new { use.OrderId, use.LineId, allocation.RemainingQuantity });
            }
        });
    }

    private static void PersistDeficitEffects(IDbConnection connection, ValuationPlan valuation, Dictionary<long, long> ledgerIds)
    {
        foreach (var deficit in valuation.Deficits)
        {
            var issueLedgerId = deficit.IssueLedgerId ?? ledgerIds[deficit.IssueLineId!.Value];
            var sql = deficit.IssueLedgerId.HasValue
                ? """
                    UPDATE dbo.InventoryDeficit SET RemainingQuantity = @RemainingQuantity, RemainingValue = @RemainingValue
                    WHERE IssueLedgerId = @issueLedgerId;
                    """
                : """
                    INSERT dbo.InventoryDeficit (IssueLedgerId, InitialQuantity, InitialValue, RemainingQuantity, RemainingValue)
                    VALUES (@issueLedgerId, @InitialQuantity, @InitialValue, @RemainingQuantity, @RemainingValue);
                    """;
            connection.Execute(sql, new { issueLedgerId, deficit.InitialQuantity, deficit.InitialValue,
                deficit.RemainingQuantity, deficit.RemainingValue });
        }

        foreach (var settlement in valuation.Settlements)
        {
            connection.Execute("""
                INSERT dbo.InventoryValueAdjustment (ReceiptLedgerId, IssueLedgerId, CoveredQuantity, ProvisionalValue, ReceiptValue, ValueDelta)
                VALUES (@receiptLedgerId, @issueLedgerId, @CoveredQuantity, @ProvisionalValue, @ReceiptValue, @valueDelta);
                """, new { receiptLedgerId = ledgerIds[settlement.ReceiptLineId],
                    issueLedgerId = settlement.IssueLedgerId ?? ledgerIds[settlement.IssueLineId!.Value],
                    settlement.CoveredQuantity, settlement.ProvisionalValue, settlement.ReceiptValue,
                    valueDelta = settlement.ProvisionalValue - settlement.ReceiptValue });
        }
    }

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredOperation(Guid OperationId, byte SourceNamespace, string DocumentType, long DocumentId,
        DateTime DocumentDate, string? NegativeAdjustmentReason, string BaseCurrency);

    private sealed record StoredMovement(long LineId, int WarehouseId, int ProductId, int BaseUnitMeasureId,
        decimal QuantityDelta, long? ReservationOrderId, long? ReservationLineId, decimal? AcquisitionUnitCost, long? OriginalLedgerId,
        decimal? AcquisitionAmount)
    {
        public QuantityMovement ToMovement() => new(LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
            ReservationOrderId is { } orderId ? new ReservationUse(orderId, ReservationLineId!.Value) : null,
            AcquisitionUnitCost, OriginalLedgerId) { AcquisitionAmount = AcquisitionAmount };
    }

    private sealed record StockQuantities(decimal OnHandQuantity, decimal ReservedQuantity, decimal? InventoryValue,
        decimal? BasisQuantity, decimal? BasisValue);

    private sealed record Allocation(int WarehouseId, int ProductId, int BaseUnitMeasureId, decimal RemainingQuantity);

    private sealed record Balance(int WarehouseId, int ProductId, int BaseUnitMeasureId, decimal Quantity, decimal Reserved,
        bool Exists, ValuationPlan Valuation);
}

[NestedLocalTexts(Prefix = Prefix)]
internal static class InventoryTexts
{
    public const string Prefix = "WHMS.Inventory.";
    public static readonly LocalText InvalidQuantityPost = "Provide a valid inventory operation and exact, nonzero movement quantities.";
    public static readonly LocalText ProductNotPhysical = "Only an existing physical product can be posted to inventory.";
    public static readonly LocalText InventoryBaseUnitMismatch = "The movement must use the product's current base unit of measure.";
    public static readonly LocalText InventoryQuantityOverflow = "The resulting balance exceeds the supported quantity range.";
    public static readonly LocalText InsufficientOnHand = "The movement exceeds the on-hand quantity.";
    public static readonly LocalText InventoryReplayConflict = "The operation or source document was already posted with different details.";
    public static readonly LocalText InventoryBusy = "Inventory is busy. Retry the operation with the same identifier.";
    public static readonly LocalText InventoryBaseUnitLocked = "Inventory history or a confirmed document fixes this product's base unit of measure.";
    public static readonly LocalText InventoryPhysicalLocked = "Inventory history fixes this product's physical eligibility.";
    public static readonly LocalText InventoryCurrencyLocked = "Inventory history fixes the company's base currency.";
    public static readonly LocalText InventoryTimeZoneLocked = "Inventory history fixes the company's business time zone.";
    public static readonly LocalText InventoryCurrencyMismatch = "The confirmed currency differs from the current base currency.";
    public static readonly LocalText ReservedStockProtected = "The movement would consume stock reserved for another sales order line.";
    public static readonly LocalText InvalidReservationConsumption = "Delivery must consume an active reservation for the same stock and quantity.";
}
