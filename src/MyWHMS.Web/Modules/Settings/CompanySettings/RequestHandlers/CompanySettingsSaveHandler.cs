using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyRow = MyWHMS.Settings.CompanySettingsRow;

namespace MyWHMS.Settings;

public interface ICompanySettingsSaveHandler : ISaveHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse> { }

public class CompanySettingsSaveHandler(IRequestContext context) :
    SaveRequestHandlerAsync<MyRow, SaveRequest<MyRow>, SaveResponse>(context),
    ICompanySettingsSaveHandler
{
    protected override Task SetInternalFieldsAsync(CancellationToken cancellationToken = default)
    {
        if (Row.IsAssigned(MyRow.Fields.BaseCurrency))
        {
            var code = Row.BaseCurrency?.ToUpperInvariant();
            if (code is not { Length: 3 } || code.Any(character => character is < 'A' or > 'Z'))
                throw new ValidationError("CurrencyCode", nameof(Row.BaseCurrency),
                    MasterDataValidation.CurrencyCode.ToString(Localizer));

            var connection = BusinessUnitOfWork.RequireActiveConnection(UnitOfWork);
            if (InventoryMasterData.LockCurrency(connection, changing: true) != code &&
                InventoryMasterData.HasCompanyHistory(connection))
                throw new ValidationError(nameof(InventoryTexts.InventoryCurrencyLocked), nameof(Row.BaseCurrency),
                    InventoryTexts.InventoryCurrencyLocked.ToString(Localizer));

            Row.BaseCurrency = code;
        }

        if (Row.IsAssigned(MyRow.Fields.DisplayDecimals) && Row.DisplayDecimals is not (>= 0 and <= 6))
            throw new ValidationError("DisplayPrecision", nameof(Row.DisplayDecimals),
                MasterDataValidation.DisplayPrecision.ToString(Localizer));

        if (Row.IsAssigned(MyRow.Fields.BusinessTimeZone) &&
            !TimeZoneInfo.TryFindSystemTimeZoneById(Row.BusinessTimeZone!, out _))
        {
            throw new ValidationError("TimeZone", nameof(Row.BusinessTimeZone),
                MasterDataValidation.TimeZone.ToString(Localizer));
        }

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
