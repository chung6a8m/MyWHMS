using MyRow = MyWHMS.Administration.RoleRow;

namespace MyWHMS.Administration;

public interface IRoleListHandler : IListHandlerAsync<MyRow> { }

public class RoleListHandler(IRequestContext context)
    : ListRequestHandlerAsync<MyRow>(context), IRoleListHandler
{
}