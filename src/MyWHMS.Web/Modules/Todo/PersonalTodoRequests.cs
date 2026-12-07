namespace MyWHMS.Todo;

public sealed class PersonalTodoRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class PersonalTodoSaveRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
    public string? Name { get; set; }
    public string? Description { get; set; }
    public PersonalTodoItemData?[]? Items { get; set; }
}

public sealed class PersonalTodoItemData
{
    public string? Name { get; set; }
    public string? Description { get; set; }
    public bool Completed { get; set; }
}

public class PersonalTodoResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
}

public sealed class PersonalTodoDetails : PersonalTodoResponse
{
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public PersonalTodoItemData[] Items { get; set; } = [];
}

public sealed class PersonalTodoSummary
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int ItemCount { get; set; }
    public int CompletedCount { get; set; }
}
