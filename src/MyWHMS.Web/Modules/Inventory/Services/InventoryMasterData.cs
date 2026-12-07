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

    internal sealed record ProductIdentity(int BaseUnitMeasureId, bool Physical);
    internal sealed record CompanyIdentity(string BaseCurrency, string BusinessTimeZone);
}
