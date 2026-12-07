SET NOCOUNT ON;

IF OBJECT_ID('dbo.CommercialReturn', 'U') IS NULL
    OR NOT EXISTS (SELECT 1 FROM dbo.NumberSequence WHERE SequenceKey = 'CommercialReturn')
    OR (SELECT COUNT(*) FROM sys.triggers WHERE is_disabled = 0 AND name IN (
        'TR_CommercialReturn_Binding', 'TR_CommercialReturn_Document', 'TR_CommercialReturn_Line')) <> 3
    THROW 51981, 'Missing commercial return metadata, number sequence or enabled guards.', 1;
GO

IF EXISTS (
    SELECT 1
    FROM dbo.CommercialReturn AS metadata
    JOIN dbo.InventoryDocument AS returned ON returned.Id = metadata.DocumentId
    LEFT JOIN dbo.InventoryDocument AS original ON original.Id = returned.DependsOnDocumentId
    LEFT JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = original.Id
    LEFT JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = receipt.PurchaseOrderId
    LEFT JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = original.Id
    LEFT JOIN dbo.SalesOrder AS sale ON sale.Id = delivery.SalesOrderId
    WHERE NOT ((returned.DocumentType = 'PurchaseReturn' AND original.DocumentType = 'GoodsReceive'
                AND purchase.WarehouseId IS NOT NULL AND purchase.WarehouseId = metadata.WarehouseId)
            OR (returned.DocumentType = 'SalesReturn' AND original.DocumentType = 'Delivery'
                AND sale.WarehouseId IS NOT NULL AND sale.WarehouseId = metadata.WarehouseId))
        OR original.Id IS NULL OR original.PostedOperationId IS NULL
        OR (returned.State IN (1, 2, 3) AND original.State <> 3)
        OR returned.UsesAcquisitionAmounts <> 0 OR returned.NegativeAdjustmentReason IS NOT NULL
        OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id)
        OR EXISTS (
            SELECT OriginalLedgerId FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id
            GROUP BY OriginalLedgerId HAVING COUNT(*) > 1)
) THROW 51982, 'Commercial return header does not agree with its eligible commercial source.', 1;

IF EXISTS (
    SELECT 1
    FROM dbo.CommercialReturn AS metadata
    JOIN dbo.InventoryDocument AS returned ON returned.Id = metadata.DocumentId
    JOIN dbo.InventoryDocument AS original ON original.Id = returned.DependsOnDocumentId
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
    LEFT JOIN dbo.InventoryLedger AS originMovement ON originMovement.Id = line.OriginalLedgerId
        AND originMovement.OperationId = original.PostedOperationId
    LEFT JOIN dbo.InventoryDocumentLine AS originLine ON originLine.DocumentId = original.Id AND originLine.LineId = originMovement.LineId
    WHERE originLine.LineId IS NULL OR originMovement.ValueDelta IS NULL OR originMovement.UnitCost IS NULL
        OR line.WarehouseId <> metadata.WarehouseId OR line.WarehouseId <> originLine.WarehouseId
        OR line.ProductId <> originLine.ProductId OR line.AcquisitionUnitCost IS NOT NULL
        OR line.ReservationOrderId IS NOT NULL OR line.ReservationLineId IS NOT NULL
        OR line.UnitMeasureId NOT IN (originLine.UnitMeasureId, originLine.SnapshotBaseUnitMeasureId)
        OR (returned.ConfirmedCurrency IS NULL AND line.SnapshotBaseQuantity IS NOT NULL)
        OR (returned.ConfirmedCurrency IS NOT NULL AND (
            line.SnapshotBaseQuantity IS NULL OR line.SnapshotBaseUnitMeasureId <> originLine.SnapshotBaseUnitMeasureId
            OR line.SnapshotFactor <> CASE WHEN line.UnitMeasureId = originLine.SnapshotBaseUnitMeasureId THEN 1 ELSE originLine.SnapshotFactor END
            OR CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000))
) THROW 51983, 'Commercial return line source identity or frozen unit facts are inconsistent.', 1;

IF EXISTS (
    SELECT 1
    FROM dbo.CommercialReturn AS metadata
    JOIN dbo.InventoryDocument AS returned ON returned.Id = metadata.DocumentId
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
    JOIN dbo.InventoryLedger AS originMovement ON originMovement.Id = line.OriginalLedgerId
    LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = returned.PostedOperationId AND movement.LineId = line.LineId
    LEFT JOIN dbo.InventoryLedger AS compensation ON compensation.OperationId = returned.ReversalOperationId AND compensation.LineId = line.LineId
    WHERE returned.State IN (3, 5) AND (
        movement.Id IS NULL OR movement.OriginalLedgerId IS NULL OR movement.OriginalLedgerId <> originMovement.Id
        OR movement.ValueDelta IS NULL OR movement.UnitCost IS NULL OR movement.UnitCost <> originMovement.UnitCost
        OR movement.WarehouseId <> originMovement.WarehouseId OR movement.ProductId <> originMovement.ProductId
        OR movement.ReservationOrderId IS NOT NULL OR movement.ReservationLineId IS NOT NULL
        OR movement.BaseUnitMeasureId <> originMovement.BaseUnitMeasureId
        OR movement.QuantityDelta <> CASE WHEN returned.DocumentType = 'PurchaseReturn' THEN -line.SnapshotBaseQuantity ELSE line.SnapshotBaseQuantity END
        OR (returned.DocumentType = 'PurchaseReturn' AND movement.ValueDelta > 0)
        OR (returned.DocumentType = 'SalesReturn' AND movement.ValueDelta < 0)
        OR (returned.State = 5 AND (compensation.Id IS NULL OR compensation.ReversesLedgerId IS NULL
            OR compensation.ReversesLedgerId <> movement.Id OR compensation.QuantityDelta <> -movement.QuantityDelta
            OR compensation.ValueDelta IS NULL OR compensation.ValueDelta <> -movement.ValueDelta)))
) THROW 51984, 'Commercial return posting or compensation disagrees with the original ledger line.', 1;

-- Reconcile the allocation at each posting and reversal position, including other ledger
-- returns that consumed the same originating quantity and value.
WITH ManagedOrigins AS (
    SELECT DISTINCT line.OriginalLedgerId
    FROM dbo.CommercialReturn AS metadata
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = metadata.DocumentId
), Returned AS (
    SELECT movement.Id, movement.OperationId, movement.OriginalLedgerId,
        ABS(movement.QuantityDelta) AS Quantity, ABS(movement.ValueDelta) AS Value
    FROM dbo.InventoryLedger AS movement
    JOIN ManagedOrigins AS origins ON origins.OriginalLedgerId = movement.OriginalLedgerId
), Events AS (
    SELECT Id, OperationId, OriginalLedgerId, Quantity, Value FROM Returned
    UNION ALL
    SELECT compensation.Id, compensation.OperationId, returned.OriginalLedgerId,
        -ABS(compensation.QuantityDelta), -ABS(compensation.ValueDelta)
    FROM Returned AS returned
    JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = returned.Id
), Operations AS (
    SELECT MAX(Id) AS LastId, OriginalLedgerId, SUM(Quantity) AS Quantity, SUM(Value) AS Value,
        COUNT_BIG(*) - COUNT_BIG(Value) AS UnvaluedEvents
    FROM Events
    GROUP BY OriginalLedgerId, OperationId
), Effective AS (
    SELECT OriginalLedgerId,
        SUM(Quantity) OVER (PARTITION BY OriginalLedgerId ORDER BY LastId ROWS UNBOUNDED PRECEDING) AS Quantity,
        SUM(Value) OVER (PARTITION BY OriginalLedgerId ORDER BY LastId ROWS UNBOUNDED PRECEDING) AS Value,
        SUM(UnvaluedEvents) OVER (PARTITION BY OriginalLedgerId ORDER BY LastId ROWS UNBOUNDED PRECEDING) AS UnvaluedEvents
    FROM Operations
)
SELECT original.Id, effective.Quantity, effective.Value, effective.UnvaluedEvents,
    ABS(original.QuantityDelta) AS OriginalQuantity, ABS(original.ValueDelta) AS OriginalValue
INTO #CommercialReturnAllocation
FROM Effective AS effective
JOIN dbo.InventoryLedger AS original ON original.Id = effective.OriginalLedgerId;

IF EXISTS (SELECT 1 FROM #CommercialReturnAllocation WHERE Quantity < 0 OR Quantity > OriginalQuantity
    OR Value < 0 OR Value > OriginalValue OR UnvaluedEvents <> 0)
    THROW 51985, 'Effective linked returns exceed the source quantity or recorded value.', 1;

-- Scale to integers before multiplying. Split source value into a whole amount per
-- source micro-unit and a remainder to keep the largest product within decimal(38,0).
IF EXISTS (
    SELECT 1 FROM #CommercialReturnAllocation AS allocation
    CROSS APPLY (VALUES (CONVERT(decimal(19,0), allocation.OriginalQuantity * 1000000),
        CONVERT(decimal(19,0), allocation.Quantity * 1000000), CONVERT(decimal(28,0), allocation.OriginalValue * 1000000)))
        AS units(SourceQuantity, ReturnedQuantity, SourceValue)
    CROSS APPLY (VALUES (units.SourceValue % units.SourceQuantity)) AS source(RemainingValue)
    CROSS APPLY (VALUES (source.RemainingValue * units.ReturnedQuantity,
        CONVERT(decimal(28,0), (units.SourceValue - source.RemainingValue) / units.SourceQuantity) * units.ReturnedQuantity))
        AS portions(FractionalNumerator, WholeAmount)
    CROSS APPLY (VALUES (portions.FractionalNumerator % units.SourceQuantity)) AS pending(Remainder)
    CROSS APPLY (VALUES (portions.WholeAmount + CONVERT(decimal(19,0),
        (portions.FractionalNumerator - pending.Remainder) / units.SourceQuantity))) AS result(FloorAmount)
    WHERE CONVERT(decimal(28,0), allocation.Value * 1000000) <> result.FloorAmount + CASE
        WHEN pending.Remainder * 2 > units.SourceQuantity
            OR (pending.Remainder * 2 = units.SourceQuantity AND result.FloorAmount % 2 = 1) THEN 1 ELSE 0 END
) THROW 51985, 'Effective linked returns disagree with cumulative original-value allocation.', 1;

DROP TABLE #CommercialReturnAllocation;
PRINT '05A-ORACLE-01 PASS: commercial source, snapshots, exact return allocations and compensation reconcile';
