SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.InventoryBalance', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryOperation', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryLedger', N'U') IS NULL
    THROW 51030, 'An inventory core table is missing.', 1;
GO

DECLARE @Columns TABLE (
    TableName sysname, ColumnName sysname, TypeName sysname,
    MaxLength smallint, ExpectedPrecision tinyint, ExpectedScale tinyint
);
INSERT INTO @Columns VALUES
    (N'InventoryBalance', N'WarehouseId', N'int', NULL, NULL, NULL),
    (N'InventoryBalance', N'ProductId', N'int', NULL, NULL, NULL),
    (N'InventoryBalance', N'BaseUnitMeasureId', N'int', NULL, NULL, NULL),
    (N'InventoryBalance', N'Physical', N'bit', NULL, NULL, NULL),
    (N'InventoryBalance', N'OnHandQuantity', N'decimal', NULL, 19, 6),
    (N'InventoryOperation', N'OperationId', N'uniqueidentifier', NULL, NULL, NULL),
    (N'InventoryOperation', N'DocumentType', N'varchar', 40, NULL, NULL),
    (N'InventoryOperation', N'DocumentId', N'bigint', NULL, NULL, NULL),
    (N'InventoryOperation', N'BusinessDate', N'date', NULL, NULL, NULL),
    (N'InventoryOperation', N'PostedAtUtc', N'datetime2', NULL, NULL, 7),
    (N'InventoryOperation', N'CompanySettingsId', N'int', NULL, NULL, NULL),
    (N'InventoryOperation', N'BaseCurrency', N'char', 3, NULL, NULL),
    (N'InventoryLedger', N'Id', N'bigint', NULL, NULL, NULL),
    (N'InventoryLedger', N'OperationId', N'uniqueidentifier', NULL, NULL, NULL),
    (N'InventoryLedger', N'LineId', N'bigint', NULL, NULL, NULL),
    (N'InventoryLedger', N'WarehouseId', N'int', NULL, NULL, NULL),
    (N'InventoryLedger', N'ProductId', N'int', NULL, NULL, NULL),
    (N'InventoryLedger', N'BaseUnitMeasureId', N'int', NULL, NULL, NULL),
    (N'InventoryLedger', N'Physical', N'bit', NULL, NULL, NULL),
    (N'InventoryLedger', N'QuantityDelta', N'decimal', NULL, 19, 6);

IF EXISTS (
    SELECT 1 FROM @Columns AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.columns AS actual
        WHERE actual.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND actual.name = expected.ColumnName
            AND TYPE_NAME(actual.user_type_id) = expected.TypeName
            AND actual.is_nullable = 0
            AND (expected.MaxLength IS NULL OR actual.max_length = expected.MaxLength)
            AND (expected.ExpectedPrecision IS NULL OR actual.precision = expected.ExpectedPrecision)
            AND (expected.ExpectedScale IS NULL OR actual.scale = expected.ExpectedScale)
            AND (expected.ColumnName <> N'Id' OR actual.is_identity = 1)
    )
)
    THROW 51031, 'An inventory core column does not match its persisted contract.', 1;

DECLARE @UniqueKeys TABLE (TableName sysname, KeyColumns nvarchar(300));
INSERT INTO @UniqueKeys VALUES
    (N'InventoryBalance', N'WarehouseId,ProductId'),
    (N'InventoryOperation', N'OperationId'),
    (N'InventoryOperation', CASE WHEN COL_LENGTH(N'dbo.InventoryOperation', N'SourceNamespace') IS NULL
        THEN N'DocumentType,DocumentId' ELSE N'SourceNamespace,DocumentType,DocumentId' END),
    (N'InventoryLedger', N'Id'),
    (N'InventoryLedger', N'OperationId,LineId');

IF EXISTS (
    SELECT 1 FROM @UniqueKeys AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes AS idx
        JOIN sys.index_columns AS keycol ON keycol.object_id = idx.object_id AND keycol.index_id = idx.index_id
        JOIN sys.columns AS col ON col.object_id = idx.object_id AND col.column_id = keycol.column_id
        WHERE idx.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND idx.is_unique = 1 AND idx.is_disabled = 0 AND idx.has_filter = 0 AND idx.ignore_dup_key = 0
            AND keycol.key_ordinal > 0
        GROUP BY idx.index_id
        HAVING STRING_AGG(col.name, N',') WITHIN GROUP (ORDER BY keycol.key_ordinal) = expected.KeyColumns
    )
)
    THROW 51032, 'An inventory core key is not enforced by a unique index.', 1;

DECLARE @ForeignKeys TABLE (
    SourceTable sysname, SourceColumns nvarchar(300), TargetTable sysname, TargetColumns nvarchar(300)
);
INSERT INTO @ForeignKeys VALUES
    (N'InventoryBalance', N'WarehouseId', N'Warehouse', N'Id'),
    (N'InventoryBalance', N'ProductId,BaseUnitMeasureId,Physical', N'Product', N'Id,BaseUnitMeasureId,Physical'),
    (N'InventoryLedger', N'WarehouseId', N'Warehouse', N'Id'),
    (N'InventoryLedger', N'ProductId,BaseUnitMeasureId,Physical', N'Product', N'Id,BaseUnitMeasureId,Physical'),
    (N'InventoryLedger', N'OperationId', N'InventoryOperation', N'OperationId'),
    (N'InventoryOperation', N'CompanySettingsId,BaseCurrency', N'CompanySettings', N'Id,BaseCurrency');

IF EXISTS (
    SELECT 1 FROM @ForeignKeys AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys AS fk
        JOIN sys.foreign_key_columns AS pair ON pair.constraint_object_id = fk.object_id
        JOIN sys.columns AS source ON source.object_id = pair.parent_object_id AND source.column_id = pair.parent_column_id
        JOIN sys.columns AS target ON target.object_id = pair.referenced_object_id AND target.column_id = pair.referenced_column_id
        WHERE fk.parent_object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.SourceTable), N'U')
            AND fk.referenced_object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TargetTable), N'U')
            AND fk.is_disabled = 0 AND fk.is_not_trusted = 0
            AND fk.update_referential_action = 0 AND fk.delete_referential_action = 0
        GROUP BY fk.object_id
        HAVING STRING_AGG(source.name, N',') WITHIN GROUP (ORDER BY pair.constraint_column_id) = expected.SourceColumns
            AND STRING_AGG(target.name, N',') WITHIN GROUP (ORDER BY pair.constraint_column_id) = expected.TargetColumns
    )
)
    THROW 51034, 'An inventory core foreign key is not enforced.', 1;

PRINT '02A-MIG schema columns, unique keys and foreign keys match the inventory contract.';
GO

-- Aggregate independently of the application. Run again after the fixtures have committed stock.
IF EXISTS (
    SELECT 1 FROM (
        SELECT WarehouseId, ProductId, MIN(BaseUnitMeasureId) AS MinBaseUnit,
            MAX(BaseUnitMeasureId) AS MaxBaseUnit, SUM(QuantityDelta) AS Quantity
        FROM dbo.InventoryLedger
        GROUP BY WarehouseId, ProductId
    ) AS ledger
    FULL JOIN dbo.InventoryBalance AS balance
        ON balance.WarehouseId = ledger.WarehouseId AND balance.ProductId = ledger.ProductId
    WHERE ledger.ProductId IS NULL OR balance.ProductId IS NULL
        OR balance.BaseUnitMeasureId <> ledger.MinBaseUnit OR balance.BaseUnitMeasureId <> ledger.MaxBaseUnit
        OR balance.OnHandQuantity <> ledger.Quantity
)
    THROW 51033, 'The grouped stock ledger disagrees with its quantity or base-unit balance.', 1;

SELECT COUNT_BIG(*) AS LedgerRows, SUM(QuantityDelta) AS LedgerQuantity FROM dbo.InventoryLedger;
SELECT COUNT_BIG(*) AS BalanceRows, SUM(OnHandQuantity) AS BalanceQuantity FROM dbo.InventoryBalance;
PRINT '02A-QTY SQL ledger reconciliation matches the inventory balance.';
GO
