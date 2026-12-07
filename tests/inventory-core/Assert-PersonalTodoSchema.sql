SET NOCOUNT ON;

IF OBJECT_ID('dbo.PersonalTodo', 'U') IS NULL OR OBJECT_ID('dbo.PersonalTodoItem', 'U') IS NULL
    OR NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys WHERE object_id = OBJECT_ID('dbo.FK_PersonalTodo_Owner')
            AND referenced_object_id = OBJECT_ID('dbo.Users') AND delete_referential_action = 1
            AND is_disabled = 0 AND is_not_trusted = 0)
    OR NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys WHERE object_id = OBJECT_ID('dbo.FK_PersonalTodoItem_Todo')
            AND referenced_object_id = OBJECT_ID('dbo.PersonalTodo') AND delete_referential_action = 1
            AND is_disabled = 0 AND is_not_trusted = 0)
    THROW 52032, 'Personal checklist tables require trusted account and list ownership references.', 1;
GO

IF EXISTS (SELECT 1 FROM dbo.PersonalTodo AS todo LEFT JOIN dbo.Users AS owner ON owner.UserId = todo.OwnerId
    WHERE owner.UserId IS NULL OR todo.Revision <= 0)
    OR EXISTS (SELECT 1 FROM dbo.PersonalTodoItem GROUP BY TodoId HAVING MIN(Position) <> 1 OR MAX(Position) <> COUNT(*))
    THROW 52033, 'Personal checklist owner, revision or saved item order is inconsistent.', 1;

PRINT '05C-TODO-SCHEMA PASS: private ownership, list references and item order are consistent';
