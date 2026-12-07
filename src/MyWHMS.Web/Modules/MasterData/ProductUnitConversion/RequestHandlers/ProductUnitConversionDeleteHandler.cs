using MyRow = MyWHMS.MasterData.ProductUnitConversionRow;

namespace MyWHMS.MasterData;

public interface IProductUnitConversionDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class ProductUnitConversionDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IProductUnitConversionDeleteHandler
{
    protected override Task OnBeforeDeleteAsync(CancellationToken cancellationToken = default)
    {
        ProductUnitConfiguration.LockBaseUnitForChange(UnitOfWork, Row.ProductId!.Value);
        return base.OnBeforeDeleteAsync(cancellationToken);
    }
}
