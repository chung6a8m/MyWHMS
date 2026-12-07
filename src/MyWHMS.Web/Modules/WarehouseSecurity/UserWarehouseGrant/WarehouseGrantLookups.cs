using MyWHMS.Administration;
using MyWHMS.MasterData;

namespace MyWHMS.WarehouseSecurity;

[LookupScript("WarehouseSecurity.ScopeWarehouse", Permission = WarehousePermissionKeys.ManageScope)]
public sealed class ScopeWarehouseLookup(ISqlConnections sqlConnections) : RowLookupScript<WarehouseRow>(sqlConnections)
{
}

[LookupScript("WarehouseSecurity.ScopeUser", Permission = WarehousePermissionKeys.ManageScope)]
public sealed class ScopeUserLookup(ISqlConnections sqlConnections) : RowLookupScript<UserRow>(sqlConnections)
{
    protected override void PrepareQuery(SqlQuery query)
    {
        query.Select(UserRow.Fields.UserId).Select(UserRow.Fields.Username);
    }
}
