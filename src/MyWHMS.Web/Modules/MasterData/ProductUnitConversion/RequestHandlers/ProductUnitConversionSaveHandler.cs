using MyRow = MyWHMS.MasterData.ProductUnitConversionRow;

namespace MyWHMS.MasterData;

public interface IProductUnitConversionSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class ProductUnitConversionSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IProductUnitConversionSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate && LockBaseUnit(Connection, Row.ProductId!.Value) == Row.UnitMeasureId)
        {
            throw new ValidationError("BaseUnitConversion", nameof(Row.UnitMeasureId),
                MasterDataValidation.BaseUnitConversion.ToString(Localizer));
        }

        if (IsCreate || Row.IsAssigned(MyRow.Fields.FactorText))
            Row.Factor = MasterDataValidation.ParseDecimal(Row.FactorText,
                nameof(Row.FactorText), 0.000000001m, 9999999999.999999999m, 9, Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }

    internal static int? LockBaseUnit(IDbConnection connection, int productId) =>
        connection.Query<int?>("SELECT BaseUnitMeasureId FROM dbo.Product WITH (UPDLOCK, HOLDLOCK) WHERE Id = @productId",
            new { productId }).SingleOrDefault();
}
