using MyRow = MyWHMS.MasterData.VendorContactRow;

namespace MyWHMS.MasterData;

public interface IVendorContactSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class VendorContactSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IVendorContactSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            Row.Number = DocumentNumberAllocator.Next(UnitOfWork, "VendorContact", Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
