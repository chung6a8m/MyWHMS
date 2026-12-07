using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public sealed record QuantityPost(Guid OperationId, string DocumentType, long DocumentId,
    DateOnly BusinessDate, IReadOnlyList<QuantityMovement> Movements);

public sealed record QuantityMovement(long LineId, int WarehouseId, int ProductId,
    int BaseUnitMeasureId, decimal QuantityDelta);

public sealed record QuantityPostResult(Guid OperationId, bool Replayed);

/// <summary>Appends quantity movements and updates their balance in the caller's transaction.</summary>
public sealed class QuantityPosting(IRequestContext context)
{
    private const decimal MaxQuantity = 9999999999999.999999m;

    public QuantityPostResult Post(IUnitOfWork unitOfWork, QuantityPost request)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ArgumentNullException.ThrowIfNull(request);
        var movements = request.Movements?.ToArray();
        ValidateRequest(request, movements);
        var orderedLines = movements!.OrderBy(x => x.LineId).ToArray();
        var requestedWarehouses = orderedLines.Select(x => x.WarehouseId).Distinct().ToArray();
        var scope = new WarehouseScope(context);
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, requestedWarehouses);

        Lock(connection, $"Inventory:Operation:{request.OperationId:D}");
        Lock(connection, FormattableString.Invariant($"Inventory:Document:{request.DocumentType}:{request.DocumentId}"));
        if (VerifyReplay(unitOfWork, scope, request, orderedLines, requestedWarehouses))
            return new(request.OperationId, Replayed: true);

        var currency = InventoryMasterData.LockCurrency(connection);
        foreach (var product in orderedLines.GroupBy(x => x.ProductId).OrderBy(x => x.Key))
        {
            var identity = InventoryMasterData.LockProduct(connection, product.Key);
            if (identity is not { Physical: true })
                throw Error(nameof(InventoryTexts.ProductNotPhysical), InventoryTexts.ProductNotPhysical);
            if (product.Any(x => x.BaseUnitMeasureId != identity.BaseUnitMeasureId))
                throw Error(nameof(InventoryTexts.InventoryBaseUnitMismatch), InventoryTexts.InventoryBaseUnitMismatch);
        }

        var balances = CalculateBalances(connection, orderedLines);
        Persist(connection, request, currency, orderedLines, balances);
        return new(request.OperationId, Replayed: false);
    }

    private void ValidateRequest(QuantityPost request, QuantityMovement[]? movements)
    {
        if (request.OperationId == Guid.Empty || request.DocumentId <= 0 || request.BusinessDate == default ||
            request.DocumentType is not { Length: > 0 and <= 40 } ||
            request.DocumentType.Any(x => !char.IsAsciiLetterOrDigit(x) && x is not ('-' or '_')) ||
            movements is not { Length: > 0 } || movements.Any(x => x is null || x.LineId <= 0 ||
                x.WarehouseId <= 0 || x.ProductId <= 0 || x.BaseUnitMeasureId <= 0 ||
                x.QuantityDelta is < -MaxQuantity or > MaxQuantity or 0 ||
                decimal.Round(x.QuantityDelta, 6) != x.QuantityDelta) ||
            movements.Select(x => x.LineId).Distinct().Count() != movements.Length)
        {
            throw Error(nameof(InventoryTexts.InvalidQuantityPost), InventoryTexts.InvalidQuantityPost);
        }
    }

    private void Lock(IDbConnection connection, string resource)
    {
        const string sql = """
            DECLARE @result int;
            EXEC @result = sys.sp_getapplock @Resource = @resource, @LockMode = 'Exclusive',
                @LockOwner = 'Transaction', @LockTimeout = 10000;
            SELECT @result;
            """;
        if (connection.Query<int>(sql, new { resource }).Single() < 0)
            throw Error(nameof(InventoryTexts.InventoryBusy), InventoryTexts.InventoryBusy);
    }

    private bool VerifyReplay(IUnitOfWork unitOfWork, WarehouseScope scope, QuantityPost request,
        QuantityMovement[] orderedLines, int[] requestedWarehouses)
    {
        var connection = unitOfWork.Connection;
        var existing = connection.Query<StoredOperation>("""
            SELECT OperationId, DocumentType, DocumentId, BusinessDate FROM dbo.InventoryOperation
            WHERE OperationId = @OperationId
            UNION
            SELECT OperationId, DocumentType, DocumentId, BusinessDate FROM dbo.InventoryOperation
            WHERE DocumentType = CAST(@DocumentType AS varchar(40)) AND DocumentId = @DocumentId;
            """, new { request.OperationId, request.DocumentType, request.DocumentId }).ToArray();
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

        if (existing.Length != 1 || existing[0] != new StoredOperation(request.OperationId,
                request.DocumentType, request.DocumentId, request.BusinessDate.ToDateTime(TimeOnly.MinValue)))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);

        var storedLines = connection.Query<QuantityMovement>("""
            SELECT LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta
            FROM dbo.InventoryLedger WHERE OperationId = @OperationId ORDER BY LineId;
            """, new { request.OperationId });
        if (!storedLines.SequenceEqual(orderedLines))
            throw Error(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict);
        return true;
    }

    private List<Balance> CalculateBalances(IDbConnection connection, QuantityMovement[] orderedLines)
    {
        var balances = new List<Balance>();
        var groups = orderedLines.GroupBy(x => (x.WarehouseId, x.ProductId))
            .OrderBy(group => group.Key.WarehouseId).ThenBy(group => group.Key.ProductId);
        foreach (var group in groups)
        {
            var key = group.Key;
            // This lock also serializes creation when the balance row does not exist.
            Lock(connection, FormattableString.Invariant($"Inventory:Balance:{key.WarehouseId}:{key.ProductId}"));
            var current = connection.Query<decimal?>("""
                SELECT OnHandQuantity FROM dbo.InventoryBalance
                WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                """, new { key.WarehouseId, key.ProductId }).SingleOrDefault();
            var quantity = current.GetValueOrDefault();
            foreach (var movement in group)
            {
                quantity += movement.QuantityDelta;
                if (quantity < 0)
                    throw Error(nameof(InventoryTexts.InsufficientOnHand), InventoryTexts.InsufficientOnHand);
                if (quantity > MaxQuantity)
                    throw Error(nameof(InventoryTexts.InventoryQuantityOverflow), InventoryTexts.InventoryQuantityOverflow);
            }
            balances.Add(new(key.WarehouseId, key.ProductId, group.First().BaseUnitMeasureId,
                quantity, current.HasValue));
        }
        return balances;
    }

    private static void Persist(IDbConnection connection, QuantityPost request, string baseCurrency,
        QuantityMovement[] orderedLines, List<Balance> balances)
    {
        connection.Execute("SAVE TRANSACTION InventoryQuantityPost;");
        try
        {
            connection.Execute("""
                INSERT dbo.InventoryOperation (OperationId, DocumentType, DocumentId, BusinessDate, BaseCurrency)
                VALUES (@OperationId, @DocumentType, @DocumentId, @BusinessDate, @baseCurrency);
                """, new { request.OperationId, request.DocumentType, request.DocumentId,
                    BusinessDate = request.BusinessDate.ToDateTime(TimeOnly.MinValue), baseCurrency });

            foreach (var movement in orderedLines)
            {
                connection.Execute("""
                    INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta)
                    VALUES (@OperationId, @LineId, @WarehouseId, @ProductId, @BaseUnitMeasureId, @QuantityDelta);
                    """, new { request.OperationId, movement.LineId, movement.WarehouseId, movement.ProductId,
                        movement.BaseUnitMeasureId, movement.QuantityDelta });
            }

            foreach (var balance in balances)
            {
                var sql = balance.Exists
                    ? """
                        UPDATE dbo.InventoryBalance SET OnHandQuantity = @Quantity
                        WHERE WarehouseId = @WarehouseId AND ProductId = @ProductId;
                        """
                    : """
                        INSERT dbo.InventoryBalance (WarehouseId, ProductId, BaseUnitMeasureId, OnHandQuantity)
                        VALUES (@WarehouseId, @ProductId, @BaseUnitMeasureId, @Quantity);
                        """;
                connection.Execute(sql, balance);
            }
        }
        catch
        {
            // A committable caller transaction must not retain part of this posting.
            // A doomed transaction can only be rolled back by its owner.
            if (connection.State == ConnectionState.Open && connection.GetCurrentActualTransaction()?.Connection is not null)
            {
                connection.Execute("IF XACT_STATE() = 1 ROLLBACK TRANSACTION InventoryQuantityPost;");
            }
            throw;
        }
    }

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));

    private sealed record StoredOperation(Guid OperationId, string DocumentType, long DocumentId, DateTime BusinessDate);

    private sealed record Balance(int WarehouseId, int ProductId, int BaseUnitMeasureId, decimal Quantity, bool Exists);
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
    public static readonly LocalText InventoryBaseUnitLocked = "Inventory history fixes this product's base unit of measure.";
    public static readonly LocalText InventoryPhysicalLocked = "Inventory history fixes this product's physical eligibility.";
    public static readonly LocalText InventoryCurrencyLocked = "Inventory history fixes the company's base currency.";
}
