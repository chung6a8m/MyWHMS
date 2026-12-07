using MyRow = MyWHMS.MasterData.ProductUnitConversionRow;

namespace MyWHMS.MasterData;

public interface IProductUnitConversionListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class ProductUnitConversionListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IProductUnitConversionListHandler
{
}
