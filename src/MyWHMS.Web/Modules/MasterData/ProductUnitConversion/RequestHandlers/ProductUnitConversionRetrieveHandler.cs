using MyRow = MyWHMS.MasterData.ProductUnitConversionRow;

namespace MyWHMS.MasterData;

public interface IProductUnitConversionRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class ProductUnitConversionRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    IProductUnitConversionRetrieveHandler
{
}
