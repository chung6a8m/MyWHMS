using System.Data;
using MyWHMS.Common;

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
