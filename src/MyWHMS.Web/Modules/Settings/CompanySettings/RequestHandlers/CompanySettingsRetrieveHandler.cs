using MyRow = MyWHMS.Settings.CompanySettingsRow;

namespace MyWHMS.Settings;

public interface ICompanySettingsRetrieveHandler : IRetrieveHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>> { }

public class CompanySettingsRetrieveHandler(IRequestContext context) :
    RetrieveRequestHandlerAsync<MyRow, RetrieveRequest, RetrieveResponse<MyRow>>(context),
    ICompanySettingsRetrieveHandler
{
}
