using MyRow = MyWHMS.MasterData.ProductRow;

namespace MyWHMS.MasterData;

public interface IProductSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class ProductSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    IProductSaveHandler
{
    protected override Task ValidateRequestAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate && !Row.IsAssigned(MyRow.Fields.Physical))
            Row.Physical = true;

        return base.ValidateRequestAsync(cancellationToken);
    }

    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate)
            Row.Number = DocumentNumberAllocator.Next(UnitOfWork, "Product", Localizer);

        if (Row.IsAssigned(MyRow.Fields.UnitPriceText))
            Row.UnitPrice = MasterDataValidation.ParseDecimal(Row.UnitPriceText,
                nameof(Row.UnitPriceText), 0m, 9999999999999.999999m, 6, Localizer);
        else if (IsCreate)
            Row.UnitPrice = 0m;

        // Alternate-unit edits take this same lock before checking the product.
        if (IsUpdate && Row.IsAssigned(MyRow.Fields.BaseUnitMeasureId))
        {
            var productId = Old.Id!.Value;
            var currentBaseUnit = ProductUnitConfiguration.LockBaseUnitForChange(UnitOfWork, productId);
            if (currentBaseUnit != Row.BaseUnitMeasureId && Connection.Query<int>(
                "SELECT TOP (1) Id FROM dbo.ProductUnitConversion WHERE ProductId = @productId",
                new { productId }).Any())
            {
                throw new ValidationError("BaseUnitChange", nameof(Row.BaseUnitMeasureId),
                    MasterDataValidation.BaseUnitChange.ToString(Localizer));
            }
        }

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
