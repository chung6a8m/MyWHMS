using System.Data;
using System.Globalization;
using MyWHMS.Common;

namespace MyWHMS.Todo;

internal sealed class PersonalTodos(IRequestContext context)
{
    internal const int MaxName = 200;
    internal const int MaxDescription = 2000;
    internal const int MaxItems = 200;

    internal ListResponse<PersonalTodoSummary> List(IDbConnection connection, ListRequest request)
    {
        var owner = OwnerId();
        if (request.Skip < 0 || request.Take is < 0 or > 100)
            throw Invalid();
        var take = request.Take == 0 ? 50 : request.Take;
        var rows = ReadSummaries(connection, owner, request.Skip, take);
        var total = connection.Query<int>("""
            SELECT COUNT(*) FROM dbo.PersonalTodo AS todo
            JOIN dbo.Users AS owner ON owner.UserId = todo.OwnerId AND owner.IsActive = 1
            WHERE todo.OwnerId = @owner;
            """, new { owner }).Single();
        return new() { Entities = rows, Skip = request.Skip, Take = take, TotalCount = total };
    }

    internal List<PersonalTodoSummary> ExportSummaries(IUnitOfWork uow)
    {
        var (connection, owner) = Authorize(uow);
        return ReadSummaries(connection, owner, skip: 0, take: int.MaxValue);
    }

    private static List<PersonalTodoSummary> ReadSummaries(IDbConnection connection, int owner, int skip, int take) =>
        connection.Query<PersonalTodoSummary>("""
            SELECT CONVERT(varchar(20), todo.Id) AS Id, CONVERT(varchar(20), todo.Revision) AS Revision,
                todo.Name, todo.Description, items.ItemCount, items.CompletedCount
            FROM dbo.PersonalTodo AS todo
            JOIN dbo.Users AS owner ON owner.UserId = todo.OwnerId AND owner.IsActive = 1
            OUTER APPLY (
                SELECT COUNT(*) AS ItemCount, COUNT(CASE WHEN item.Completed = 1 THEN 1 END) AS CompletedCount
                FROM dbo.PersonalTodoItem AS item
                WHERE item.TodoId = todo.Id
            ) AS items
            WHERE todo.OwnerId = @owner
            ORDER BY todo.Id DESC
            OFFSET @Skip ROWS FETCH NEXT @take ROWS ONLY;
            """, new { owner, skip, take }).ToList();

    internal PersonalTodoDetails Retrieve(IUnitOfWork uow, string? textId)
    {
        var id = PositiveId(textId);
        var (connection, owner) = Authorize(uow);
        var todo = connection.Query<PersonalTodoDetails>("""
            SELECT CONVERT(varchar(20), Id) AS Id, CONVERT(varchar(20), Revision) AS Revision, Name, Description
            FROM dbo.PersonalTodo WITH (HOLDLOCK)
            WHERE Id = @id AND OwnerId = @owner;
            """, new { owner, id }).SingleOrDefault() ?? throw Unavailable();
        todo.Items = connection.Query<PersonalTodoItemData>("""
            SELECT Name, Description, Completed FROM dbo.PersonalTodoItem WHERE TodoId = @id ORDER BY Position;
            """, new { id }).ToArray();
        return todo;
    }

    internal PersonalTodoResponse Create(IUnitOfWork uow, PersonalTodoSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw Invalid();
        var draft = Validate(request);
        var (connection, owner) = Authorize(uow);
        var id = connection.Query<long>("""
            INSERT dbo.PersonalTodo (OwnerId, Name, Description, Revision)
            OUTPUT inserted.Id VALUES (@owner, @Name, @Description, 1);
            """, new { owner, draft.Name, draft.Description }).Single();
        WriteItems(connection, id, draft.Items);
        return Receipt(id, 1);
    }

    internal PersonalTodoResponse Update(IUnitOfWork uow, PersonalTodoSaveRequest request)
    {
        var id = PositiveId(request.Id);
        var revision = PositiveId(request.Revision);
        var draft = Validate(request);
        var (connection, owner) = Authorize(uow);
        RequireRevision(connection, owner, id, revision);
        if (revision == long.MaxValue)
            throw Conflict();
        connection.Execute("""
            UPDATE dbo.PersonalTodo SET Name = @Name, Description = @Description, Revision = Revision + 1
            WHERE Id = @id AND OwnerId = @owner AND Revision = @revision;
            """, new { id, owner, revision, draft.Name, draft.Description });
        connection.Execute("DELETE dbo.PersonalTodoItem WHERE TodoId = @id;", new { id });
        WriteItems(connection, id, draft.Items);
        return Receipt(id, revision + 1);
    }

    internal void Delete(IUnitOfWork uow, PersonalTodoRequest request)
    {
        var id = PositiveId(request.Id);
        var revision = PositiveId(request.Revision);
        var (connection, owner) = Authorize(uow);
        RequireRevision(connection, owner, id, revision);
        connection.Execute("DELETE dbo.PersonalTodo WHERE Id = @id AND OwnerId = @owner AND Revision = @revision;",
            new { id, owner, revision });
    }

    private (IDbConnection Connection, int Owner) Authorize(IUnitOfWork uow)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(uow);
        var owner = OwnerId();
        if (!connection.Query<int>("SELECT UserId FROM dbo.Users WITH (HOLDLOCK) WHERE UserId = @owner AND IsActive = 1;",
            new { owner }).Any())
            throw NotLoggedIn();
        return (connection, owner);
    }

    private int OwnerId() => context.User?.Identity?.IsAuthenticated == true &&
        int.TryParse(context.User.GetIdentifier(), NumberStyles.None, CultureInfo.InvariantCulture, out int id) && id > 0
            ? id : throw NotLoggedIn();

    private void RequireRevision(IDbConnection connection, int owner, long id, long revision)
    {
        var current = connection.Query<long?>("""
            SELECT Revision FROM dbo.PersonalTodo WITH (UPDLOCK, HOLDLOCK) WHERE Id = @id AND OwnerId = @owner;
            """, new { id, owner }).SingleOrDefault() ?? throw Unavailable();
        if (current != revision)
            throw Conflict();
    }

    private static void WriteItems(IDbConnection connection, long id, PersonalTodoItemData[] items)
    {
        for (var index = 0; index < items.Length; index++)
        {
            var item = items[index];
            connection.Execute("""
                INSERT dbo.PersonalTodoItem (TodoId, Position, Name, Description, Completed)
                VALUES (@id, @position, @Name, @Description, @Completed);
                """, new { id, position = index + 1, item.Name, item.Description, item.Completed });
        }
    }

    private TodoDraft Validate(PersonalTodoSaveRequest request)
    {
        if (request.Items is null || request.Items.Length > MaxItems)
            throw Invalid();
        var name = Name(request.Name);
        var description = Description(request.Description);
        return new(name, description, request.Items.Select(item => item is null ? throw Invalid() : new PersonalTodoItemData
        {
            Name = Name(item.Name), Description = Description(item.Description), Completed = item.Completed
        }).ToArray());
    }

    private string Name(string? text)
    {
        var name = text?.Trim();
        return name is { Length: > 0 and <= MaxName } && !name.Any(char.IsControl) ? name : throw Invalid();
    }

    private string? Description(string? text)
    {
        var description = text?.Trim();
        if (description is { Length: > MaxDescription } ||
            description?.Any(character => char.IsControl(character) && character is not ('\r' or '\n' or '\t')) == true)
            throw Invalid();
        return string.IsNullOrEmpty(description) ? null : description;
    }

    private long PositiveId(string? text) =>
        long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var id) && id > 0 ? id : throw Invalid();

    private static PersonalTodoResponse Receipt(long id, long revision) => new()
    {
        Id = id.ToString(CultureInfo.InvariantCulture), Revision = revision.ToString(CultureInfo.InvariantCulture)
    };

    private ValidationError NotLoggedIn() => new("NotLoggedIn", null, CoreTexts.Authorization.NotLoggedIn.ToString(context.Localizer));
    private ValidationError Unavailable() => new("TodoUnavailable", PersonalTodoTexts.Unavailable.ToString(context.Localizer));
    private ValidationError Conflict() => new("TodoRevisionConflict", PersonalTodoTexts.RevisionConflict.ToString(context.Localizer));
    private ValidationError Invalid() => new("TodoInvalidRequest", PersonalTodoTexts.Invalid.ToString(context.Localizer));

    private sealed record TodoDraft(string Name, string? Description, PersonalTodoItemData[] Items);
}
