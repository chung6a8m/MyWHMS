using System.Data;
using MyWHMS.Common;
using Serenity.Reporting;

namespace MyWHMS.Todo.Endpoints;

[Route("Services/Todo/PersonalTodo/[action]")]
[ConnectionKey("Default"), ServiceAuthorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class PersonalTodoEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly PersonalTodos todos = new(context);

    [HttpPost]
    public ListResponse<PersonalTodoSummary> List(IDbConnection connection, ListRequest request) =>
        todos.List(connection, request);

    [HttpPost]
    public PersonalTodoDetails Retrieve(IUnitOfWork uow, PersonalTodoRequest request) =>
        todos.Retrieve(uow, request.Id);

    [HttpPost]
    public FileContentResult Export(IUnitOfWork uow, PersonalTodoRequest request, [FromServices] IExcelExporter exporter)
    {
        ReportColumn Column(string name, LocalText title, Type? dataType = null) => new()
        {
            Name = name, Title = title.ToString(context.Localizer), DataType = dataType ?? typeof(string)
        };

        if (request.Id is null)
        {
            var lists = todos.ExportSummaries(uow);
            var bytes = exporter.Export(lists,
            [
                Column(nameof(PersonalTodoSummary.Name), PersonalTodoTexts.Name),
                Column(nameof(PersonalTodoSummary.Description), PersonalTodoTexts.Description),
                Column(nameof(PersonalTodoSummary.ItemCount), PersonalTodoTexts.Items, typeof(int)),
                Column(nameof(PersonalTodoSummary.CompletedCount), PersonalTodoTexts.Completed, typeof(int))
            ]);
            return ExcelContentResult.Create(bytes, "Personal-Checklists.xlsx");
        }

        var checklist = todos.Retrieve(uow, request.Id);
        var yes = PersonalTodoTexts.Yes.ToString(context.Localizer);
        var no = PersonalTodoTexts.No.ToString(context.Localizer);
        var items = checklist.Items.Select(item => new { item.Name, item.Description, Completed = item.Completed ? yes : no });
        var workbook = exporter.Export(items,
        [
            Column(nameof(PersonalTodoItemData.Name), PersonalTodoTexts.ItemName),
            Column(nameof(PersonalTodoItemData.Description), PersonalTodoTexts.ItemDescription),
            Column(nameof(PersonalTodoItemData.Completed), PersonalTodoTexts.Completed)
        ]);
        return ExcelContentResult.Create(workbook, "Checklist-Items.xlsx");
    }

    [HttpPost]
    public PersonalTodoResponse Create(IUnitOfWork uow, PersonalTodoSaveRequest request) =>
        todos.Create(uow, request);

    [HttpPost]
    public PersonalTodoResponse Update(IUnitOfWork uow, PersonalTodoSaveRequest request) =>
        todos.Update(uow, request);

    [HttpPost]
    public DeleteResponse Delete(IUnitOfWork uow, PersonalTodoRequest request)
    {
        todos.Delete(uow, request);
        return new();
    }
}
