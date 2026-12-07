SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.UserWarehouseGrant', N'U') IS NULL
    THROW 51020, 'The warehouse scope grant table is missing.', 1;
GO

SET XACT_ABORT OFF;

IF (SELECT COUNT(*) FROM dbo.VersionInfo WHERE [Version] = 20261207020000) <> 1
    THROW 51021, 'The warehouse access migration must occur once.', 1;

DECLARE @GrantTable int = OBJECT_ID(N'dbo.UserWarehouseGrant');
DECLARE @ExpectedColumns TABLE (Name sysname, TypeName sysname, Nullable bit, IdentityColumn bit);
INSERT INTO @ExpectedColumns VALUES
    (N'Id', N'int', 0, 1), (N'UserId', N'int', 0, 0), (N'WarehouseId', N'int', 1, 0),
    (N'AllWarehouses', N'bit', 0, 0);

IF EXISTS (
    SELECT e.Name, e.TypeName, e.Nullable, e.IdentityColumn FROM @ExpectedColumns e
    EXCEPT
    SELECT c.name, TYPE_NAME(c.user_type_id), c.is_nullable, c.is_identity FROM sys.columns c
    WHERE c.object_id = @GrantTable
)
OR (SELECT COUNT(*) FROM sys.columns WHERE object_id = @GrantTable) <> 4
    THROW 51022, 'The warehouse grant columns have unexpected types or nullability.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys f
    JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
    WHERE f.parent_object_id = @GrantTable AND f.referenced_object_id = OBJECT_ID(N'dbo.Users')
        AND f.delete_referential_action = 1 AND f.is_disabled = 0 AND f.is_not_trusted = 0
        AND COL_NAME(k.parent_object_id, k.parent_column_id) = N'UserId'
        AND COL_NAME(k.referenced_object_id, k.referenced_column_id) = N'UserId'
)
    THROW 51023, 'The user foreign key lacks trusted delete cascade.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys f
    JOIN sys.foreign_key_columns k ON k.constraint_object_id = f.object_id
    WHERE f.parent_object_id = @GrantTable AND f.referenced_object_id = OBJECT_ID(N'dbo.Warehouse')
        AND f.delete_referential_action = 0 AND f.is_disabled = 0 AND f.is_not_trusted = 0
        AND COL_NAME(k.parent_object_id, k.parent_column_id) = N'WarehouseId'
        AND COL_NAME(k.referenced_object_id, k.referenced_column_id) = N'Id'
)
    THROW 51024, 'The warehouse foreign key lacks trusted delete restriction.', 1;

DECLARE @BootstrapUserId int = (SELECT UserId FROM dbo.Users WHERE Username = N'admin');
IF @BootstrapUserId IS NULL
    THROW 51025, 'The native development database bootstrap user was not found.', 1;

BEGIN TRANSACTION;

DECLARE @Username nvarchar(100) = CONCAT(N'warehouse-grant-oracle-', NEWID());
INSERT dbo.Users (Username, NormalizedUsername, DisplayName, [Source], PasswordHash, PasswordSalt,
    InsertDate, InsertUserId, IsActive)
VALUES (@Username, UPPER(@Username), N'Warehouse grant oracle', 'site', N'NotForSignIn', N'NoSignIn',
    SYSUTCDATETIME(), @BootstrapUserId, 0);
DECLARE @UserId int = SCOPE_IDENTITY();

INSERT dbo.Warehouse (Name) VALUES (CONCAT(N'Warehouse grant oracle ', NEWID()));
DECLARE @WarehouseId int = SCOPE_IDENTITY();
INSERT dbo.UserWarehouseGrant (UserId, WarehouseId) VALUES (@UserId, @WarehouseId);
INSERT dbo.UserWarehouseGrant (UserId, AllWarehouses) VALUES (@UserId, 1);

IF (SELECT COUNT(*) FROM dbo.UserWarehouseGrant WHERE UserId = @UserId AND (
    (WarehouseId IS NULL AND AllWarehouses = 1) OR (WarehouseId = @WarehouseId AND AllWarehouses = 0))) <> 2
    THROW 51026, 'The two valid grant shapes could not coexist.', 1;

DECLARE @Rejected TABLE (TestId int IDENTITY PRIMARY KEY, Statement nvarchar(250), ErrorNumber int, RuleName sysname);
INSERT INTO @Rejected VALUES
    (N'UPDATE dbo.UserWarehouseGrant SET AllWarehouses = 0 WHERE UserId = @UserId AND WarehouseId IS NULL', 547, N'CK_UserWarehouseGrant_Scope'),
    (N'UPDATE dbo.UserWarehouseGrant SET AllWarehouses = 1 WHERE UserId = @UserId AND WarehouseId = @WarehouseId', 547, N'CK_UserWarehouseGrant_Scope'),
    (N'INSERT dbo.UserWarehouseGrant (UserId, AllWarehouses) VALUES (@UserId, 1)', 2601, N'UX_UserWarehouseGrant_UserId_WarehouseId'),
    (N'INSERT dbo.UserWarehouseGrant (UserId, WarehouseId) VALUES (@UserId, @WarehouseId)', 2601, N'UX_UserWarehouseGrant_UserId_WarehouseId'),
    (N'INSERT dbo.UserWarehouseGrant (UserId, WarehouseId) VALUES (-1, @WarehouseId)', 547, N'FK_UserWarehouseGrant_UserId'),
    (N'INSERT dbo.UserWarehouseGrant (UserId, WarehouseId) VALUES (@UserId, -1)', 547, N'FK_UserWarehouseGrant_WarehouseId'),
    (N'DELETE dbo.Warehouse WHERE Id = @WarehouseId', 547, N'FK_UserWarehouseGrant_WarehouseId');

DECLARE @TestId int = 1, @Statement nvarchar(250), @ErrorNumber int, @RuleName sysname;
WHILE @TestId <= (SELECT COUNT(*) FROM @Rejected)
BEGIN
    SELECT @Statement = Statement, @ErrorNumber = ErrorNumber, @RuleName = RuleName
    FROM @Rejected WHERE TestId = @TestId;

    BEGIN TRY
        EXEC sys.sp_executesql @Statement, N'@UserId int, @WarehouseId int', @UserId, @WarehouseId;
        THROW 51027, 'An invalid warehouse scope grant or a referenced warehouse delete succeeded.', 1;
    END TRY
    BEGIN CATCH
        IF ERROR_NUMBER() <> @ErrorNumber OR CHARINDEX(@RuleName, ERROR_MESSAGE()) = 0
            THROW;
    END CATCH;

    SET @TestId += 1;
END;

DELETE dbo.Users WHERE UserId = @UserId;
IF EXISTS (SELECT 1 FROM dbo.UserWarehouseGrant WHERE UserId = @UserId)
    THROW 51028, 'Deleting a user failed to remove its warehouse grants.', 1;

ROLLBACK TRANSACTION;
PRINT 'Warehouse scope grant migration, both allow shapes, duplicates, foreign keys and user/warehouse deletion rules match expectations.';
