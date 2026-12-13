using MyWHMS.Administration;

namespace MyWHMS.AppServices;

public class PermissionKeyLister(ITwoLevelCache cache, ITypeSource typeSource, DatabaseCapabilities capabilities)
    : BasePermissionKeyLister(cache, typeSource)
{
    public override IEnumerable<string> ListPermissionKeys(bool includeRoles) =>
        base.ListPermissionKeys(includeRoles).Where(capabilities.IsPermissionAvailable);

    protected override string GetCacheGroupKey()
    {
        return RoleRow.Fields.GenerationKey;
    }
}
