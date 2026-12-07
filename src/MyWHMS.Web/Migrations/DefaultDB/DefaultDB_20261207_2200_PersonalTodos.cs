using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_2200)]
public sealed class DefaultDB_20261207_2200_PersonalTodos : Migration
{
    public override void Up() => Execute.Sql("""
        CREATE TABLE dbo.PersonalTodo (
            Id bigint IDENTITY(1,1) NOT NULL CONSTRAINT PK_PersonalTodo PRIMARY KEY,
            OwnerId int NOT NULL CONSTRAINT FK_PersonalTodo_Owner
                REFERENCES dbo.Users(UserId) ON DELETE CASCADE,
            Name nvarchar(200) NOT NULL CONSTRAINT CK_PersonalTodo_Name CHECK (LEN(Name) > 0),
            Description nvarchar(2000) NULL,
            Revision bigint NOT NULL CONSTRAINT CK_PersonalTodo_Revision CHECK (Revision > 0)
        );
        CREATE INDEX IX_PersonalTodo_Owner ON dbo.PersonalTodo(OwnerId, Id DESC);

        CREATE TABLE dbo.PersonalTodoItem (
            TodoId bigint NOT NULL CONSTRAINT FK_PersonalTodoItem_Todo
                REFERENCES dbo.PersonalTodo(Id) ON DELETE CASCADE,
            Position int NOT NULL CONSTRAINT CK_PersonalTodoItem_Position CHECK (Position BETWEEN 1 AND 200),
            Name nvarchar(200) NOT NULL CONSTRAINT CK_PersonalTodoItem_Name CHECK (LEN(Name) > 0),
            Description nvarchar(2000) NULL,
            Completed bit NOT NULL,
            CONSTRAINT PK_PersonalTodoItem PRIMARY KEY (TodoId, Position)
        );
        """);

    public override void Down() => throw new NotSupportedException("Personal checklist migrations are forward only.");
}
