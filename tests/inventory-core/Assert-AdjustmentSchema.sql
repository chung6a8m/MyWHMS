SET NOCOUNT ON;

IF OBJECT_ID('dbo.StockAdjustment', 'U') IS NULL OR OBJECT_ID('dbo.StockAdjustmentAudit', 'U') IS NULL
    THROW 51960, 'Missing adjustment document or audit table.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockAdjustment AS adjustment
    JOIN dbo.InventoryDocument AS document ON document.Id = adjustment.DocumentId
    WHERE document.DocumentType <> CASE adjustment.Kind WHEN 1 THEN 'PositiveAdjustment'
            WHEN 2 THEN 'NegativeAdjustment' WHEN 3 THEN 'Scrapping' END
        OR (adjustment.Kind = 3 AND EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine AS line
            WHERE line.DocumentId = document.Id AND line.WarehouseId <> adjustment.ScrapWarehouseId))
        OR (adjustment.Kind = 2 AND EXISTS (
            SELECT CONVERT(varbinary(500), adjustment.Reason) EXCEPT SELECT CONVERT(varbinary(500), document.NegativeAdjustmentReason)))
        OR document.DependsOnDocumentId IS NOT NULL OR document.UsesAcquisitionAmounts <> 0
) THROW 51961, 'Adjustment source kind, warehouse, or reason disagrees with its stock document.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockAdjustment AS adjustment
    JOIN dbo.InventoryDocument AS document ON document.Id = adjustment.DocumentId
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
    JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
    CROSS APPLY (VALUES (CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000)
        * CONVERT(decimal(19,0), line.AcquisitionUnitCost * 1000000))) AS exact(Numerator)
    CROSS APPLY (VALUES (exact.Numerator % 1000000)) AS parts(Remainder)
    CROSS APPLY (VALUES (CONVERT(decimal(28,0), (exact.Numerator - parts.Remainder) / 1000000))) AS integral(MicroValue)
    WHERE (adjustment.Kind = 1 AND (line.AcquisitionUnitCost IS NULL OR movement.QuantityDelta <= 0
        OR movement.UnitCost <> line.AcquisitionUnitCost OR movement.ValueDelta IS NULL
        OR CONVERT(decimal(28,0), movement.ValueDelta * 1000000) <> integral.MicroValue + CASE
            WHEN parts.Remainder > 500000 OR (parts.Remainder = 500000 AND integral.MicroValue % 2 = 1) THEN 1 ELSE 0 END))
      OR (adjustment.Kind IN (2, 3) AND (movement.QuantityDelta >= 0 OR movement.ValueDelta > 0 OR line.AcquisitionUnitCost IS NOT NULL))
      OR (adjustment.Kind = 3 AND EXISTS (SELECT 1 FROM dbo.InventoryDeficit WHERE IssueLedgerId = movement.Id))
) THROW 51962, 'Adjustment movement does not reconcile to its frozen price and quantity or allowed depletion.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockAdjustment AS adjustment
    JOIN dbo.InventoryDocument AS document ON document.Id = adjustment.DocumentId
    OUTER APPLY (SELECT COUNT_BIG(*) AS AuditCount FROM dbo.StockAdjustmentAudit WHERE DocumentId = document.Id) AS counts
    WHERE counts.AuditCount <> document.Revision
        OR NOT EXISTS (SELECT 1 FROM dbo.StockAdjustmentAudit WHERE DocumentId = document.Id AND Revision = 1 AND Action = 'Create')
        OR EXISTS (
            SELECT 1 FROM dbo.StockAdjustmentAudit AS audit
            WHERE audit.DocumentId = document.Id AND (audit.Revision < 1 OR audit.Revision > document.Revision
                OR (audit.Action = 'Post' AND (audit.OperationId IS NULL OR audit.OperationId <> document.PostedOperationId))
                OR (audit.Action = 'Reverse' AND (audit.OperationId IS NULL OR audit.OperationId <> document.ReversalOperationId))
                OR (audit.Action NOT IN ('Post', 'Reverse') AND audit.OperationId IS NOT NULL))
        ) OR (document.PostedOperationId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.StockAdjustmentAudit
            WHERE DocumentId = document.Id AND Action = 'Post' AND OperationId = document.PostedOperationId))
        OR (document.ReversalOperationId IS NOT NULL AND NOT EXISTS (SELECT 1 FROM dbo.StockAdjustmentAudit
            WHERE DocumentId = document.Id AND Action = 'Reverse' AND OperationId = document.ReversalOperationId))
) THROW 51963, 'Adjustment audit has missing or conflicting actor/operation history.', 1;

PRINT '04B-ORACLE-01 PASS: exact adjustment valuation, stock operation source and audit history reconcile';
