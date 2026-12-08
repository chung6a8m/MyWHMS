SET NOCOUNT ON;

DECLARE @profile int = OBJECT_ID('dbo.PersonalProfile', 'U');
IF @profile IS NULL
    THROW 52001, 'The personal profile table is missing.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.foreign_keys AS keyRef
    JOIN sys.foreign_key_columns AS columnRef ON columnRef.constraint_object_id = keyRef.object_id
    WHERE keyRef.parent_object_id = @profile AND keyRef.referenced_object_id = OBJECT_ID('dbo.Users')
        AND keyRef.delete_referential_action = 1
        AND COL_NAME(@profile, columnRef.parent_column_id) = 'UserId'
        AND COL_NAME(keyRef.referenced_object_id, columnRef.referenced_column_id) = 'UserId'
)
    THROW 52002, 'Personal profiles must reference the native account.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.indexes AS profileKey
    JOIN sys.index_columns AS keyColumn ON keyColumn.object_id = profileKey.object_id
        AND keyColumn.index_id = profileKey.index_id
    WHERE profileKey.object_id = @profile AND profileKey.is_primary_key = 1 AND keyColumn.key_ordinal = 1
        AND COL_NAME(@profile, keyColumn.column_id) = 'UserId'
)
    THROW 52003, 'A native account must have at most one profile.', 1;

IF (SELECT COUNT(*) FROM sys.check_constraints
    WHERE parent_object_id = @profile AND is_disabled = 0 AND is_not_trusted = 0
        AND name IN ('CK_PersonalProfile_Name', 'CK_PersonalProfile_Avatar')) <> 2
    THROW 52004, 'Personal profile name and avatar guards must be enabled.', 1;

PRINT '06A-PROFILE: profile key, native account link and validation constraints verified.';
