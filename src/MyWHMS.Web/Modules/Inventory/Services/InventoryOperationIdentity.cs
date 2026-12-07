using System.Data;

namespace MyWHMS.Inventory;

internal static class InventoryOperationIdentity
{
    internal static void Lock(IDbConnection connection, Guid operationId, ITextLocalizer localizer, bool shared = false) =>
        InventoryLocks.Acquire(connection, $"Inventory:Operation:{operationId:D}", localizer, shared);

    // Call under the operation lock, after authorizing the target. Conflict
    // detection needs only occupancy and does not disclose the owner's facts.
    internal static bool IsBound(IDbConnection connection, Guid operationId) => connection.Query<int>("""
        SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = @operationId
        UNION ALL SELECT 1 FROM dbo.StockCountAudit WHERE OperationId = @operationId AND VarianceDocumentId IS NULL;
        """, new { operationId }).Any();

    internal static void RejectAuditOnlyBinding(IDbConnection connection, Guid operationId, ITextLocalizer localizer)
    {
        if (connection.Query<int>("""
                SELECT 1 FROM dbo.StockCountAudit WHERE OperationId = @operationId AND VarianceDocumentId IS NULL;
                """, new { operationId }).Any())
            throw new ValidationError(nameof(InventoryTexts.InventoryReplayConflict), InventoryTexts.InventoryReplayConflict.ToString(localizer));
    }
}
