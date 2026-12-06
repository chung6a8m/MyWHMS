using MyRow = MyWHMS.Administration.LanguageRow;

namespace MyWHMS.Administration;

public interface ILanguageDeleteHandler : IDeleteHandlerAsync<MyRow> { }

public class LanguageDeleteHandler(IRequestContext context)
    : DeleteRequestHandlerAsync<MyRow>(context), ILanguageDeleteHandler
{
}