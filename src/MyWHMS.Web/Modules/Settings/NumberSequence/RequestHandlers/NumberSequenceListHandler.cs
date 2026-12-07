using MyRow = MyWHMS.Settings.NumberSequenceRow;

namespace MyWHMS.Settings;

public interface INumberSequenceListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class NumberSequenceListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    INumberSequenceListHandler
{
}
