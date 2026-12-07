using MyRow = MyWHMS.Settings.CompanySettingsRow;

namespace MyWHMS.Settings;

public interface ICompanySettingsListHandler : IListHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>> { }

public class CompanySettingsListHandler(IRequestContext context) :
    ListRequestHandlerAsync<MyRow, ListRequest, ListResponse<MyRow>>(context),
    ICompanySettingsListHandler
{
}
