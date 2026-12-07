using MyRow = MyWHMS.Settings.NumberSequenceRow;

namespace MyWHMS.Settings;

public interface INumberSequenceRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class NumberSequenceRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    INumberSequenceRetrieveHandler
{
}
