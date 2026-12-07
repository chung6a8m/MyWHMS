SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.InventoryReservationOrder', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryReservation', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryNegativePolicy', N'U') IS NULL
    OR OBJECT_ID(N'dbo.InventoryNegativePolicyAudit', N'U') IS NULL
    OR COL_LENGTH(N'dbo.InventoryBalance', N'ReservedQuantity') IS NULL
    OR COL_LENGTH(N'dbo.InventoryLedger', N'ReservationOrderId') IS NULL
    OR COL_LENGTH(N'dbo.InventoryLedger', N'ReservationLineId') IS NULL
    OR COL_LENGTH(N'dbo.InventoryOperation', N'NegativeAdjustmentReason') IS NULL
    THROW 51040, 'The inventory reservation schema is missing.', 1;
GO

DECLARE @Columns TABLE (
    TableName sysname, ColumnName sysname, TypeName sysname, IsNullable bit,
    MaxLength smallint, ExpectedPrecision tinyint, ExpectedScale tinyint
);
INSERT INTO @Columns VALUES
    (N'InventoryBalance', N'ReservedQuantity', N'decimal', 0, NULL, 19, 6),
    (N'InventoryLedger', N'ReservationOrderId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryLedger', N'ReservationLineId', N'bigint', 1, NULL, NULL, NULL),
    (N'InventoryOperation', N'NegativeAdjustmentReason', N'nvarchar', 1, 500, NULL, NULL),
    (N'InventoryReservationOrder', N'OrderId', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryReservationOrder', N'ReleaseAction', N'tinyint', 1, NULL, NULL, NULL),
    (N'InventoryReservation', N'OrderId', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryReservation', N'LineId', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryReservation', N'WarehouseId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryReservation', N'ProductId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryReservation', N'BaseUnitMeasureId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryReservation', N'OriginalQuantity', N'decimal', 0, NULL, 19, 6),
    (N'InventoryReservation', N'RemainingQuantity', N'decimal', 0, NULL, 19, 6),
    (N'InventoryReservation', N'ReleasedQuantity', N'decimal', 0, NULL, 19, 6),
    (N'InventoryNegativePolicy', N'WarehouseId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryNegativePolicy', N'ProductId', N'int', 1, NULL, NULL, NULL),
    (N'InventoryNegativePolicy', N'AllowNegative', N'bit', 0, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'Id', N'bigint', 0, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'WarehouseId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'ProductId', N'int', 1, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'PreviousAllowNegative', N'bit', 1, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'AllowNegative', N'bit', 1, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'Reason', N'nvarchar', 0, 500, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'ActorUserId', N'int', 0, NULL, NULL, NULL),
    (N'InventoryNegativePolicyAudit', N'ChangedAtUtc', N'datetime2', 0, NULL, NULL, 7);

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
    THROW 51041, 'A reservation or negative-policy column does not match its persisted contract.', 1;

DECLARE @Keys TABLE (TableName sysname, KeyColumns nvarchar(100), MustBePrimary bit);
INSERT INTO @Keys VALUES
    (N'InventoryReservationOrder', N'OrderId', 1),
    (N'InventoryReservation', N'OrderId,LineId', 1),
    (N'InventoryNegativePolicy', N'WarehouseId,ProductId', 0),
    (N'InventoryNegativePolicyAudit', N'Id', 1);

IF EXISTS (
    SELECT 1 FROM @Keys AS expected
    WHERE NOT EXISTS (
        SELECT 1 FROM sys.indexes AS idx
        JOIN sys.index_columns AS keycol ON keycol.object_id = idx.object_id AND keycol.index_id = idx.index_id
        JOIN sys.columns AS col ON col.object_id = idx.object_id AND col.column_id = keycol.column_id
        WHERE idx.object_id = OBJECT_ID(N'dbo.' + QUOTENAME(expected.TableName), N'U')
            AND idx.is_unique = 1 AND idx.is_disabled = 0 AND idx.has_filter = 0 AND idx.ignore_dup_key = 0
            AND idx.is_primary_key >= expected.MustBePrimary AND keycol.key_ordinal > 0
        GROUP BY idx.index_id
        HAVING STRING_AGG(col.name, N',') WITHIN GROUP (ORDER BY keycol.key_ordinal) = expected.KeyColumns
    )
)
    THROW 51042, 'A reservation, policy, or audit key is not enforced.', 1;

DECLARE @ForeignKeys TABLE (
    SourceTable sysname, SourceColumns nvarchar(100), TargetTable sysname, TargetColumns nvarchar(100)
);
INSERT INTO @ForeignKeys VALUES
    (N'InventoryReservation', N'OrderId', N'InventoryReservationOrder', N'OrderId'),
    (N'InventoryReservation', N'WarehouseId,ProductId', N'InventoryBalance', N'WarehouseId,ProductId'),
    (N'InventoryReservation', N'BaseUnitMeasureId', N'UnitMeasure', N'Id'),
    (N'InventoryLedger', N'ReservationOrderId,ReservationLineId', N'InventoryReservation', N'OrderId,LineId'),
    (N'InventoryNegativePolicy', N'WarehouseId', N'Warehouse', N'Id'),
    (N'InventoryNegativePolicy', N'ProductId', N'Product', N'Id');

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
    THROW 51043, 'A reservation or negative-policy foreign key is not enforced.', 1;

IF 2 <> (
    SELECT COUNT(DISTINCT evt.type_desc)
    FROM sys.triggers AS triggerInfo
    JOIN sys.trigger_events AS evt ON evt.object_id = triggerInfo.object_id
    WHERE triggerInfo.parent_id = OBJECT_ID(N'dbo.InventoryNegativePolicyAudit', N'U')
        AND triggerInfo.is_disabled = 0 AND evt.type_desc IN (N'UPDATE', N'DELETE')
)
    THROW 51044, 'The negative-policy audit is missing update or delete protection.', 1;

PRINT '02B-MIG reservation and negative-policy columns, keys, references and audit protection match the schema contract.';
GO

-- Recompute the reservation projection from its source rows, including retained zero balances.
IF EXISTS (
    SELECT 1 FROM (
        SELECT WarehouseId, ProductId, MIN(BaseUnitMeasureId) AS MinBaseUnit,
            MAX(BaseUnitMeasureId) AS MaxBaseUnit, SUM(RemainingQuantity) AS Quantity
        FROM dbo.InventoryReservation
        GROUP BY WarehouseId, ProductId
    ) AS reserved
    FULL JOIN dbo.InventoryBalance AS balance
        ON balance.WarehouseId = reserved.WarehouseId AND balance.ProductId = reserved.ProductId
    WHERE balance.ProductId IS NULL OR balance.ReservedQuantity <> COALESCE(reserved.Quantity, 0)
        OR balance.BaseUnitMeasureId <> reserved.MinBaseUnit OR balance.BaseUnitMeasureId <> reserved.MaxBaseUnit
        OR balance.ReservedQuantity < 0
        OR (balance.ReservedQuantity > 0 AND balance.OnHandQuantity < balance.ReservedQuantity)
)
    THROW 51045, 'Reservation rows disagree with reserved balance, base unit, or protected stock.', 1;

-- WHMS-02D adds positive reservation-linked compensation without changing the net fulfillment formula.
DECLARE @ReversalLines TABLE (LedgerId bigint PRIMARY KEY);
IF COL_LENGTH(N'dbo.InventoryLedger', N'ReversesLedgerId') IS NOT NULL
    INSERT INTO @ReversalLines EXEC(N'SELECT Id FROM dbo.InventoryLedger WHERE ReversesLedgerId IS NOT NULL;');

IF EXISTS (
    SELECT 1
    FROM dbo.InventoryLedger AS ledger
    LEFT JOIN dbo.InventoryReservation AS reservation
        ON reservation.OrderId = ledger.ReservationOrderId AND reservation.LineId = ledger.ReservationLineId
    LEFT JOIN @ReversalLines AS reversal ON reversal.LedgerId = ledger.Id
    WHERE (ledger.ReservationOrderId IS NOT NULL OR ledger.ReservationLineId IS NOT NULL)
        AND (reservation.OrderId IS NULL OR (ledger.QuantityDelta >= 0 AND reversal.LedgerId IS NULL)
            OR reservation.WarehouseId <> ledger.WarehouseId OR reservation.ProductId <> ledger.ProductId
            OR reservation.BaseUnitMeasureId <> ledger.BaseUnitMeasureId)
)
    THROW 51046, 'A linked stock issue does not match its reservation line.', 1;

-- Released stock is distinct from stock consumed by fulfillment.
IF EXISTS (
    SELECT 1
    FROM dbo.InventoryReservation AS reservation
    JOIN dbo.InventoryReservationOrder AS reservationOrder ON reservationOrder.OrderId = reservation.OrderId
    LEFT JOIN (
        SELECT ReservationOrderId, ReservationLineId, -SUM(QuantityDelta) AS ConsumedQuantity
        FROM dbo.InventoryLedger
        WHERE ReservationOrderId IS NOT NULL
        GROUP BY ReservationOrderId, ReservationLineId
    ) AS fulfillment
        ON fulfillment.ReservationOrderId = reservation.OrderId AND fulfillment.ReservationLineId = reservation.LineId
    WHERE reservation.OriginalQuantity <= 0 OR reservation.RemainingQuantity < 0 OR reservation.ReleasedQuantity < 0
        OR reservation.OriginalQuantity - reservation.RemainingQuantity - reservation.ReleasedQuantity
            <> COALESCE(fulfillment.ConsumedQuantity, 0)
        OR (reservationOrder.ReleaseAction IS NOT NULL AND reservation.RemainingQuantity <> 0)
        OR (reservationOrder.ReleaseAction IS NULL AND reservation.ReleasedQuantity <> 0)
)
    THROW 51047, 'Original reservation quantity disagrees with remaining, released and posted fulfillment.', 1;

SELECT COUNT_BIG(*) AS ReservationRows, SUM(RemainingQuantity) AS RemainingQuantity,
    SUM(ReleasedQuantity) AS ReleasedQuantity
FROM dbo.InventoryReservation;
SELECT COUNT_BIG(*) AS BalanceRows, SUM(ReservedQuantity) AS ReservedQuantity FROM dbo.InventoryBalance;
SELECT COUNT_BIG(*) AS FulfillmentRows, SUM(QuantityDelta) AS LedgerQuantity
FROM dbo.InventoryLedger WHERE ReservationOrderId IS NOT NULL;
PRINT '02B-RES SQL reserves and fulfillment reconcile with stock and ledger.';
GO
