using MyWHMS.MasterData;
using MyRow = MyWHMS.Settings.TaxRow;

namespace MyWHMS.Settings;

public interface ITaxSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class TaxSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ITaxSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (IsCreate || Row.IsAssigned(MyRow.Fields.PercentageText))
            Row.Percentage = MasterDataValidation.ParseDecimal(Row.PercentageText,
                nameof(Row.PercentageText), 0m, 100m, 6, Localizer);

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
