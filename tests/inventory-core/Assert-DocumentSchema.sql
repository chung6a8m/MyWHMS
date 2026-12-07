SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.InventoryDocument', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryDocumentLine', N'U') IS NULL
    OR COL_LENGTH(N'dbo.InventoryOperation', N'ReversesOperationId') IS NULL
    OR COL_LENGTH(N'dbo.InventoryOperation', N'ReversalReason') IS NULL
    OR COL_LENGTH(N'dbo.InventoryLedger', N'ReversesLedgerId') IS NULL
    THROW 51060, 'The inventory document schema is missing.', 1;
GO

DECLARE @Columns TABLE (
    TableName sysname, ColumnName sysname, TypeName sysname, IsNullable bit,
    MaxLength smallint, ExpectedPrecision tinyint, ExpectedScale tinyint
);
INSERT INTO @Columns VALUES
    (N'InventoryOperation', N'ReversesOperationId', N'uniqueidentifier', 1, NULL, NULL, NULL),
    (N'InventoryOperation', N'ReversalReason', N'nvarchar', 1, 500, NULL, NULL),
    (N'InventoryLedger', N'ReversesLedgerId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryDocument', N'Id', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryDocument', N'DocumentType', N'varchar', 0, 40, NULL, NULL),
    (N'InventoryDocument', N'DocumentDate', N'date', 0, NULL, NULL, NULL),
    (N'InventoryDocument', N'State', N'tinyint', 0, NULL, NULL, NULL),
    (N'InventoryDocument', N'Revision', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryDocument', N'DependsOnDocumentId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryDocument', N'NegativeAdjustmentReason', N'nvarchar', 1, 500, NULL, NULL),
    (N'InventoryDocument', N'ConfirmedCurrency', N'char', 1, 3, NULL, NULL),
    (N'InventoryDocument', N'PostedOperationId', N'uniqueidentifier', 1, NULL, NULL, NULL),
    (N'InventoryDocument', N'ReversalOperationId', N'uniqueidentifier', 1, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'DocumentId', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'LineId', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'WarehouseId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'ProductId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'UnitMeasureId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'Quantity', N'decimal', 0, NULL, 19, 6),
    (N'InventoryDocumentLine', N'AcquisitionUnitCost', N'decimal', 1, NULL, 19, 6),
    (N'InventoryDocumentLine', N'ReservationOrderId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'ReservationLineId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'OriginalLedgerId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'SnapshotBaseUnitMeasureId', N'int', 1, NULL, NULL, NULL),
    (N'InventoryDocumentLine', N'SnapshotFactor', N'decimal', 1, NULL, 19, 9),
    (N'InventoryDocumentLine', N'SnapshotBaseQuantity', N'decimal', 1, NULL, 19, 6);

IF EXISTS (
    SELECT 1 FROM @Columns AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.columns AS actual
        WHERE actual.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND actual.name = expected.ColumnName
            AND TYPE_NAME(actual.user_type_id) = expected.TypeName
            AND actual.is_nullable = expected.IsNullable
            AND (expected.MaxLength IS NULL OR actual.max_length = expected.MaxLength)
            AND (expected.ExpectedPrecision IS NULL OR actual.precision = expected.ExpectedPrecision)
            AND (expected.ExpectedScale IS NULL OR actual.scale = expected.ExpectedScale)
            AND (expected.ColumnName <> N'Id' OR actual.is_identity = 1)
    )
)
    THROW 51062, 'A document or reversal column does not match its persisted contract.', 1;

DECLARE @Keys TABLE (TableName sysname, KeyColumns nvarchar(100), FilterColumn sysname NULL);
INSERT INTO @Keys VALUES
    (N'InventoryDocument', N'Id', NULL),
    (N'InventoryDocumentLine', N'DocumentId,LineId', NULL),
    (N'InventoryDocument', N'PostedOperationId', N'PostedOperationId'),
    (N'InventoryDocument', N'ReversalOperationId', N'ReversalOperationId'),
    (N'InventoryOperation', N'ReversesOperationId', N'ReversesOperationId'),
    (N'InventoryLedger', N'ReversesLedgerId', N'ReversesLedgerId');

IF EXISTS (
    SELECT 1 FROM @Keys AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes AS idx
        JOIN sys.index_columns AS keycol ON keycol.object_id = idx.object_id AND keycol.index_id = idx.index_id
        JOIN sys.columns AS col ON col.object_id = idx.object_id AND col.column_id = keycol.column_id
        WHERE idx.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND idx.is_unique = 1 AND idx.is_disabled = 0 AND idx.ignore_dup_key = 0 AND keycol.key_ordinal > 0
            AND ((expected.FilterColumn IS NULL AND idx.is_primary_key = 1 AND idx.has_filter = 0)
                OR (idx.has_filter = 1 AND REPLACE(TRANSLATE(idx.filter_definition, N'[]()', N'    '), N' ', N'')
                    = expected.FilterColumn + N'ISNOTNULL'))
        GROUP BY idx.index_id
        HAVING STRING_AGG(col.name, N',') WITHIN GROUP (ORDER BY keycol.key_ordinal) = expected.KeyColumns
    )
)
    THROW 51063, 'A document or reversal identity is not enforced.', 1;

DECLARE @ForeignKeys TABLE (
    SourceTable sysname, SourceColumns nvarchar(100), TargetTable sysname, TargetColumns nvarchar(100)
);
INSERT INTO @ForeignKeys VALUES
    (N'InventoryDocument', N'DependsOnDocumentId', N'InventoryDocument', N'Id'),
    (N'InventoryDocument', N'PostedOperationId', N'InventoryOperation', N'OperationId'),
    (N'InventoryDocument', N'ReversalOperationId', N'InventoryOperation', N'OperationId'),
    (N'InventoryDocumentLine', N'DocumentId', N'InventoryDocument', N'Id'),
    (N'InventoryDocumentLine', N'WarehouseId', N'Warehouse', N'Id'),
    (N'InventoryDocumentLine', N'ProductId', N'Product', N'Id'),
    (N'InventoryDocumentLine', N'UnitMeasureId', N'UnitMeasure', N'Id'),
    (N'InventoryDocumentLine', N'SnapshotBaseUnitMeasureId', N'UnitMeasure', N'Id'),
    (N'InventoryDocumentLine', N'ReservationOrderId,ReservationLineId', N'InventoryReservation', N'OrderId,LineId'),
    (N'InventoryDocumentLine', N'OriginalLedgerId', N'InventoryLedger', N'Id'),
    (N'InventoryOperation', N'ReversesOperationId', N'InventoryOperation', N'OperationId'),
    (N'InventoryLedger', N'ReversesLedgerId', N'InventoryLedger', N'Id');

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
    THROW 51064, 'A document or reversal reference is not enforced.', 1;

IF 3 <> (
    SELECT COUNT(DISTINCT evt.type_desc)
    FROM sys.triggers AS triggerInfo
    JOIN sys.trigger_events AS evt ON evt.object_id = triggerInfo.object_id
    WHERE triggerInfo.parent_id = OBJECT_ID(N'dbo.InventoryDocumentLine', N'U')
        AND triggerInfo.is_disabled = 0 AND evt.type_desc IN (N'INSERT', N'UPDATE', N'DELETE')
)
    THROW 51065, 'Document lines are missing protection after confirmation or cancellation.', 1;

PRINT '02D-MIG document and reversal columns, keys, references and line protection match the contract.';
GO

IF EXISTS (
    SELECT 1 FROM dbo.InventoryDocument AS document
    WHERE document.State NOT BETWEEN 1 AND 5
        OR document.Revision < CASE WHEN document.State = 5 THEN 4 WHEN document.State = 3 THEN 3
            WHEN document.State = 4 AND document.ConfirmedCurrency IS NOT NULL THEN 3 WHEN document.State IN (2, 4) THEN 2 ELSE 1 END
        OR (document.State = 1 AND document.ConfirmedCurrency IS NOT NULL)
        OR (document.State IN (2, 3, 5) AND document.ConfirmedCurrency IS NULL)
        OR (document.State IN (1, 2, 4) AND document.PostedOperationId IS NOT NULL)
        OR (document.State IN (3, 5) AND document.PostedOperationId IS NULL)
        OR (document.State <> 5 AND document.ReversalOperationId IS NOT NULL)
        OR (document.State = 5 AND document.ReversalOperationId IS NULL)
        OR (document.ConfirmedCurrency IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM dbo.InventoryDocumentLine AS line WHERE line.DocumentId = document.Id))
)
    THROW 51066, 'Document state disagrees with its confirmation, posted operation or reversal.', 1;

-- Multiply integer-scaled quantities and factors to avoid SQL Server reduction of their combined scale.
IF EXISTS (
    SELECT 1
    FROM dbo.InventoryDocumentLine AS line
    JOIN dbo.InventoryDocument AS document ON document.Id = line.DocumentId
    WHERE (document.ConfirmedCurrency IS NULL
            AND (line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotFactor IS NOT NULL OR line.SnapshotBaseQuantity IS NOT NULL))
        OR (document.ConfirmedCurrency IS NOT NULL
            AND (line.SnapshotBaseUnitMeasureId IS NULL OR line.SnapshotFactor IS NULL OR line.SnapshotBaseQuantity IS NULL
                OR line.SnapshotFactor <= 0 OR line.SnapshotBaseQuantity <= 0
                OR (line.UnitMeasureId = line.SnapshotBaseUnitMeasureId AND line.SnapshotFactor <> 1)
                OR CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                    <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000))
)
    THROW 51067, 'A frozen UOM snapshot is missing, unexpected, or inexact.', 1;

DECLARE @AmountReceiptDocuments TABLE (Id bigint PRIMARY KEY);
IF COL_LENGTH(N'dbo.InventoryDocument', N'UsesAcquisitionAmounts') IS NOT NULL
    INSERT @AmountReceiptDocuments EXEC sys.sp_executesql N'SELECT Id FROM dbo.InventoryDocument WHERE UsesAcquisitionAmounts = 1;';

IF EXISTS (
    SELECT 1 FROM dbo.InventoryDocument AS document
    JOIN dbo.InventoryOperation AS posted ON posted.OperationId = document.PostedOperationId
    LEFT JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = document.ReversalOperationId
    WHERE posted.DocumentId <> document.Id OR posted.DocumentType <> document.DocumentType
        OR posted.DocumentDate IS NULL OR posted.DocumentDate <> document.DocumentDate
        OR posted.BaseCurrency <> document.ConfirmedCurrency OR posted.ReversesOperationId IS NOT NULL
        OR EXISTS (SELECT CONVERT(varbinary(500), posted.NegativeAdjustmentReason)
            EXCEPT SELECT CONVERT(varbinary(500), document.NegativeAdjustmentReason))
        OR (document.State = 3 AND document.DependsOnDocumentId IS NOT NULL AND NOT EXISTS (
            SELECT 1 FROM dbo.InventoryDocument AS parent WHERE parent.Id = document.DependsOnDocumentId AND parent.State = 3))
        OR (document.State = 5 AND (reversal.ReversesOperationId IS NULL
            OR reversal.ReversesOperationId <> posted.OperationId OR reversal.DocumentType <> 'InventoryReversal'
            OR reversal.DocumentId <> document.Id OR reversal.DocumentDate IS NULL OR reversal.DocumentDate <> reversal.BusinessDate))
)
    OR EXISTS (
        SELECT 1 FROM dbo.InventoryDocument AS document
        JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
        LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = document.PostedOperationId AND ledger.LineId = line.LineId
        WHERE document.PostedOperationId IS NOT NULL
            AND (ledger.Id IS NULL OR ledger.WarehouseId <> line.WarehouseId OR ledger.ProductId <> line.ProductId
                OR ledger.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId
                OR (document.DocumentType <> 'StockCountVariance' AND SIGN(ledger.QuantityDelta) <>
                    CASE WHEN document.DocumentType IN ('GoodsReceive', 'SalesReturn', 'TransferIn', 'PositiveAdjustment') THEN 1 ELSE -1 END)
                OR ABS(ledger.QuantityDelta) <> line.SnapshotBaseQuantity
                OR EXISTS (SELECT ledger.AcquisitionUnitCost EXCEPT SELECT line.AcquisitionUnitCost)
                OR (document.DocumentType = 'GoodsReceive' AND NOT EXISTS (
                        SELECT 1 FROM @AmountReceiptDocuments AS amountDoc WHERE amountDoc.Id = document.Id) AND
                    (line.AcquisitionUnitCost IS NULL OR ledger.UnitCost IS NULL OR ledger.UnitCost <> line.AcquisitionUnitCost))
                OR ledger.ReversesLedgerId IS NOT NULL
                OR ISNULL(ledger.ReservationOrderId, 0) <> ISNULL(line.ReservationOrderId, 0)
                OR ISNULL(ledger.ReservationLineId, 0) <> ISNULL(line.ReservationLineId, 0)
                OR ISNULL(ledger.OriginalLedgerId, 0) <> ISNULL(line.OriginalLedgerId, 0))
    )
    OR EXISTS (
        SELECT 1 FROM dbo.InventoryDocument AS document
        JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = document.PostedOperationId
        LEFT JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id AND line.LineId = ledger.LineId
        WHERE line.LineId IS NULL
    )
    THROW 51068, 'A posted operation or its movements disagree with the confirmed document.', 1;

IF COL_LENGTH(N'dbo.InventoryDocument', N'UsesAcquisitionAmounts') IS NOT NULL
BEGIN
    IF NOT EXISTS (
        SELECT 1 FROM sys.columns AS col JOIN sys.types AS typ ON typ.user_type_id = col.user_type_id
        WHERE col.object_id = OBJECT_ID(N'dbo.InventoryDocumentReceiptAmount', N'U') AND col.name = N'Amount'
            AND typ.name = N'decimal' AND col.precision = 28 AND col.scale = 6 AND col.is_nullable = 0
    ) OR NOT EXISTS (
        SELECT 1 FROM sys.foreign_keys WHERE name = N'FK_InventoryDocumentReceiptAmount_Line' AND is_disabled = 0 AND is_not_trusted = 0
    ) THROW 51060, 'The receipt amount schema is missing or has incompatible precision.', 1;

    -- Keep the legacy schema oracle executable against pre-0900 history. Calculate the
    -- expected cost independently by dividing out the integer remainder before rounding.
    EXEC sys.sp_executesql N'
        IF EXISTS (
            SELECT 1 FROM dbo.InventoryDocumentReceiptAmount AS acquisition
            JOIN dbo.InventoryDocument AS document ON document.Id = acquisition.DocumentId
            WHERE document.UsesAcquisitionAmounts = 0 OR document.State NOT IN (3, 5)
        ) OR EXISTS (
            SELECT 1 FROM dbo.InventoryDocument AS document
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
            LEFT JOIN dbo.InventoryDocumentReceiptAmount AS acquisition
                ON acquisition.DocumentId = line.DocumentId AND acquisition.LineId = line.LineId
            LEFT JOIN dbo.InventoryLedger AS movement
                ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
            CROSS APPLY (VALUES (
                CONVERT(decimal(28,0), acquisition.Amount * 1000000) * 1000000,
                NULLIF(CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000), 0)
            )) AS scaled(Numerator, Denominator)
            CROSS APPLY (VALUES (CASE WHEN scaled.Numerator < 10000000000000000000 * scaled.Denominator
                THEN scaled.Numerator END)) AS safe(Numerator)
            CROSS APPLY (VALUES (safe.Numerator % scaled.Denominator)) AS fraction(Remainder)
            CROSS APPLY (VALUES (CONVERT(decimal(19,0), (safe.Numerator - fraction.Remainder) / scaled.Denominator))) AS result(Quotient)
            CROSS APPLY (VALUES (result.Quotient + CASE
                WHEN fraction.Remainder * 2 > scaled.Denominator OR
                    (fraction.Remainder * 2 = scaled.Denominator AND result.Quotient % 2 = 1) THEN 1 ELSE 0 END
            )) AS rounded(Cost)
            WHERE document.UsesAcquisitionAmounts = 1 AND (line.AcquisitionUnitCost IS NOT NULL OR
                (document.PostedOperationId IS NOT NULL AND (acquisition.Amount IS NULL OR movement.ValueDelta IS NULL
                    OR acquisition.Amount <> movement.ValueDelta OR rounded.Cost IS NULL OR movement.UnitCost IS NULL
                    OR movement.UnitCost * 1000000 <> rounded.Cost)))
        ) THROW 51068, ''An amount-bearing receipt disagrees with its gross acquisition movement or exact descriptive cost.'', 1;';
END;

IF EXISTS (
    SELECT 1
    FROM dbo.InventoryOperation AS reversal
    JOIN dbo.InventoryOperation AS original ON original.OperationId = reversal.ReversesOperationId
    WHERE original.ReversesOperationId IS NOT NULL OR reversal.BaseCurrency <> original.BaseCurrency
        OR reversal.ReversalReason IS NULL OR LEN(reversal.ReversalReason) = 0
)
    OR EXISTS (
        SELECT 1
        FROM dbo.InventoryLedger AS compensation
        JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = compensation.OperationId
        LEFT JOIN dbo.InventoryLedger AS original ON original.Id = compensation.ReversesLedgerId
        WHERE (reversal.ReversesOperationId IS NULL AND
                (compensation.ReversesLedgerId IS NOT NULL
                    OR (compensation.ReservationOrderId IS NOT NULL AND compensation.QuantityDelta > 0)))
            OR (reversal.ReversesOperationId IS NOT NULL
                AND (original.Id IS NULL OR original.OperationId <> reversal.ReversesOperationId OR original.ReversesLedgerId IS NOT NULL
                    OR compensation.LineId <> original.LineId
                    OR compensation.WarehouseId <> original.WarehouseId OR compensation.ProductId <> original.ProductId
                    OR compensation.BaseUnitMeasureId <> original.BaseUnitMeasureId OR compensation.QuantityDelta <> -original.QuantityDelta
                    OR original.ValueDelta IS NULL OR compensation.ValueDelta IS NULL OR compensation.ValueDelta <> -original.ValueDelta
                    OR original.UnitCost IS NULL OR compensation.UnitCost IS NULL OR compensation.UnitCost <> original.UnitCost
                    OR ISNULL(compensation.ReservationOrderId, 0) <> ISNULL(original.ReservationOrderId, 0)
                    OR ISNULL(compensation.ReservationLineId, 0) <> ISNULL(original.ReservationLineId, 0)
                    OR EXISTS (SELECT 1 FROM dbo.InventoryValueAdjustment AS adjustment WHERE adjustment.ReceiptLedgerId = original.Id)))
    )
    OR EXISTS (
        SELECT 1
        FROM dbo.InventoryOperation AS reversal
        JOIN dbo.InventoryLedger AS original ON original.OperationId = reversal.ReversesOperationId
        LEFT JOIN dbo.InventoryLedger AS compensation ON compensation.OperationId = reversal.OperationId AND compensation.ReversesLedgerId = original.Id
        WHERE compensation.Id IS NULL
    )
    THROW 51069, 'A reversal fails exact compensation or attempts to reverse an earlier deficit settlement receipt.', 1;

SELECT State, COUNT_BIG(*) AS Documents FROM dbo.InventoryDocument GROUP BY State ORDER BY State;
SELECT COUNT_BIG(*) AS FrozenLines FROM dbo.InventoryDocumentLine WHERE SnapshotFactor IS NOT NULL;
SELECT COUNT_BIG(*) AS CompensatingMovements, SUM(QuantityDelta) AS SignedQuantity, SUM(ValueDelta) AS SignedValue
FROM dbo.InventoryLedger WHERE ReversesLedgerId IS NOT NULL;
PRINT '02D-REV SQL document snapshots, posting identities and exact compensation reconcile.';
GO
