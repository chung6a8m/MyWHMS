using MyRow = MyWHMS.MasterData.CustomerRow;

namespace MyWHMS.MasterData;

public interface ICustomerSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class CustomerSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ICustomerSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            Row.Number = DocumentNumberAllocator.Next(UnitOfWork, "Customer", Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
