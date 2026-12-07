using System.Data;
using System.Numerics;

namespace MyWHMS.Inventory;

internal sealed record ValuationPlan(decimal Value, decimal? BasisQuantity, decimal? BasisValue,
    IReadOnlyList<ValuedMovement> Movements, IReadOnlyList<DeficitLayer> Deficits, IReadOnlyList<DeficitSettlement> Settlements);

internal sealed record ValuedMovement(long LineId, decimal UnitCost, decimal ValueDelta,
    decimal? PriorBasisQuantity, decimal? PriorBasisValue);

internal sealed record DeficitLayer(long? IssueLedgerId, long? IssueLineId, decimal InitialQuantity, decimal InitialValue,
    decimal RemainingQuantity, decimal RemainingValue);

internal sealed record DeficitSettlement(long ReceiptLineId, long? IssueLedgerId, long? IssueLineId, decimal CoveredQuantity,
    decimal ProvisionalValue, decimal ReceiptValue);

/// <summary>Calculates valuation for one stock key after the caller has acquired its balance lock.</summary>
internal sealed class InventoryValuation(ITextLocalizer localizer)
{
    private const decimal Scale = 1000000m;
    private const decimal MaxQuantityOrCost = 9999999999999.999999m;
    private const decimal MaxValue = 9999999999999999999999.999999m;
    private static readonly BigInteger MaxScaledQuantityOrCost = ScaleAmount(MaxQuantityOrCost);
    private static readonly BigInteger MaxScaledValue = ScaleAmount(MaxValue);

    internal ValuationPlan Plan(IDbConnection connection, string documentType, decimal startQuantity, decimal? startValue,
        decimal? basisQuantity, decimal? basisValue, QuantityMovement[] movements)
    {
        if (startValue is null && startQuantity != 0m)
            throw Error(nameof(InventoryValuationTexts.InventoryUnvaluedStock), InventoryValuationTexts.InventoryUnvaluedStock);
        if (basisQuantity.HasValue != basisValue.HasValue || basisQuantity is <= 0m || basisValue is < 0m ||
            (startValue is null && basisQuantity.HasValue))
            throw InvalidState();

        var quantity = ScaleAmount(startQuantity);
        var value = ScaleAmount(startValue ?? 0m);
        var basis = basisQuantity is decimal baseQuantity && basisValue is decimal baseValue
            ? new CostBasis(ScaleAmount(baseQuantity), ScaleAmount(baseValue))
            : null;
        var layers = ReadLayers(connection, movements[0]);
        ValidateStartingState(quantity, value, basis, layers);
        var openLayers = new Queue<LayerState>(layers);
        var returnUsage = new Dictionary<long, ReturnState>();
        var valuedMovements = new List<ValuedMovement>(movements.Length);
        var settlements = new List<DeficitSettlement>();
        var linkedReturn = documentType is "SalesReturn" or "PurchaseReturn";
        var transfer = documentType is "Transfer" or InventoryDocuments.TransferReceiptType;
        var dispatch = documentType == InventoryDocuments.TransferDispatchType;
        var countVariance = documentType == InventoryDocuments.StockCountVarianceType;
        var transitQuantity = BigInteger.Zero;
        var transitValue = BigInteger.Zero;

        foreach (var movement in movements)
        {
            var priorBasis = quantity.Sign > 0 ? new CostBasis(quantity, value) : basis;
            var delta = ScaleAmount(movement.QuantityDelta);
            if (transfer && delta.Sign > 0 && quantity.Sign < 0)
                throw Error(nameof(InventoryValuationTexts.InventoryTransferIntoDeficit), InventoryValuationTexts.InventoryTransferIntoDeficit);

            MovementCost cost;
            if (linkedReturn)
                cost = CostReturn(connection, documentType, movement, delta, returnUsage);
            else
            {
                if (movement.OriginalLedgerId is not null || (delta.Sign < 0 && movement.AcquisitionUnitCost is not null))
                    throw Error(nameof(InventoryValuationTexts.InvalidInventoryCostInput), InventoryValuationTexts.InvalidInventoryCostInput);
                cost = delta.Sign > 0
                    ? CostReceipt(movement, delta, countVariance)
                    : CostIssue(movement.LineId, quantity, value, -delta, priorBasis, layers, openLayers);
            }

            if (dispatch)
            {
                // The exact issue amount must support both the receipt cost and each resulting average at an empty destination.
                var receivedQuantity = -delta;
                var receivedValue = -cost.ValueDelta;
                _ = ToQuantityOrCost(RoundedUnitCost(new CostBasis(receivedQuantity, receivedValue)));
                transitQuantity += receivedQuantity;
                transitValue += receivedValue;
                _ = ToQuantityOrCost(RoundedUnitCost(new CostBasis(transitQuantity, transitValue)));
            }

            var settlementDelta = delta.Sign > 0 && quantity.Sign < 0
                ? SettleReceipt(movement.LineId, delta, cost.ValueDelta, openLayers, settlements)
                : BigInteger.Zero;

            quantity += delta;
            value += cost.ValueDelta + settlementDelta;
            if (!HasConsistentSign(quantity, value) || (documentType == "PurchaseReturn" && quantity.Sign < 0))
                throw linkedReturn
                    ? Error(nameof(InventoryValuationTexts.InventoryReturnValuationConflict), InventoryValuationTexts.InventoryReturnValuationConflict)
                    : InvalidState();

            _ = ToValue(value);
            basis = priorBasis;
            if (quantity.Sign > 0)
            {
                basis = new CostBasis(quantity, value);
                _ = ToQuantityOrCost(RoundedUnitCost(basis));
            }
            valuedMovements.Add(new(movement.LineId, ToQuantityOrCost(cost.UnitCost), ToValue(cost.ValueDelta),
                priorBasis is null ? null : ToQuantityOrCost(priorBasis.Quantity), priorBasis is null ? null : ToValue(priorBasis.Value)));
        }

        return new(ToValue(value), basis is null ? null : ToQuantityOrCost(basis.Quantity), basis is null ? null : ToValue(basis.Value),
            valuedMovements, layers.Where(layer => layer.Changed).Select(ToLayer).ToArray(), settlements);
    }

    private static List<LayerState> ReadLayers(IDbConnection connection, QuantityMovement key) =>
        connection.Query<StoredLayer>("""
            SELECT deficit.IssueLedgerId, deficit.InitialQuantity, deficit.InitialValue, deficit.RemainingQuantity, deficit.RemainingValue
            FROM dbo.InventoryDeficit AS deficit
            INNER JOIN dbo.InventoryLedger AS issue ON issue.Id = deficit.IssueLedgerId
            WHERE issue.WarehouseId = @WarehouseId AND issue.ProductId = @ProductId AND deficit.RemainingQuantity > 0
            ORDER BY issue.Id;
            """, new { key.WarehouseId, key.ProductId }).Select(layer => new LayerState(layer.IssueLedgerId, null,
                ScaleAmount(layer.InitialQuantity), ScaleAmount(layer.InitialValue),
                ScaleAmount(layer.RemainingQuantity), ScaleAmount(layer.RemainingValue), changed: false)).ToList();

    private void ValidateStartingState(BigInteger quantity, BigInteger value, CostBasis? basis, List<LayerState> layers)
    {
        if (!HasConsistentSign(quantity, value) || (quantity.Sign > 0 && basis != new CostBasis(quantity, value)) ||
            (quantity.Sign < 0 && basis is null) || layers.Any(layer => layer.RemainingQuantity > layer.InitialQuantity ||
                layer.RemainingValue.Sign < 0 || layer.RemainingValue > layer.InitialValue ||
                layer.RemainingValue != layer.InitialValue - Prorate(layer.InitialValue,
                    layer.InitialQuantity - layer.RemainingQuantity, layer.InitialQuantity)))
            throw InvalidState();
        var openQuantity = layers.Aggregate(BigInteger.Zero, (total, layer) => total + layer.RemainingQuantity);
        var openValue = layers.Aggregate(BigInteger.Zero, (total, layer) => total + layer.RemainingValue);
        if (openQuantity != BigInteger.Max(-quantity, BigInteger.Zero) || openValue != BigInteger.Max(-value, BigInteger.Zero))
            throw InvalidState();
    }

    internal static bool IsValidAcquisitionAmount(decimal amount) =>
        amount is >= 0m and <= MaxValue && decimal.Round(amount, 6) == amount;

    internal decimal CountAcquisitionAmount(decimal varianceQuantity, decimal onHand, decimal onHandValue, decimal? baseUnitCost)
    {
        if (varianceQuantity is <= 0m or > MaxQuantityOrCost || decimal.Round(varianceQuantity, 6) != varianceQuantity)
            throw InvalidState();
        ValidateCountBasis(onHand, onHandValue);

        var quantity = ScaleAmount(varianceQuantity);
        if (onHand > 0m)
            return ToValue(Prorate(ScaleAmount(onHandValue), quantity, ScaleAmount(onHand)));

        return ToValue(CostPricedReceipt(baseUnitCost, quantity).ValueDelta);
    }

    internal decimal CountAcquisitionUnitCost(decimal onHand, decimal onHandValue, decimal? baseUnitCost)
    {
        ValidateCountBasis(onHand, onHandValue);
        return ToQuantityOrCost(onHand > 0m
            ? RoundedUnitCost(new CostBasis(ScaleAmount(onHand), ScaleAmount(onHandValue)))
            : ReceiptUnitCost(baseUnitCost));
    }

    private void ValidateCountBasis(decimal onHand, decimal onHandValue)
    {
        if (onHand is < 0m or > MaxQuantityOrCost || decimal.Round(onHand, 6) != onHand ||
            !IsValidAcquisitionAmount(onHandValue) || (onHand == 0m && onHandValue != 0m))
            throw InvalidState();
    }

    private MovementCost CostReceipt(QuantityMovement movement, BigInteger qty, bool countVariance)
    {
        if (movement.AcquisitionAmount is decimal acquisitionAmount)
        {
            var value = ScaleAmount(acquisitionAmount);
            // The rounded amount for a count may imply an out-of-range unit cost when divided by a tiny variance.
            var cost = countVariance ? ReceiptUnitCost(movement.AcquisitionUnitCost) : RoundEven(value * (BigInteger)Scale, qty);
            return new(cost, value);
        }

        return CostPricedReceipt(movement.AcquisitionUnitCost, qty);
    }

    private MovementCost CostPricedReceipt(decimal? acquisitionUnitCost, BigInteger qty)
    {
        var cost = ReceiptUnitCost(acquisitionUnitCost);
        return new(cost, RoundEven(qty * cost, (BigInteger)Scale));
    }

    private BigInteger ReceiptUnitCost(decimal? acquisitionUnitCost)
    {
        if (acquisitionUnitCost is not decimal unitCost)
            throw Error(nameof(InventoryValuationTexts.InventoryAcquisitionCostRequired), InventoryValuationTexts.InventoryAcquisitionCostRequired);
        if (unitCost is < 0m or > MaxQuantityOrCost || decimal.Round(unitCost, 6) != unitCost)
            throw Error(nameof(InventoryValuationTexts.InvalidInventoryCostInput), InventoryValuationTexts.InvalidInventoryCostInput);

        return ScaleAmount(unitCost);
    }

    private MovementCost CostIssue(long issueLineId, BigInteger quantity, BigInteger value, BigInteger issueQty, CostBasis? basis,
        List<LayerState> layers, Queue<LayerState> openLayers)
    {
        if (basis is null)
            throw Error(nameof(InventoryValuationTexts.InventoryProvisionalCostUnavailable), InventoryValuationTexts.InventoryProvisionalCostUnavailable);

        var onHandUsed = BigInteger.Min(BigInteger.Max(quantity, BigInteger.Zero), issueQty);
        var usedValue = onHandUsed.Sign == 0 ? BigInteger.Zero : Prorate(value, onHandUsed, quantity);
        var deficitQty = issueQty - onHandUsed;
        if (deficitQty.Sign > 0)
        {
            var provisionalValue = Prorate(basis.Value, deficitQty, basis.Quantity);
            var layer = new LayerState(null, issueLineId, deficitQty, provisionalValue, deficitQty, provisionalValue, changed: true);
            layers.Add(layer);
            openLayers.Enqueue(layer);
            usedValue += provisionalValue;
        }

        return new(RoundedUnitCost(basis), -usedValue);
    }

    private BigInteger SettleReceipt(long receiptLineId, BigInteger receiptQuantity, BigInteger receiptValue,
        Queue<LayerState> openLayers, List<DeficitSettlement> settlements)
    {
        var coveredTotal = BigInteger.Zero;
        var receiptAllocated = BigInteger.Zero;
        var valueDelta = BigInteger.Zero;
        while (coveredTotal < receiptQuantity && openLayers.TryPeek(out var layer))
        {
            var covered = BigInteger.Min(layer.RemainingQuantity, receiptQuantity - coveredTotal);
            var provisionalValue = layer.Cover(covered);
            coveredTotal += covered;
            var receiptAllocatedAfter = Prorate(receiptValue, coveredTotal, receiptQuantity);
            var incomingValue = receiptAllocatedAfter - receiptAllocated;
            receiptAllocated = receiptAllocatedAfter;
            valueDelta += provisionalValue - incomingValue;
            settlements.Add(new(receiptLineId, layer.IssueLedgerId, layer.IssueLineId, ToQuantityOrCost(covered),
                ToValue(provisionalValue), ToValue(incomingValue)));
            if (layer.RemainingQuantity.IsZero)
                openLayers.Dequeue();
        }

        return valueDelta;
    }

    private MovementCost CostReturn(IDbConnection connection, string documentType, QuantityMovement movement, BigInteger delta,
        Dictionary<long, ReturnState> returnUsage)
    {
        var salesReturn = documentType == "SalesReturn";
        if (movement.OriginalLedgerId is not long originalLedgerId || movement.AcquisitionUnitCost is not null ||
            (salesReturn ? delta.Sign != 1 : delta.Sign != -1))
            throw InvalidReturn();

        if (!returnUsage.TryGetValue(originalLedgerId, out var state))
        {
            state = ReadReturn(connection, originalLedgerId, movement, salesReturn);
            returnUsage.Add(originalLedgerId, state);
        }

        var returnedQuantity = state.ReturnedQuantity + BigInteger.Abs(delta);
        if (returnedQuantity > state.OriginalQuantity)
            throw InvalidReturn();
        var returnedValue = Prorate(state.OriginalValue, returnedQuantity, state.OriginalQuantity);
        if (returnedValue < state.ReturnedValue)
            throw InvalidReturn();

        var movementValue = returnedValue - state.ReturnedValue;
        returnUsage[originalLedgerId] = state with { ReturnedQuantity = returnedQuantity, ReturnedValue = returnedValue };
        return new(state.UnitCost, salesReturn ? movementValue : -movementValue);
    }

    private ReturnState ReadReturn(IDbConnection connection, long originalLedgerId, QuantityMovement key, bool salesReturn)
    {
        var original = connection.Query<OriginalMovement>("""
            SELECT ledger.QuantityDelta, ledger.UnitCost, ledger.ValueDelta FROM dbo.InventoryLedger AS ledger
            WHERE ledger.Id = @originalLedgerId AND ledger.WarehouseId = @WarehouseId AND ledger.ProductId = @ProductId
                AND ledger.BaseUnitMeasureId = @BaseUnitMeasureId AND ledger.OriginalLedgerId IS NULL AND ledger.ReversesLedgerId IS NULL
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation AS reversal WHERE reversal.ReversesOperationId = ledger.OperationId);
            """, new { originalLedgerId, key.WarehouseId, key.ProductId, key.BaseUnitMeasureId }).SingleOrDefault();
        if (original is not { UnitCost: decimal originalCost, ValueDelta: decimal originalValue } || originalCost < 0m ||
            (salesReturn ? original.QuantityDelta >= 0m || originalValue > 0m : original.QuantityDelta <= 0m || originalValue < 0m))
            throw InvalidReturn();

        var usage = connection.Query<StoredReturnUsage>("""
            SELECT COALESCE(SUM(ABS(QuantityDelta)), 0) AS ReturnedQuantity, COALESCE(SUM(ABS(ValueDelta)), 0) AS ReturnedValue
            FROM dbo.InventoryLedger AS returned WHERE OriginalLedgerId = @originalLedgerId
                AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation AS reversal WHERE reversal.ReversesOperationId = returned.OperationId);
            """, new { originalLedgerId }).Single();
        return new(ScaleAmount(Math.Abs(original.QuantityDelta)), ScaleAmount(Math.Abs(originalValue)), ScaleAmount(originalCost),
            ScaleAmount(usage.ReturnedQuantity), ScaleAmount(usage.ReturnedValue));
    }

    private DeficitLayer ToLayer(LayerState layer) => new(layer.IssueLedgerId, layer.IssueLineId, ToQuantityOrCost(layer.InitialQuantity),
        ToValue(layer.InitialValue), ToQuantityOrCost(layer.RemainingQuantity), ToValue(layer.RemainingValue));

    private static bool HasConsistentSign(BigInteger quantity, BigInteger value) => value.IsZero || quantity.Sign == value.Sign;

    private static BigInteger ScaleAmount(decimal amount) => (BigInteger)(amount * Scale);

    private static BigInteger RoundedUnitCost(CostBasis basis) => RoundEven(basis.Value * (BigInteger)Scale, basis.Quantity);

    private static BigInteger Prorate(BigInteger totalValue, BigInteger partQuantity, BigInteger totalQuantity) =>
        partQuantity == totalQuantity ? totalValue : RoundEven(totalValue * partQuantity, totalQuantity);

    private static BigInteger RoundEven(BigInteger numerator, BigInteger positiveDenominator)
    {
        var quotient = BigInteger.DivRem(numerator, positiveDenominator, out var remainder);
        var twiceRemainder = BigInteger.Abs(remainder) * 2;
        if (twiceRemainder > positiveDenominator || (twiceRemainder == positiveDenominator && !quotient.IsEven))
            quotient += numerator.Sign;
        return quotient;
    }

    private decimal ToQuantityOrCost(BigInteger amount) => ToBoundedDecimal(amount, MaxScaledQuantityOrCost);

    private decimal ToValue(BigInteger amount) => ToBoundedDecimal(amount, MaxScaledValue);

    private decimal ToBoundedDecimal(BigInteger amount, BigInteger maximum)
    {
        if (BigInteger.Abs(amount) > maximum)
            throw Error(nameof(InventoryValuationTexts.InventoryValuationOverflow), InventoryValuationTexts.InventoryValuationOverflow);
        return (decimal)amount / Scale;
    }

    private ValidationError InvalidState() =>
        Error(nameof(InventoryValuationTexts.InventoryValuationStateInvalid), InventoryValuationTexts.InventoryValuationStateInvalid);

    private ValidationError InvalidReturn() => Error(nameof(InventoryValuationTexts.InvalidInventoryReturn), InventoryValuationTexts.InvalidInventoryReturn);

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(localizer));

    private sealed record CostBasis(BigInteger Quantity, BigInteger Value);
    private sealed record MovementCost(BigInteger UnitCost, BigInteger ValueDelta);
    private sealed record StoredLayer(long IssueLedgerId, decimal InitialQuantity, decimal InitialValue, decimal RemainingQuantity, decimal RemainingValue);
    private sealed record OriginalMovement(decimal QuantityDelta, decimal? UnitCost, decimal? ValueDelta);
    private sealed record StoredReturnUsage(decimal ReturnedQuantity, decimal ReturnedValue);
    private sealed record ReturnState(BigInteger OriginalQuantity, BigInteger OriginalValue, BigInteger UnitCost,
        BigInteger ReturnedQuantity, BigInteger ReturnedValue);

    private sealed class LayerState(long? issueLedgerId, long? issueLineId, BigInteger initialQuantity, BigInteger initialValue,
        BigInteger remainingQuantity, BigInteger remainingValue, bool changed)
    {
        internal long? IssueLedgerId { get; } = issueLedgerId;
        internal long? IssueLineId { get; } = issueLineId;
        internal BigInteger InitialQuantity { get; } = initialQuantity;
        internal BigInteger InitialValue { get; } = initialValue;
        internal BigInteger RemainingQuantity { get; private set; } = remainingQuantity;
        internal BigInteger RemainingValue { get; private set; } = remainingValue;
        internal bool Changed { get; private set; } = changed;

        internal BigInteger Cover(BigInteger covered)
        {
            var coveredAfter = InitialQuantity - RemainingQuantity + covered;
            var coveredValueAfter = Prorate(InitialValue, coveredAfter, InitialQuantity);
            var value = coveredValueAfter - (InitialValue - RemainingValue);
            RemainingQuantity -= covered;
            RemainingValue -= value;
            Changed = true;
            return value;
        }
    }
}

[NestedLocalTexts(Prefix = InventoryTexts.Prefix)]
internal static class InventoryValuationTexts
{
    public static readonly LocalText InventoryUnvaluedStock = "This stock has no opening valuation. Resolve its opening balance before posting.";
    public static readonly LocalText InventoryAcquisitionCostRequired = "Enter an acquisition unit cost for the receipt.";
    public static readonly LocalText InvalidInventoryCostInput = "Use a supported, exact acquisition cost only for an unlinked receipt.";
    public static readonly LocalText InventoryProvisionalCostUnavailable = "A negative adjustment requires a previously known positive-stock average cost.";
    public static readonly LocalText InventoryValuationOverflow = "The resulting inventory cost or value exceeds the supported range.";
    public static readonly LocalText InvalidInventoryReturn = "Return a valid quantity from a valued original movement for the same stock.";
    public static readonly LocalText InventoryReturnValuationConflict = "The original return cost would leave an inconsistent stock valuation.";
    public static readonly LocalText InventoryTransferIntoDeficit = "A transfer cannot move stock into a warehouse and product with an open deficit.";
    public static readonly LocalText InventoryValuationStateInvalid = "Inventory value and open deficits are inconsistent. Reconcile inventory before posting.";
}
