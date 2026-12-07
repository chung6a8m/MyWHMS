using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Inventory;

public sealed class NegativeStockPolicy(IRequestContext context)
{
    public const string ManagePermission = WarehousePermissionKeys.ManageNegativeStock;
    public const string DepletePermission = WarehousePermissionKeys.PostNegativeStock;
    internal const string AdjustmentDocumentType = "NegativeAdjustment";

    /// <summary>Changes a warehouse or exact product policy. A null value restores inheritance.</summary>
    public void Set(IUnitOfWork unitOfWork, int warehouseId, int? productId, bool? allowNegative, string reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        new WarehouseScope(context).RequireForWrite(unitOfWork, ManagePermission, warehouseId);
        var normalizedReason = NormalizeReason(reason);
        InventoryLocks.Acquire(connection, Resource(warehouseId), context.Localizer);

        if (productId is int item && (item <= 0 || InventoryMasterData.LockProduct(connection, item) is null))
            throw Error(nameof(NegativeStockTexts.InvalidNegativeStockProduct), NegativeStockTexts.InvalidNegativeStockProduct);

        var previousAllowNegative = connection.Query<bool?>("""
            SELECT AllowNegative FROM dbo.InventoryNegativePolicy
            WHERE WarehouseId = @warehouseId AND (ProductId = @productId OR (ProductId IS NULL AND @productId IS NULL));
            """, new { warehouseId, productId }).SingleOrDefault();
        if (previousAllowNegative == allowNegative)
            return;

        // WarehouseScope has already validated the active user and their warehouse grant.
        var actorUserId = int.Parse(context.User!.GetIdentifier()!, NumberStyles.None, CultureInfo.InvariantCulture);
        InventoryWrites.Atomic(connection, "InventoryNegativePolicySet", () => connection.Execute("""
                IF @allowNegative IS NULL
                    DELETE FROM dbo.InventoryNegativePolicy
                    WHERE WarehouseId = @warehouseId AND (ProductId = @productId OR (ProductId IS NULL AND @productId IS NULL));
                ELSE IF @previousAllowNegative IS NULL
                    INSERT dbo.InventoryNegativePolicy (WarehouseId, ProductId, AllowNegative)
                    VALUES (@warehouseId, @productId, @allowNegative);
                ELSE
                    UPDATE dbo.InventoryNegativePolicy SET AllowNegative = @allowNegative
                    WHERE WarehouseId = @warehouseId AND (ProductId = @productId OR (ProductId IS NULL AND @productId IS NULL));

                INSERT dbo.InventoryNegativePolicyAudit (WarehouseId, ProductId, PreviousAllowNegative, AllowNegative, Reason, ActorUserId)
                VALUES (@warehouseId, @productId, @previousAllowNegative, @allowNegative, @normalizedReason, @actorUserId);
                """, new { warehouseId, productId, previousAllowNegative, allowNegative, normalizedReason, actorUserId }));
    }

    internal static void LockForPosting(IDbConnection connection, IEnumerable<int> warehouseIds, ITextLocalizer? localizer = null)
    {
        foreach (var warehouseId in warehouseIds.Distinct().Order())
            InventoryLocks.Acquire(connection, Resource(warehouseId), localizer, shared: true);
    }

    /// <summary>Checks a deficit against the policy already locked by the authorized posting transaction.</summary>
    internal void RequireForDepletion(IUnitOfWork unitOfWork, int warehouseId, int productId, string documentType, string? reason)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        if (documentType != AdjustmentDocumentType || !IsAllowed(connection, warehouseId, productId))
            throw Error(nameof(InventoryTexts.InsufficientOnHand), InventoryTexts.InsufficientOnHand);

        context.Permissions.ValidatePermission(DepletePermission, context.Localizer);
        _ = NormalizeReason(reason);
    }

    internal string NormalizeReason(string? reason)
    {
        var normalized = reason?.Trim();
        if (normalized is not { Length: > 0 and <= 250 } || normalized.Any(char.IsControl))
            throw Error(nameof(NegativeStockTexts.InvalidNegativeStockReason), NegativeStockTexts.InvalidNegativeStockReason);
        return normalized;
    }

    private static bool IsAllowed(IDbConnection connection, int warehouseId, int productId) =>
        connection.Query<bool?>("""
            SELECT TOP (1) AllowNegative FROM dbo.InventoryNegativePolicy
            WHERE WarehouseId = @warehouseId AND (ProductId = @productId OR ProductId IS NULL)
            ORDER BY CASE WHEN ProductId IS NULL THEN 1 ELSE 0 END;
            """, new { warehouseId, productId }).SingleOrDefault() == true;

    private static string Resource(int warehouseId) => FormattableString.Invariant($"Inventory:NegativePolicy:{warehouseId}");

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(context.Localizer));
}

[NestedLocalTexts(Prefix = InventoryTexts.Prefix)]
internal static class NegativeStockTexts
{
    public static readonly LocalText InvalidNegativeStockProduct = "Select an existing product for the negative stock policy.";
    public static readonly LocalText InvalidNegativeStockReason = "Enter a negative stock reason of 250 characters or fewer, without control characters.";
}
