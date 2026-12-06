using MyRow = MyWHMS.Administration.LanguageRow;

namespace MyWHMS.Administration;

public interface ILanguageRetrieveHandler : IRetrieveHandlerAsync<MyRow> { }

public class LanguageRetrieveHandler(IRequestContext context)
    : RetrieveRequestHandlerAsync<MyRow>(context), ILanguageRetrieveHandler
{
}