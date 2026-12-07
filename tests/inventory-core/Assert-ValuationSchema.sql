SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.InventoryDeficit', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryValueAdjustment', N'U') IS NULL
    OR COL_LENGTH(N'dbo.InventoryOperation', N'DocumentDate') IS NULL
    OR COL_LENGTH(N'dbo.InventoryBalance', N'InventoryValue') IS NULL
    OR COL_LENGTH(N'dbo.InventoryLedger', N'ValueDelta') IS NULL
    THROW 51050, 'The inventory valuation schema is missing.', 1;
GO

DECLARE @Columns TABLE (
    TableName sysname, ColumnName sysname, TypeName sysname, IsNullable bit,
    ExpectedPrecision tinyint, ExpectedScale tinyint
);
INSERT INTO @Columns VALUES
    (N'InventoryOperation', N'DocumentDate', N'date', 1, NULL, NULL),
    (N'InventoryBalance', N'InventoryValue', N'decimal', 1, 28, 6),
    (N'InventoryBalance', N'BasisQuantity', N'decimal', 1, 19, 6),
    (N'InventoryBalance', N'BasisValue', N'decimal', 1, 28, 6),
    (N'InventoryLedger', N'AcquisitionUnitCost', N'decimal', 1, 19, 6),
    (N'InventoryLedger', N'OriginalLedgerId', N'bigint', 1, NULL, NULL),
    (N'InventoryLedger', N'UnitCost', N'decimal', 1, 19, 6),
    (N'InventoryLedger', N'ValueDelta', N'decimal', 1, 28, 6),
    (N'InventoryLedger', N'PriorBasisQuantity', N'decimal', 1, 19, 6),
    (N'InventoryLedger', N'PriorBasisValue', N'decimal', 1, 28, 6),
    (N'InventoryDeficit', N'IssueLedgerId', N'bigint', 0, NULL, NULL),
    (N'InventoryDeficit', N'InitialQuantity', N'decimal', 0, 19, 6),
    (N'InventoryDeficit', N'InitialValue', N'decimal', 0, 28, 6),
    (N'InventoryDeficit', N'RemainingQuantity', N'decimal', 0, 19, 6),
    (N'InventoryDeficit', N'RemainingValue', N'decimal', 0, 28, 6),
    (N'InventoryValueAdjustment', N'ReceiptLedgerId', N'bigint', 0, NULL, NULL),
    (N'InventoryValueAdjustment', N'IssueLedgerId', N'bigint', 0, NULL, NULL),
    (N'InventoryValueAdjustment', N'CoveredQuantity', N'decimal', 0, 19, 6),
    (N'InventoryValueAdjustment', N'ProvisionalValue', N'decimal', 0, 28, 6),
    (N'InventoryValueAdjustment', N'ReceiptValue', N'decimal', 0, 28, 6),
    (N'InventoryValueAdjustment', N'ValueDelta', N'decimal', 0, 28, 6);

IF EXISTS (
    SELECT 1 FROM @Columns AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.columns AS actual
        WHERE actual.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND actual.name = expected.ColumnName
            AND TYPE_NAME(actual.user_type_id) = expected.TypeName
            AND actual.is_nullable = expected.IsNullable
            AND (expected.ExpectedPrecision IS NULL OR actual.precision = expected.ExpectedPrecision)
            AND (expected.ExpectedScale IS NULL OR actual.scale = expected.ExpectedScale)
            AND (expected.IsNullable = 0 OR actual.default_object_id = 0)
    )
)
    THROW 51051, 'A valuation column has incompatible metadata or defaults legacy unknown cost.', 1;

DECLARE @Keys TABLE (TableName sysname, KeyColumns nvarchar(100));
INSERT INTO @Keys VALUES
    (N'InventoryDeficit', N'IssueLedgerId'),
    (N'InventoryValueAdjustment', N'ReceiptLedgerId,IssueLedgerId');

IF EXISTS (
    SELECT 1 FROM @Keys AS expected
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
    THROW 51052, 'A deficit or value adjustment key is not enforced.', 1;

DECLARE @ForeignKeys TABLE (SourceTable sysname, SourceColumn sysname, TargetTable sysname, TargetColumn sysname);
INSERT INTO @ForeignKeys VALUES
    (N'InventoryLedger', N'OriginalLedgerId', N'InventoryLedger', N'Id'),
    (N'InventoryDeficit', N'IssueLedgerId', N'InventoryLedger', N'Id'),
    (N'InventoryValueAdjustment', N'ReceiptLedgerId', N'InventoryLedger', N'Id'),
    (N'InventoryValueAdjustment', N'IssueLedgerId', N'InventoryDeficit', N'IssueLedgerId');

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
        HAVING COUNT(*) = 1 AND MIN(source.name) = expected.SourceColumn AND MIN(target.name) = expected.TargetColumn
    )
)
    THROW 51053, 'A valuation reference is not enforced.', 1;

IF 2 <> (
    SELECT COUNT(DISTINCT evt.type_desc)
    FROM sys.triggers AS triggerInfo
    JOIN sys.trigger_events AS evt ON evt.object_id = triggerInfo.object_id
    WHERE triggerInfo.parent_id = OBJECT_ID(N'dbo.InventoryValueAdjustment', N'U')
        AND triggerInfo.is_disabled = 0 AND evt.type_desc IN (N'UPDATE', N'DELETE')
)
    THROW 51054, 'Value adjustments are missing update or delete protection.', 1;

PRINT '02C-MIG valuation and deficit columns, keys, references and adjustment protection match the schema contract.';
GO

-- The fixed-time application fixture checks the exact company time-zone boundary.
-- SQL only checks the calendar-day range around UTC, since company zones can use IANA identifiers.
IF EXISTS (
    SELECT 1 FROM dbo.InventoryLedger AS ledger
    JOIN dbo.InventoryOperation AS operation ON operation.OperationId = ledger.OperationId
    WHERE ledger.ValueDelta IS NOT NULL
        AND (ledger.UnitCost IS NULL OR ledger.UnitCost < 0 OR operation.DocumentDate IS NULL
            OR DATEDIFF(day, CONVERT(date, operation.PostedAtUtc), operation.BusinessDate) NOT BETWEEN -1 AND 1
            OR (ledger.ValueDelta <> 0 AND SIGN(ledger.ValueDelta) <> SIGN(ledger.QuantityDelta)))
)
    THROW 51055, 'A valued movement is missing cost or source date, has an invalid sign, or has an impossible posting date.', 1;

-- Sum a single signed event stream so SQL Server preserves all six decimal places.
IF EXISTS (
    SELECT 1 FROM (
        SELECT WarehouseId, ProductId, SUM(QuantityDelta) AS Quantity, SUM(ValueDelta) AS Value
        FROM (
            SELECT WarehouseId, ProductId, QuantityDelta, ValueDelta
            FROM dbo.InventoryLedger WHERE ValueDelta IS NOT NULL
            UNION ALL
            SELECT receipt.WarehouseId, receipt.ProductId, CONVERT(decimal(19,6), 0), adjustment.ValueDelta
            FROM dbo.InventoryValueAdjustment AS adjustment
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
        ) AS events
        GROUP BY WarehouseId, ProductId
    ) AS valued
    FULL JOIN dbo.InventoryBalance AS balance
        ON balance.WarehouseId = valued.WarehouseId AND balance.ProductId = valued.ProductId
    WHERE balance.ProductId IS NULL
        OR (valued.ProductId IS NULL AND balance.InventoryValue IS NOT NULL)
        OR (valued.ProductId IS NOT NULL AND balance.InventoryValue IS NULL)
        OR valued.Quantity <> balance.OnHandQuantity OR valued.Value <> balance.InventoryValue
        OR (balance.OnHandQuantity = 0 AND balance.InventoryValue <> 0)
        OR (balance.InventoryValue IS NOT NULL AND balance.OnHandQuantity > 0
            AND (balance.BasisQuantity IS NULL OR balance.BasisValue IS NULL
                OR balance.BasisQuantity <> balance.OnHandQuantity OR balance.BasisValue <> balance.InventoryValue))
)
    THROW 51056, 'The signed valuation ledger disagrees with stock quantity, inventory value, or its exact positive basis.', 1;

IF EXISTS (
    SELECT 1
    FROM dbo.InventoryValueAdjustment AS adjustment
    JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
    JOIN dbo.InventoryLedger AS issue ON issue.Id = adjustment.IssueLedgerId
    WHERE receipt.ValueDelta IS NULL OR receipt.QuantityDelta <= 0 OR issue.Id >= receipt.Id
        OR issue.WarehouseId <> receipt.WarehouseId OR issue.ProductId <> receipt.ProductId
        OR issue.BaseUnitMeasureId <> receipt.BaseUnitMeasureId
        OR adjustment.CoveredQuantity <= 0 OR adjustment.ProvisionalValue < 0 OR adjustment.ReceiptValue < 0
        OR adjustment.ValueDelta <> adjustment.ProvisionalValue - adjustment.ReceiptValue
)
    OR EXISTS (
        SELECT 1 FROM dbo.InventoryValueAdjustment AS adjustment
        JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
        GROUP BY receipt.Id, receipt.QuantityDelta
        HAVING SUM(adjustment.CoveredQuantity) > receipt.QuantityDelta
    )
    THROW 51057, 'A deficit settlement has inconsistent value or does not match its originating issue and receipt.', 1;

-- A WHMS-02D compensation can close only an unsettled original issue layer.
DECLARE @ReversedIssues TABLE (IssueLedgerId bigint PRIMARY KEY);
IF COL_LENGTH(N'dbo.InventoryLedger', N'ReversesLedgerId') IS NOT NULL
    INSERT INTO @ReversedIssues EXEC(N'SELECT DISTINCT ReversesLedgerId FROM dbo.InventoryLedger WHERE ReversesLedgerId IS NOT NULL;');

IF EXISTS (
    SELECT 1
    FROM dbo.InventoryDeficit AS deficit
    JOIN dbo.InventoryLedger AS issue ON issue.Id = deficit.IssueLedgerId
    LEFT JOIN (
        SELECT IssueLedgerId, SUM(CoveredQuantity) AS CoveredQuantity, SUM(ProvisionalValue) AS CoveredValue
        FROM dbo.InventoryValueAdjustment GROUP BY IssueLedgerId
    ) AS settled ON settled.IssueLedgerId = deficit.IssueLedgerId
    LEFT JOIN @ReversedIssues AS reversed ON reversed.IssueLedgerId = deficit.IssueLedgerId
    WHERE issue.ValueDelta IS NULL OR issue.QuantityDelta >= 0
        OR deficit.InitialQuantity <= 0 OR deficit.InitialQuantity > -issue.QuantityDelta
        OR deficit.InitialValue < 0 OR deficit.InitialValue > -issue.ValueDelta
        OR deficit.RemainingQuantity < 0 OR deficit.RemainingValue < 0
        OR (deficit.RemainingQuantity = 0 AND deficit.RemainingValue <> 0)
        OR (reversed.IssueLedgerId IS NULL
            AND (deficit.InitialQuantity - deficit.RemainingQuantity <> COALESCE(settled.CoveredQuantity, 0)
                OR deficit.InitialValue - deficit.RemainingValue <> COALESCE(settled.CoveredValue, 0)))
        OR (reversed.IssueLedgerId IS NOT NULL
            AND (settled.IssueLedgerId IS NOT NULL OR deficit.RemainingQuantity <> 0 OR deficit.RemainingValue <> 0))
)
    THROW 51058, 'A deficit layer disagrees with the outstanding quantity or provisional value derived from settlement history.', 1;

IF EXISTS (
    SELECT 1 FROM (
        SELECT issue.WarehouseId, issue.ProductId, SUM(deficit.RemainingQuantity) AS Quantity,
            SUM(deficit.RemainingValue) AS Value
        FROM dbo.InventoryDeficit AS deficit
        JOIN dbo.InventoryLedger AS issue ON issue.Id = deficit.IssueLedgerId
        WHERE deficit.RemainingQuantity > 0
        GROUP BY issue.WarehouseId, issue.ProductId
    ) AS uncovered
    FULL JOIN dbo.InventoryBalance AS balance
        ON balance.WarehouseId = uncovered.WarehouseId AND balance.ProductId = uncovered.ProductId
    WHERE (uncovered.ProductId IS NOT NULL
            AND (balance.ProductId IS NULL OR balance.InventoryValue IS NULL OR balance.OnHandQuantity >= 0))
        OR (balance.OnHandQuantity < 0 AND balance.InventoryValue IS NOT NULL
            AND (uncovered.ProductId IS NULL OR uncovered.Quantity <> -balance.OnHandQuantity
                OR uncovered.Value <> -balance.InventoryValue))
)
    THROW 51059, 'Open deficit quantities or provisional values disagree with the negative valued stock balance.', 1;

SELECT COUNT_BIG(*) AS ValuedMovements, SUM(ValueDelta) AS MovementValue
FROM dbo.InventoryLedger WHERE ValueDelta IS NOT NULL;
SELECT COUNT_BIG(*) AS Adjustments, SUM(ValueDelta) AS SettlementValue FROM dbo.InventoryValueAdjustment;
SELECT COUNT_BIG(*) AS LegacyUnvaluedBalances FROM dbo.InventoryBalance WHERE InventoryValue IS NULL;
SELECT COUNT_BIG(*) AS ValuedBalances, SUM(InventoryValue) AS InventoryValue
FROM dbo.InventoryBalance WHERE InventoryValue IS NOT NULL;
SELECT COUNT_BIG(*) AS OpenDeficits, SUM(RemainingQuantity) AS UncoveredQuantity, SUM(RemainingValue) AS ProvisionalValue
FROM dbo.InventoryDeficit WHERE RemainingQuantity > 0;
PRINT '02C-VAL SQL signed values, positive basis and outstanding deficits reconcile.';
GO
