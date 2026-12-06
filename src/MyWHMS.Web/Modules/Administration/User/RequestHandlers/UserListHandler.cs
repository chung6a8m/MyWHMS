using MyRow = MyWHMS.Administration.UserRow;

namespace MyWHMS.Administration;

public interface IUserListHandler : IListHandlerAsync<MyRow, UserListRequest, ListResponse<MyRow>> { }

public class UserListHandler(IRequestContext context)
    : ListRequestHandlerAsync<MyRow, UserListRequest, ListResponse<MyRow>>(context), IUserListHandler
{
}
