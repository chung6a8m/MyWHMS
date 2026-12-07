using MyRow = MyWHMS.Settings.TaxRow;

namespace MyWHMS.Settings;

public interface ITaxDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class TaxDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    ITaxDeleteHandler
{
}
