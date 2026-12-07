using MyRow = MyWHMS.MasterData.CustomerGroupRow;

namespace MyWHMS.MasterData;

public interface ICustomerGroupSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class CustomerGroupSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ICustomerGroupSaveHandler
{
}
