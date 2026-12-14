using MyWHMS.Common;
using MyWHMS.Inventory;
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

        if (IsUpdate && (Row.IsAssigned(MyRow.Fields.BaseUnitMeasureId) || Row.IsAssigned(MyRow.Fields.Physical)))
        {
            var productId = Old.Id!.Value;
            var connection = BusinessUnitOfWork.RequireActiveConnection(UnitOfWork);
            var current = InventoryMasterData.LockProduct(connection, productId, changing: true);
            var baseUnitChanged = Row.IsAssigned(MyRow.Fields.BaseUnitMeasureId) &&
                current?.BaseUnitMeasureId != Row.BaseUnitMeasureId;
            var physicalChanged = Row.IsAssigned(MyRow.Fields.Physical) && current?.Physical != Row.Physical;
            if ((baseUnitChanged || physicalChanged) && InventoryMasterData.HasProductHistory(connection, productId))
            {
                if (baseUnitChanged)
                    throw new ValidationError(nameof(InventoryTexts.InventoryBaseUnitLocked), nameof(Row.BaseUnitMeasureId),
                        InventoryTexts.InventoryBaseUnitLocked.ToString(Localizer));
                throw new ValidationError(nameof(InventoryTexts.InventoryPhysicalLocked), nameof(Row.Physical),
                    InventoryTexts.InventoryPhysicalLocked.ToString(Localizer));
            }

            if (baseUnitChanged && InventoryMasterData.HasConfirmedLines(connection, productId))
                throw new ValidationError(nameof(InventoryTexts.InventoryBaseUnitLocked), nameof(Row.BaseUnitMeasureId),
                    InventoryTexts.InventoryBaseUnitLocked.ToString(Localizer));

            // Alternate-unit edits lock this same product before checking conversions.
            if (baseUnitChanged && connection.Query<int>(
                connection.GetDialect().ServerType == "Postgres"
                    ? "SELECT \"Id\" FROM dbo.\"ProductUnitConversion\" WHERE \"ProductId\" = @productId LIMIT 1"
                    : "SELECT TOP (1) Id FROM dbo.ProductUnitConversion WHERE ProductId = @productId",
                new { productId }).Any())
            {
                throw new ValidationError("BaseUnitChange", nameof(Row.BaseUnitMeasureId),
                    MasterDataValidation.BaseUnitChange.ToString(Localizer));
            }
        }

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
