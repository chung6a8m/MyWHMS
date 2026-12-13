using MyWHMS.Common;
using MyRepository = MyWHMS.Administration.Repositories.RolePermissionRepository;
using MyRow = MyWHMS.Administration.RolePermissionRow;

namespace MyWHMS.Administration.Endpoints;

[Route("Services/Administration/RolePermission/[action]")]
[ConnectionKey(typeof(MyRow)), ServiceAuthorize(typeof(MyRow))]
public class RolePermissionEndpoint : BusinessServiceEndpoint
{
    [HttpPost, AuthorizeUpdate(typeof(MyRow))]
    public SaveResponse Update(IUnitOfWork uow, RolePermissionUpdateRequest request)
    {
        return new MyRepository(Context).Update(uow, request);
    }

    [HttpPost, AuthorizeList(typeof(MyRow))]
    public RolePermissionListResponse List(IDbConnection connection, RolePermissionListRequest request)
    {
        return new MyRepository(Context).List(connection, request);
    }
}
