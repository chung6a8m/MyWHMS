using MyRow = MyWHMS.MasterData.CustomerCategoryRow;

namespace MyWHMS.MasterData;

public interface ICustomerCategorySaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class CustomerCategorySaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ICustomerCategorySaveHandler
{
}
