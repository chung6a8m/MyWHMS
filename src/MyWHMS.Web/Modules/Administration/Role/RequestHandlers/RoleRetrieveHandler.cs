using MyRow = MyWHMS.Administration.RoleRow;

namespace MyWHMS.Administration;

public interface IRoleRetrieveHandler : IRetrieveHandlerAsync<MyRow> { }
public class RoleRetrieveHandler(IRequestContext context)
    : RetrieveRequestHandlerAsync<MyRow>(context), IRoleRetrieveHandler
{
}