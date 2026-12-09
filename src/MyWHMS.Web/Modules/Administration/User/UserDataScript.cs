namespace MyWHMS.Administration;

/// <summary>
/// This declares a dynamic script with key 'UserData' that will be available from client side.
/// </summary>
[DataScript("UserData", CacheDuration = -1, Permission = SpecialPermissionKeys.Public)]
public class UserDataScript(ITwoLevelCache cache, IPermissionService permissions,
    IPermissionKeyLister permissionKeyLister, IUserProvider userProvider,
    IOptions<PermissionServiceOptions> permissionOptions) : DataScript<ScriptUserDefinition>
{
    private readonly ITwoLevelCache cache = cache ?? throw new ArgumentNullException(nameof(cache));
    private readonly IPermissionService permissions = permissions ?? throw new ArgumentNullException(nameof(permissions));
    private readonly IPermissionKeyLister permissionKeyLister = permissionKeyLister ?? throw new ArgumentNullException(nameof(permissionKeyLister));
    private readonly IUserProvider userProvider = userProvider ?? throw new ArgumentNullException(nameof(userProvider));

    protected override ScriptUserDefinition GetData() => GetCurrentUserData();

    internal ScriptUserDefinition GetCurrentUserData()
    {
        var result = new ScriptUserDefinition();

        if (userProvider.GetUserDefinition() is not UserDefinition user)
        {
            result.Permissions = [];
            return result;
        }

        result.UserId = user.UserId;
        result.Username = user.Username;
        result.DisplayName = user.DisplayName;
        result.IsAdmin = permissionOptions?.Value?.IsSuperAdmin(user.Username) == true;

        var keys = cache.GetLocalStoreOnly("PermissionsUsedFromScript", TimeSpan.Zero, RoleRow.Fields.GenerationKey,
            () => permissionKeyLister.ListPermissionKeys(includeRoles: false).ToArray())!;
        result.Permissions = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var key in keys)
        {
            if (permissions.HasPermission(key))
                result.Permissions[key] = true;
        }

        return result;
    }
}
