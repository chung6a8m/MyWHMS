SET NOCOUNT ON;

IF OBJECT_ID('dbo.CommercialReturn', 'U') IS NULL
    OR NOT EXISTS (SELECT 1 FROM dbo.NumberSequence WHERE SequenceKey = 'CommercialReturn')
    OR (SELECT COUNT(*) FROM sys.triggers WHERE is_disabled = 0 AND name IN (
        'TR_CommercialReturn_Binding', 'TR_CommercialReturn_Document', 'TR_CommercialReturn_Line')) <> 3
    THROW 51981, 'Missing commercial return metadata, number sequence or enabled guards.', 1;
GO

-- Commercial workflow bindings identify managed sources independently of return metadata.
-- Internal stock fixtures can use the same return types with their own inventory-only sources.
SELECT source.Id, source.PostedOperationId, source.ReversalOperationId, source.State, source.DocumentType,
    source.ConfirmedCurrency, purchase.WarehouseId, purchase.Id AS OrderId, CONVERT(bigint, NULL) AS ReservationOrderId,
    CONVERT(varchar(14), 'PurchaseReturn') COLLATE Latin1_General_100_BIN2 AS ReturnType
INTO #CommercialSources
FROM dbo.PurchaseReceipt AS receipt
JOIN dbo.InventoryDocument AS source ON source.Id = receipt.DocumentId
JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = receipt.PurchaseOrderId
UNION ALL
SELECT source.Id, source.PostedOperationId, source.ReversalOperationId, source.State, source.DocumentType,
    source.ConfirmedCurrency, sale.WarehouseId, sale.Id, sale.ReservationOrderId, 'SalesReturn'
FROM dbo.SalesDelivery AS delivery
JOIN dbo.InventoryDocument AS source ON source.Id = delivery.DocumentId
JOIN dbo.SalesOrder AS sale ON sale.Id = delivery.SalesOrderId;

SELECT movement.Id, source.Id AS DocumentId
INTO #CommercialSourceMovements
FROM #CommercialSources AS source
JOIN dbo.InventoryLedger AS movement ON movement.OperationId = source.PostedOperationId;

SELECT candidate.Id
INTO #CommercialReturnCandidates
FROM (
    SELECT metadata.DocumentId AS Id FROM dbo.CommercialReturn AS metadata
    UNION
    SELECT returned.Id
    FROM dbo.InventoryDocument AS returned
    JOIN #CommercialSources AS source ON source.Id = returned.DependsOnDocumentId
    WHERE returned.DocumentType IN ('PurchaseReturn', 'SalesReturn')
    UNION
    SELECT returned.Id
    FROM dbo.InventoryDocument AS returned
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
    JOIN #CommercialSourceMovements AS source ON source.Id = line.OriginalLedgerId
    WHERE returned.DocumentType IN ('PurchaseReturn', 'SalesReturn')
    UNION
    SELECT operation.DocumentId
    FROM dbo.InventoryOperation AS operation
    JOIN dbo.InventoryLedger AS movement ON movement.OperationId = operation.OperationId
    JOIN #CommercialSourceMovements AS source ON source.Id = movement.OriginalLedgerId
    WHERE operation.SourceNamespace = 1 AND operation.DocumentType IN ('PurchaseReturn', 'SalesReturn')
) AS candidate;

IF EXISTS (
    SELECT 1
    FROM #CommercialReturnCandidates AS candidate
    LEFT JOIN dbo.InventoryDocument AS returned ON returned.Id = candidate.Id
    LEFT JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = candidate.Id
    WHERE returned.Id IS NULL OR metadata.DocumentId IS NULL
) OR EXISTS (
    SELECT 1 FROM dbo.CommercialReturn GROUP BY DocumentId HAVING COUNT_BIG(*) <> 1
) THROW 51986, 'Managed commercial return history requires exactly one matching inventory document and metadata row.', 1;

IF EXISTS (
    SELECT 1
    FROM #CommercialReturnCandidates AS candidate
    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = candidate.Id
    JOIN dbo.InventoryDocument AS returned ON returned.Id = candidate.Id
    LEFT JOIN #CommercialSources AS original ON original.Id = returned.DependsOnDocumentId
    LEFT JOIN dbo.InventoryOperation AS sourcePost ON sourcePost.OperationId = original.PostedOperationId
    LEFT JOIN dbo.InventoryOperation AS sourceReverse ON sourceReverse.OperationId = original.ReversalOperationId
    WHERE original.Id IS NULL OR sourcePost.OperationId IS NULL
        OR sourcePost.DocumentId <> original.Id OR sourcePost.SourceNamespace <> 1
        OR sourcePost.DocumentType <> original.DocumentType OR sourcePost.ReversesOperationId IS NOT NULL
        OR returned.DocumentType <> original.ReturnType
        OR NOT ((returned.DocumentType = 'PurchaseReturn' AND original.DocumentType = 'GoodsReceive')
            OR (returned.DocumentType = 'SalesReturn' AND original.DocumentType = 'Delivery'))
        OR original.WarehouseId <> metadata.WarehouseId
        OR original.State NOT IN (3, 5)
        OR (returned.State IN (1, 2, 3) AND original.State <> 3)
        OR (original.State = 5 AND (sourceReverse.OperationId IS NULL OR sourceReverse.DocumentId <> original.Id
            OR sourceReverse.SourceNamespace <> 1 OR sourceReverse.DocumentType <> 'InventoryReversal'
            OR sourceReverse.ReversesOperationId IS NULL OR sourceReverse.ReversesOperationId <> sourcePost.OperationId))
        OR (returned.ConfirmedCurrency IS NOT NULL AND (original.ConfirmedCurrency IS NULL
            OR returned.ConfirmedCurrency <> original.ConfirmedCurrency
            OR returned.ConfirmedCurrency <> sourcePost.BaseCurrency))
        OR returned.UsesAcquisitionAmounts <> 0 OR returned.NegativeAdjustmentReason IS NOT NULL
        OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id)
        OR EXISTS (
            SELECT OriginalLedgerId FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id
            GROUP BY OriginalLedgerId HAVING COUNT(*) > 1)
) THROW 51982, 'Commercial return header does not agree with its eligible commercial source.', 1;

IF EXISTS (
    SELECT 1
    FROM #CommercialReturnCandidates AS candidate
    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = candidate.Id
    JOIN dbo.InventoryDocument AS returned ON returned.Id = candidate.Id
    JOIN #CommercialSources AS original ON original.Id = returned.DependsOnDocumentId
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
    LEFT JOIN dbo.InventoryLedger AS originMovement ON originMovement.Id = line.OriginalLedgerId
        AND originMovement.OperationId = original.PostedOperationId
    LEFT JOIN dbo.InventoryDocumentLine AS originLine ON originLine.DocumentId = original.Id AND originLine.LineId = originMovement.LineId
    LEFT JOIN dbo.PurchaseReceiptLine AS receiptLine ON receiptLine.DocumentId = original.Id
        AND receiptLine.LineId = originLine.LineId AND receiptLine.PurchaseOrderId = original.OrderId
    LEFT JOIN dbo.SalesOrderLine AS saleLine ON saleLine.SalesOrderId = original.OrderId
        AND saleLine.LineId = originLine.ReservationLineId AND saleLine.ProductId = originLine.ProductId
    WHERE originLine.LineId IS NULL OR originLine.LineId <> line.LineId
        OR (returned.DocumentType = 'PurchaseReturn' AND (receiptLine.LineId IS NULL OR originMovement.QuantityDelta <= 0
            OR originMovement.ValueDelta < 0))
        OR (returned.DocumentType = 'SalesReturn' AND (saleLine.LineId IS NULL OR originLine.ReservationOrderId IS NULL
            OR original.ReservationOrderId IS NULL OR originLine.ReservationOrderId <> original.ReservationOrderId
            OR originMovement.ReservationOrderId IS NULL OR originMovement.ReservationOrderId <> original.ReservationOrderId
            OR originMovement.ReservationLineId IS NULL OR originMovement.ReservationLineId <> saleLine.LineId
            OR originMovement.QuantityDelta >= 0 OR originMovement.ValueDelta > 0))
        OR originMovement.ValueDelta IS NULL OR originMovement.UnitCost IS NULL
        OR originMovement.OriginalLedgerId IS NOT NULL OR originMovement.ReversesLedgerId IS NOT NULL
        OR line.WarehouseId <> metadata.WarehouseId OR line.WarehouseId <> originLine.WarehouseId
        OR line.WarehouseId <> originMovement.WarehouseId OR line.ProductId <> originLine.ProductId
        OR line.ProductId <> originMovement.ProductId OR line.AcquisitionUnitCost IS NOT NULL
        OR line.ReservationOrderId IS NOT NULL OR line.ReservationLineId IS NOT NULL
        OR originLine.SnapshotBaseUnitMeasureId IS NULL OR originLine.SnapshotBaseUnitMeasureId <> originMovement.BaseUnitMeasureId
        OR originLine.SnapshotFactor IS NULL OR originLine.SnapshotBaseQuantity IS NULL
        OR originLine.SnapshotBaseQuantity <> ABS(originMovement.QuantityDelta)
        OR line.UnitMeasureId NOT IN (originLine.UnitMeasureId, originLine.SnapshotBaseUnitMeasureId)
        OR (returned.ConfirmedCurrency IS NULL AND (line.SnapshotBaseQuantity IS NOT NULL
            OR line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotFactor IS NOT NULL))
        OR (returned.ConfirmedCurrency IS NOT NULL AND (
            line.SnapshotBaseQuantity IS NULL OR line.SnapshotBaseUnitMeasureId IS NULL
            OR line.SnapshotBaseUnitMeasureId <> originLine.SnapshotBaseUnitMeasureId
            OR line.SnapshotFactor IS NULL OR line.SnapshotFactor <>
                CASE WHEN line.UnitMeasureId = originLine.SnapshotBaseUnitMeasureId THEN 1 ELSE originLine.SnapshotFactor END
            OR CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000))
) THROW 51983, 'Commercial return line source identity or frozen unit facts are inconsistent.', 1;

IF EXISTS (
    SELECT 1
    FROM #CommercialReturnCandidates AS candidate
    JOIN dbo.InventoryDocument AS returned ON returned.Id = candidate.Id
    LEFT JOIN dbo.InventoryOperation AS posted ON posted.OperationId = returned.PostedOperationId
    LEFT JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = returned.ReversalOperationId
    CROSS APPLY (SELECT COUNT_BIG(*) AS Lines FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id) AS expected
    WHERE (returned.State IN (3, 5) AND (
            posted.OperationId IS NULL OR posted.DocumentId <> returned.Id OR posted.SourceNamespace <> 1
            OR posted.DocumentType <> returned.DocumentType OR posted.ReversesOperationId IS NOT NULL
            OR posted.DocumentDate IS NULL OR posted.DocumentDate <> returned.DocumentDate
            OR posted.BaseCurrency <> returned.ConfirmedCurrency OR posted.NegativeAdjustmentReason IS NOT NULL
            OR expected.Lines <> (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WHERE OperationId = posted.OperationId)))
        OR (returned.State = 5 AND (
            reversal.OperationId IS NULL OR reversal.DocumentId <> returned.Id OR reversal.SourceNamespace <> 1
            OR reversal.DocumentType <> 'InventoryReversal' OR reversal.ReversesOperationId IS NULL
            OR reversal.ReversesOperationId <> posted.OperationId OR reversal.BaseCurrency <> posted.BaseCurrency
            OR reversal.DocumentDate IS NULL OR reversal.DocumentDate <> reversal.BusinessDate
            OR reversal.ReversalReason IS NULL OR LEN(reversal.ReversalReason) = 0
            OR expected.Lines <> (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WHERE OperationId = reversal.OperationId)))
        OR EXISTS (
            SELECT 1 FROM dbo.InventoryOperation AS operation
            WHERE operation.DocumentId = returned.Id AND operation.SourceNamespace = 1
                AND operation.DocumentType IN ('PurchaseReturn', 'SalesReturn', 'InventoryReversal')
                AND (posted.OperationId IS NULL OR operation.OperationId <> posted.OperationId)
                AND (reversal.OperationId IS NULL OR operation.OperationId <> reversal.OperationId))
) OR EXISTS (
    SELECT 1
    FROM #CommercialReturnCandidates AS candidate
    JOIN dbo.InventoryDocument AS returned ON returned.Id = candidate.Id
    JOIN #CommercialSources AS original ON original.Id = returned.DependsOnDocumentId
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
    JOIN dbo.InventoryLedger AS originMovement ON originMovement.Id = line.OriginalLedgerId
    LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = returned.PostedOperationId AND movement.LineId = line.LineId
    LEFT JOIN dbo.InventoryLedger AS compensation ON compensation.OperationId = returned.ReversalOperationId AND compensation.LineId = line.LineId
    LEFT JOIN dbo.InventoryLedger AS sourceCompensation ON sourceCompensation.OperationId = original.ReversalOperationId
        AND sourceCompensation.ReversesLedgerId = originMovement.Id
    WHERE returned.State IN (3, 5) AND (
        movement.Id IS NULL OR movement.Id <= originMovement.Id OR movement.OriginalLedgerId IS NULL
        OR movement.OriginalLedgerId <> originMovement.Id OR movement.ReversesLedgerId IS NOT NULL
        OR movement.ValueDelta IS NULL OR movement.UnitCost IS NULL OR movement.UnitCost <> originMovement.UnitCost
        OR movement.WarehouseId <> originMovement.WarehouseId OR movement.ProductId <> originMovement.ProductId
        OR movement.ReservationOrderId IS NOT NULL OR movement.ReservationLineId IS NOT NULL OR movement.AcquisitionUnitCost IS NOT NULL
        OR movement.BaseUnitMeasureId <> originMovement.BaseUnitMeasureId
        OR movement.QuantityDelta <> CASE WHEN returned.DocumentType = 'PurchaseReturn' THEN -line.SnapshotBaseQuantity ELSE line.SnapshotBaseQuantity END
        OR (returned.DocumentType = 'PurchaseReturn' AND movement.ValueDelta > 0)
        OR (returned.DocumentType = 'SalesReturn' AND movement.ValueDelta < 0)
        OR (returned.State = 5 AND (compensation.Id IS NULL OR compensation.Id <= movement.Id
            OR compensation.ReversesLedgerId IS NULL OR compensation.ReversesLedgerId <> movement.Id
            OR compensation.OriginalLedgerId IS NOT NULL OR compensation.AcquisitionUnitCost IS NOT NULL
            OR compensation.ReservationOrderId IS NOT NULL OR compensation.ReservationLineId IS NOT NULL
            OR compensation.WarehouseId <> movement.WarehouseId OR compensation.ProductId <> movement.ProductId
            OR compensation.BaseUnitMeasureId <> movement.BaseUnitMeasureId
            OR compensation.QuantityDelta <> -movement.QuantityDelta OR compensation.UnitCost IS NULL
            OR compensation.UnitCost <> movement.UnitCost OR compensation.ValueDelta IS NULL OR compensation.ValueDelta <> -movement.ValueDelta
            OR (original.State = 5 AND (sourceCompensation.Id IS NULL OR sourceCompensation.Id <= compensation.Id)))))
) THROW 51984, 'Commercial return posting or compensation disagrees with the original ledger line.', 1;

-- Reconcile the allocation at each posting and reversal position, including other ledger
-- returns that consumed the same originating quantity and value.
WITH ManagedOrigins AS (
    SELECT DISTINCT line.OriginalLedgerId
    FROM #CommercialReturnCandidates AS candidate
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = candidate.Id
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

DROP TABLE #CommercialReturnAllocation, #CommercialReturnCandidates, #CommercialSourceMovements, #CommercialSources;
PRINT '05A-ORACLE-01 PASS: commercial source, snapshots, exact return allocations and compensation reconcile';
PRINT '05R-RETURN-ORACLE PASS: metadata, managed documents, source bindings and reversal history reconcile in both directions';
