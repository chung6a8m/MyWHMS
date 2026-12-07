using System.Data;

namespace MyWHMS.Inventory;

internal static class InventoryMasterData
{
    internal static ProductIdentity? LockProduct(IDbConnection connection, int productId, bool changing = false)
    {
        // Both paths seek the same clustered key, even when a covering index exists.
        var sql = changing
            ? "SELECT BaseUnitMeasureId, Physical FROM dbo.Product WITH (XLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;"
            : "SELECT BaseUnitMeasureId, Physical FROM dbo.Product WITH (HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;";
        return connection.Query<ProductIdentity>(sql, new { productId }).SingleOrDefault();
    }

    internal static CompanyIdentity LockCompany(IDbConnection connection, bool changing = false)
    {
        var sql = changing
            ? "SELECT BaseCurrency, BusinessTimeZone FROM dbo.CompanySettings WITH (XLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = 1;"
            : "SELECT BaseCurrency, BusinessTimeZone FROM dbo.CompanySettings WITH (HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = 1;";
        return connection.Query<CompanyIdentity>(sql).Single();
    }

    internal static bool HasProductHistory(IDbConnection connection, int productId) =>
        connection.Query<int>("SELECT TOP (1) 1 FROM dbo.InventoryLedger WHERE ProductId = @productId;",
            new { productId }).Any();

    internal static bool HasCompanyHistory(IDbConnection connection) =>
        connection.Query<int>("SELECT TOP (1) 1 FROM dbo.InventoryOperation;").Any();

    internal static bool HasConfirmedLines(IDbConnection connection, int productId) =>
        connection.Query<int>("""
            SELECT TOP (1) 1 FROM dbo.InventoryDocumentLine AS line
            JOIN dbo.InventoryDocument AS document ON document.Id = line.DocumentId
            WHERE line.ProductId = @productId AND document.State = 2
            UNION ALL
            SELECT TOP (1) 1 FROM dbo.PurchaseOrderLine AS line
            JOIN dbo.PurchaseOrder AS purchaseOrder ON purchaseOrder.Id = line.PurchaseOrderId
            WHERE line.ProductId = @productId AND purchaseOrder.State = 2
            UNION ALL
            SELECT TOP (1) 1 FROM dbo.SalesOrderLine AS line
            JOIN dbo.SalesOrder AS salesOrder ON salesOrder.Id = line.SalesOrderId
            WHERE line.ProductId = @productId AND salesOrder.State = 2
            UNION ALL
            SELECT TOP (1) 1 FROM dbo.StockCountLine AS line
            JOIN dbo.StockCount AS stockCount ON stockCount.Id = line.CountId
            WHERE line.ProductId = @productId AND stockCount.State = 2;
            """, new { productId }).Any();

    internal static (DateTimeOffset Utc, DateTime BusinessDate) GetPostingTime(string businessTimeZone, TimeProvider? clock)
    {
        var utc = (clock ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(businessTimeZone);
        return (utc, TimeZoneInfo.ConvertTime(utc, zone).Date);
    }

    internal sealed record ProductIdentity(int BaseUnitMeasureId, bool Physical);
    internal sealed record CompanyIdentity(string BaseCurrency, string BusinessTimeZone);
}
