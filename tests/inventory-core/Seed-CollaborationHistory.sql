SET NOCOUNT ON;
SET XACT_ABORT ON;

BEGIN TRANSACTION;
DECLARE @userId int = (SELECT UserId FROM dbo.Users WHERE Username = N'admin');
DECLARE @returnId bigint = (SELECT MIN(DocumentId) FROM dbo.CommercialReturn);
IF @userId IS NULL OR @returnId IS NULL
    THROW 52034, 'Collaboration history requires a real account and a managed return.', 1;

-- A one-pixel PNG with valid chunk checksums and compressed image data.
INSERT dbo.WarehouseAttachment (CommercialReturnId, Name, MediaType, Content)
VALUES (@returnId, N'05R-history.png', 'image/png',
    0x89504E470D0A1A0A0000000D4948445200000001000000010802000000907753DE0000000C49444154789C63606060000000040001F61738550000000049454E44AE426082);

INSERT dbo.PersonalTodo (OwnerId, Name, Description, Revision)
VALUES (@userId, N'05R historical list', N'Private list retained through migrations', 3);
DECLARE @listId bigint = SCOPE_IDENTITY();
INSERT dbo.PersonalTodoItem (TodoId, Position, Name, Completed)
VALUES (@listId, 1, N'Completed item', 1), (@listId, 2, N'Open item', 0);
COMMIT TRANSACTION;

SELECT OwnerKind, OwnerId, Size, CONVERT(char(64), HASHBYTES('SHA2_256', Content), 2) AS ContentSha256
FROM dbo.WarehouseAttachment WHERE Name = N'05R-history.png';
SELECT OwnerId, Revision, item.Position, item.Completed
FROM dbo.PersonalTodo AS todo JOIN dbo.PersonalTodoItem AS item ON item.TodoId = todo.Id
WHERE todo.Id = @listId ORDER BY item.Position;
