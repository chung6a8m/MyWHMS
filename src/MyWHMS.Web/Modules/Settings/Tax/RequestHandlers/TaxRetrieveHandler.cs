using MyRow = MyWHMS.Settings.TaxRow;

namespace MyWHMS.Settings;

public interface ITaxRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class TaxRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ITaxRetrieveHandler
{
}
