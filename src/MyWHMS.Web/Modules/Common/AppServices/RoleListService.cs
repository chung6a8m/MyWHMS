using MyRow = MyWHMS.Administration.RoleRow;

namespace MyWHMS.AppServices;

/// <summary>
/// Lists the roles, e.g. for the editors that pick roles.
/// </summary>
public class RoleListService(ISqlConnections sqlConnections) : BaseRoleListService<MyRow>(sqlConnections)
{
}
