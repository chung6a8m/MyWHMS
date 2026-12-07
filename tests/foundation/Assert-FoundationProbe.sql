SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.FoundationProbe', N'U') IS NULL
    THROW 51000, 'FoundationProbe table is missing.', 1;

IF NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.FoundationProbe') AND name = N'Id'
        AND TYPE_NAME(user_type_id) = N'int' AND is_identity = 1 AND is_nullable = 0
)
OR NOT EXISTS (
    SELECT 1 FROM sys.indexes i
    JOIN sys.index_columns ic ON ic.object_id = i.object_id AND ic.index_id = i.index_id
    JOIN sys.columns c ON c.object_id = ic.object_id AND c.column_id = ic.column_id
    WHERE i.object_id = OBJECT_ID(N'dbo.FoundationProbe') AND i.is_primary_key = 1
        AND ic.key_ordinal = 1 AND c.name = N'Id'
        AND NOT EXISTS (
            SELECT 1 FROM sys.index_columns additional
            WHERE additional.object_id = i.object_id AND additional.index_id = i.index_id
                AND additional.key_ordinal > 1
        )
)
OR NOT EXISTS (
    SELECT 1 FROM sys.columns
    WHERE object_id = OBJECT_ID(N'dbo.FoundationProbe') AND name = N'Label'
        AND TYPE_NAME(user_type_id) = N'nvarchar' AND max_length = 160 AND is_nullable = 0
)
OR (SELECT COUNT(*) FROM sys.columns WHERE object_id = OBJECT_ID(N'dbo.FoundationProbe')) <> 2
    THROW 51001, 'FoundationProbe schema differs from the scaffold contract.', 1;

DECLARE @ExpectedVersions TABLE (Version bigint PRIMARY KEY);
INSERT INTO @ExpectedVersions SELECT CONVERT(bigint, value) FROM STRING_SPLIT('$(BaselineVersions)', 'x');
INSERT INTO @ExpectedVersions VALUES (20261207000000);

IF EXISTS (SELECT Version FROM dbo.VersionInfo EXCEPT SELECT Version FROM @ExpectedVersions)
OR EXISTS (SELECT Version FROM @ExpectedVersions EXCEPT SELECT Version FROM dbo.VersionInfo)
OR (SELECT COUNT(*) FROM dbo.VersionInfo) <> (SELECT COUNT(*) FROM @ExpectedVersions)
    THROW 51002, 'Unexpected migration history.', 1;

IF (SELECT COUNT(*) FROM dbo.FoundationProbe) <> $(ExpectedRows)
OR ($(ExpectedRows) = 1 AND NOT EXISTS (SELECT 1 FROM dbo.FoundationProbe WHERE Label = N'Repeat sentinel'))
    THROW 51003, 'Unexpected probe data.', 1;

IF $(IsUpgrade) = 1 AND NOT EXISTS (
    SELECT 1 FROM dbo.Languages WHERE LanguageId = N'zz-00c' AND LanguageName = N'Upgrade sentinel'
)
    THROW 51004, 'Upgrade sentinel was lost.', 1;

SELECT Version FROM dbo.VersionInfo ORDER BY Version;
PRINT 'FoundationProbe schema, migration history and data match expectations.';
