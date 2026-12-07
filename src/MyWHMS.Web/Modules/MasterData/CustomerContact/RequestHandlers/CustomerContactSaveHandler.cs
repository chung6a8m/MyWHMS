using MyRow = MyWHMS.MasterData.CustomerContactRow;

namespace MyWHMS.MasterData;

public interface ICustomerContactSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class CustomerContactSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ICustomerContactSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            Row.Number = DocumentNumberAllocator.Next(UnitOfWork, "CustomerContact", Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
