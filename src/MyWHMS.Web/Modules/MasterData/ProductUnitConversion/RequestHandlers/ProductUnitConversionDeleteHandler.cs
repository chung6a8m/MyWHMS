using MyRow = MyWHMS.MasterData.ProductUnitConversionRow;

namespace MyWHMS.MasterData;

public interface IProductUnitConversionDeleteHandler : IDeleteHandlerAsync<MyRow, DeleteRequest, DeleteResponse> { }

public class ProductUnitConversionDeleteHandler(IRequestContext context) :
    DeleteRequestHandlerAsync<MyRow, DeleteRequest, DeleteResponse>(context),
    IProductUnitConversionDeleteHandler
{
}
