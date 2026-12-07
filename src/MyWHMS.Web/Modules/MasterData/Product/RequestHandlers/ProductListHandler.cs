using MyRow = MyWHMS.MasterData.ProductRow;

namespace MyWHMS.MasterData;

using MyWHMS.Settings;

public interface IProductListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class ProductListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    IProductListHandler
{
    protected override async Task OnReturnAsync(CancellationToken cancellationToken = default)
    {
        await base.OnReturnAsync(cancellationToken);

        var displayField = MyRow.Fields.UnitPriceDisplay;
        if (!AllowSelectField(displayField) || !ShouldSelectField(displayField) ||
            !Response.Entities.Any(product => product.UnitPriceText != null))
            return;

        var settings = new CompanySettingsRow();
        var query = new SqlQuery().From(settings, out var fields)
            .Select(fields.BaseCurrency, fields.DisplayDecimals)
            .Where(fields.Id == 1);
        if (!await query.GetFirstAsync(Connection, cancellationToken))
            throw new InvalidOperationException("Company display settings are missing.");

        var format = $"N{settings.DisplayDecimals}";
        foreach (var product in Response.Entities)
        {
            if (product.UnitPriceText is not null)
            {
                var price = decimal.Parse(product.UnitPriceText, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture);
                product.UnitPriceDisplay = $"{price.ToString(format, CultureInfo.CurrentCulture)} {settings.BaseCurrency}";
            }
        }
    }
}
