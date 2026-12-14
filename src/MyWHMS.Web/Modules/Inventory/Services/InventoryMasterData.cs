using System.Data;
using MyWHMS.AppServices;
using MyWHMS.MasterData;

namespace MyWHMS.Inventory;

internal static class InventoryMasterData
{
    internal static ProductIdentity? LockProduct(IDbConnection connection, int productId, bool changing = false)
    {
        ProductUnitConfiguration.RequireReadCommitted(connection);
        // SQL Server paths keep seeking the same clustered key, even when a covering index exists.
        var sql = connection.GetDialect().ServerType == "Postgres"
            ? changing
                ? "SELECT \"BaseUnitMeasureId\", \"Physical\" FROM dbo.\"Product\" WHERE \"Id\" = @productId FOR UPDATE;"
                : "SELECT \"BaseUnitMeasureId\", \"Physical\" FROM dbo.\"Product\" WHERE \"Id\" = @productId FOR SHARE;"
            : changing
                ? "SELECT BaseUnitMeasureId, Physical FROM dbo.Product WITH (XLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;"
                : "SELECT BaseUnitMeasureId, Physical FROM dbo.Product WITH (HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;";
        return connection.Query<ProductIdentity>(sql, new { productId }).SingleOrDefault();
    }

    internal static CompanyIdentity LockCompany(IDbConnection connection, bool changing = false)
    {
        ProductUnitConfiguration.RequireReadCommitted(connection);
        var sql = connection.GetDialect().ServerType == "Postgres"
            ? changing
                ? "SELECT \"BaseCurrency\", \"BusinessTimeZone\" FROM dbo.\"CompanySettings\" WHERE \"Id\" = 1 FOR UPDATE;"
                : "SELECT \"BaseCurrency\", \"BusinessTimeZone\" FROM dbo.\"CompanySettings\" WHERE \"Id\" = 1 FOR SHARE;"
            : changing
                ? "SELECT BaseCurrency, BusinessTimeZone FROM dbo.CompanySettings WITH (XLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = 1;"
                : "SELECT BaseCurrency, BusinessTimeZone FROM dbo.CompanySettings WITH (HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = 1;";
        return connection.Query<CompanyIdentity>(sql).Single();
    }

    internal static bool HasProductHistory(IDbConnection connection, int productId)
    {
        if (connection.GetDialect().ServerType == "Postgres")
        {
            ProductUnitConfiguration.RequireReadCommitted(connection);
            PostgresSchemaContract.RequireCatalogStage(connection);
            return false;
        }
        return connection.Query<int>("SELECT TOP (1) 1 FROM dbo.InventoryLedger WHERE ProductId = @productId;",
            new { productId }).Any();
    }

    internal static bool HasCompanyHistory(IDbConnection connection)
    {
        if (connection.GetDialect().ServerType == "Postgres")
        {
            ProductUnitConfiguration.RequireReadCommitted(connection);
            PostgresSchemaContract.RequireCatalogStage(connection);
            return false;
        }
        return connection.Query<int>("SELECT TOP (1) 1 FROM dbo.InventoryOperation;").Any();
    }

    internal static bool HasConfirmedLines(IDbConnection connection, int productId)
    {
        if (connection.GetDialect().ServerType == "Postgres")
        {
            ProductUnitConfiguration.RequireReadCommitted(connection);
            PostgresSchemaContract.RequireCatalogStage(connection);
            return false;
        }
        return connection.Query<int>("""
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
    }

    internal static (DateTimeOffset Utc, DateTime BusinessDate) GetPostingTime(string businessTimeZone, TimeProvider? clock)
    {
        var utc = (clock ?? TimeProvider.System).GetUtcNow().ToUniversalTime();
        var zone = TimeZoneInfo.FindSystemTimeZoneById(businessTimeZone);
        return (utc, TimeZoneInfo.ConvertTime(utc, zone).Date);
    }

    internal sealed record ProductIdentity(int BaseUnitMeasureId, bool Physical);
    internal sealed record CompanyIdentity(string BaseCurrency, string BusinessTimeZone);
}
