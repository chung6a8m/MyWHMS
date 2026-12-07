using MyRow = MyWHMS.MasterData.VendorRow;

namespace MyWHMS.MasterData;

public interface IVendorSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class VendorSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IVendorSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            Row.Number = DocumentNumberAllocator.Next(UnitOfWork, "Vendor", Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
