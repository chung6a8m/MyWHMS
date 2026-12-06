using MyRow = MyWHMS.Administration.LanguageRow;

namespace MyWHMS.Administration;

public interface ILanguageListHandler : IListHandlerAsync<MyRow> { }

public class LanguageListHandler(IRequestContext context)
    : ListRequestHandlerAsync<MyRow>(context), ILanguageListHandler
{
}