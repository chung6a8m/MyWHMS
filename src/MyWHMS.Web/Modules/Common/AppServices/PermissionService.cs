using MyWHMS.Administration;

namespace MyWHMS.AppServices;

public class PermissionService(ITwoLevelCache cache,
    ISqlConnections sqlConnections,
    ITypeSource typeSource,
    IUserAccessor userAccessor,
    IRolePermissionService rolePermissions,
    DatabaseCapabilities capabilities,
    IHttpContextItemsAccessor? httpContextItemsAccessor = null,
    IOptions<PermissionServiceOptions>? options = null) :
    BasePermissionService<UserPermissionRow, UserRoleRow>(cache, sqlConnections, typeSource,
        userAccessor, rolePermissions, httpContextItemsAccessor, options)
{
    // the super admins come from the PermissionService:SuperAdmins setting, "admin" by default
    protected override bool HasPermissionKey(string permission) =>
        capabilities.IsPermissionAvailable(permission) && base.HasPermissionKey(permission);
}
