using MyWHMS.Common;

namespace MyWHMS.WarehouseSecurity;

public sealed class WarehouseScope(IRequestContext context)
{
    private const string ReadGrantTables = """
        FROM dbo.UserWarehouseGrant AS scopeGrant
        INNER JOIN dbo.Users AS scopeUser ON scopeUser.UserId = scopeGrant.UserId
        """;
    private const string ReadGrantPredicate = """
        scopeUser.IsActive = 1 AND (scopeGrant.AllWarehouses = 1 OR scopeGrant.WarehouseId = scopeWarehouse.Id)
        """;

    internal const string ReadableWarehousesSql = $"""
        SELECT scopeWarehouse.Id, scopeWarehouse.Name
        FROM dbo.Warehouse AS scopeWarehouse
        WHERE EXISTS (
            SELECT 1
            {ReadGrantTables}
            WHERE scopeGrant.UserId = @ScopeUserId AND {ReadGrantPredicate}
        )
        """;

    internal int? ReadQueryUserId(string permission)
    {
        context.Permissions.ValidatePermission(permission, context.Localizer);
        return CurrentUserId();
    }

    /// <summary>
    /// Limits a server query to existing warehouses granted to the active user.
    /// The endpoint or handler must authorize its own action.
    /// </summary>
    public BaseCriteria Filter(Field warehouseId)
    {
        ArgumentNullException.ThrowIfNull(warehouseId);
        var userId = CurrentUserId();
        if (userId is null)
            return Criteria.False;

        // The reference is fixed server-side row metadata. ValueCriteria binds the user ID
        // on the outer query and avoids loading a list of granted warehouse IDs.
        return new ValueCriteria(userId.Value).In(new Criteria($"""
            (
                SELECT scopeGrant.UserId
                {ReadGrantTables}
                INNER JOIN dbo.Warehouse AS scopeWarehouse ON scopeWarehouse.Id = {warehouseId.Expression}
                WHERE {ReadGrantPredicate}
            )
            """));
    }

    /// <summary>
    /// Authorizes a business write affecting every existing warehouse in the intent.
    /// The caller must use the same unit of work for the write.
    /// </summary>
    public void RequireForWrite(IUnitOfWork unitOfWork, string permission, params int[] warehouseIds)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var userId = RequireUser(permission);
        if (warehouseIds is not { Length: > 0 } || warehouseIds.Any(id => id <= 0))
            throw ScopeDenied();

        foreach (var warehouseId in warehouseIds.Distinct().Order())
        {
            RequireWarehouse(connection, userId, warehouseId, changingWarehouse: false);
        }
    }

    /// <summary>
    /// Authorizes a business write that requires an explicit all-warehouses grant,
    /// such as creating a warehouse before its ID exists.
    /// </summary>
    public void RequireAllForWrite(IUnitOfWork unitOfWork, string permission)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var userId = RequireUser(permission);
        if (!HasScope(connection, userId, warehouseId: null))
            throw ScopeDenied();
    }

    internal void RequireForWarehouseChange(IUnitOfWork unitOfWork, string permission, int warehouseId)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        var userId = RequireUser(permission);
        if (warehouseId <= 0)
            throw ScopeDenied();
        RequireWarehouse(connection, userId, warehouseId, changingWarehouse: true);
    }

    private void RequireWarehouse(IDbConnection connection, int userId, int warehouseId, bool changingWarehouse)
    {
        // Direct updates and deletes will modify this row, so reserve an update lock up
        // front. Other warehouse-scoped writes only need the referenced warehouse to persist.
        var sql = changingWarehouse
            ? "SELECT 1 FROM dbo.Warehouse WITH (UPDLOCK, HOLDLOCK) WHERE Id = @WarehouseId;"
            : "SELECT 1 FROM dbo.Warehouse WITH (HOLDLOCK) WHERE Id = @WarehouseId;";
        if (SqlHelper.ExecuteScalar(connection, sql,
                new Dictionary<string, object?> { ["@WarehouseId"] = warehouseId }) is not 1 ||
            !HasScope(connection, userId, warehouseId))
            throw ScopeDenied();
    }

    private int RequireUser(string permission)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(permission);
        context.Permissions.ValidatePermission(permission, context.Localizer);
        return CurrentUserId() ?? throw ScopeDenied();
    }

    private int? CurrentUserId()
    {
        var user = context.User;
        return user.IsLoggedIn() &&
            int.TryParse(user.GetIdentifier(), NumberStyles.None, CultureInfo.InvariantCulture, out var userId) &&
            userId > 0 ? userId : null;
    }

    private ValidationError ScopeDenied() => new("WarehouseScopeDenied",
        WarehouseScopeTexts.WarehouseScopeDenied.ToString(context.Localizer));

    private static bool HasScope(IDbConnection connection, int userId, int? warehouseId)
    {
        // These shared locks keep the authorizing grant and the active account in place
        // until the caller commits or rolls back.
        const string sql = """
            SELECT TOP (1) 1
            FROM dbo.Users AS scopeUser WITH (HOLDLOCK)
            INNER JOIN dbo.UserWarehouseGrant AS scopeGrant WITH (HOLDLOCK)
                ON scopeGrant.UserId = scopeUser.UserId
            WHERE scopeUser.UserId = @UserId AND scopeUser.IsActive = 1
                AND (scopeGrant.AllWarehouses = 1 OR scopeGrant.WarehouseId = @WarehouseId);
            """;
        return SqlHelper.ExecuteScalar(connection, sql, new Dictionary<string, object?>
        {
            ["@UserId"] = userId,
            ["@WarehouseId"] = warehouseId
        }) is 1;
    }
}

[NestedLocalTexts(Prefix = "WHMS.WarehouseSecurity.")]
internal static class WarehouseScopeTexts
{
    public static readonly LocalText WarehouseScopeDenied = "You do not have access to the requested warehouse scope.";
}
