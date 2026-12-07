using MyRow = MyWHMS.Administration.UserRow;

namespace MyWHMS.Administration;

public interface IUserRetrieveHandler : IRetrieveHandlerAsync<MyRow> { }

public class UserRetrieveHandler(IRequestContext context)
    : RetrieveRequestHandlerAsync<MyRow>(context), IUserRetrieveHandler
{
}