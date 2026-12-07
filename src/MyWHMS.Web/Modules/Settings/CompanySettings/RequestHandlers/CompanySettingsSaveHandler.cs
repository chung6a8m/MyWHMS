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

        var currencyAssigned = Row.IsAssigned(MyRow.Fields.BaseCurrency);
        var zoneAssigned = Row.IsAssigned(MyRow.Fields.BusinessTimeZone);
        if (currencyAssigned || zoneAssigned)
        {
            var connection = BusinessUnitOfWork.RequireActiveConnection(UnitOfWork);
            var company = InventoryMasterData.LockCompany(connection, changing: true);
            var currencyChanged = currencyAssigned && company.BaseCurrency != Row.BaseCurrency;
            var zoneChanged = zoneAssigned && company.BusinessTimeZone != Row.BusinessTimeZone;
            if ((currencyChanged || zoneChanged) && InventoryMasterData.HasCompanyHistory(connection))
            {
                if (currencyChanged)
                    throw new ValidationError(nameof(InventoryTexts.InventoryCurrencyLocked), nameof(Row.BaseCurrency),
                        InventoryTexts.InventoryCurrencyLocked.ToString(Localizer));
                throw new ValidationError(nameof(InventoryTexts.InventoryTimeZoneLocked), nameof(Row.BusinessTimeZone),
                    InventoryTexts.InventoryTimeZoneLocked.ToString(Localizer));
            }
        }

        return base.SetInternalFieldsAsync(cancellationToken);
    }
}
