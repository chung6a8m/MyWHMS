using MyRow = MyWHMS.Administration.RoleRow;

namespace MyWHMS.Administration;

public interface IRoleDeleteHandler : IDeleteHandlerAsync<MyRow> { }

public class RoleDeleteHandler(IRequestContext context)
    : DeleteRequestHandlerAsync<MyRow>(context), IRoleDeleteHandler
{
}