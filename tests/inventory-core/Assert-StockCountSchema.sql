SET NOCOUNT ON;

IF OBJECT_ID('dbo.StockCount', 'U') IS NULL OR OBJECT_ID('dbo.StockCountLine', 'U') IS NULL
    OR OBJECT_ID('dbo.StockCountAudit', 'U') IS NULL OR OBJECT_ID('dbo.InventoryDocumentCountVariance', 'U') IS NULL
    THROW 51970, 'Missing stock count or inventory variance tables.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    JOIN dbo.StockCountLine AS line ON line.CountId = header.Id
    OUTER APPLY (
        SELECT COALESCE(SUM(ledger.QuantityDelta), 0) AS OnHand, COALESCE(MAX(ledger.Id), 0) AS LastLedger
        FROM dbo.InventoryLedger AS ledger
        WHERE ledger.WarehouseId = header.WarehouseId AND ledger.ProductId = line.ProductId
            AND ledger.Id <= line.SnapshotLedgerId
    ) AS snapshot
    OUTER APPLY (
        SELECT COALESCE(SUM(history.ValueDelta), 0) AS StockValue FROM (
            SELECT ledger.ValueDelta FROM dbo.InventoryLedger AS ledger
            WHERE ledger.WarehouseId = header.WarehouseId AND ledger.ProductId = line.ProductId
                AND ledger.Id <= line.SnapshotLedgerId
            UNION ALL
            SELECT settlement.ValueDelta FROM dbo.InventoryValueAdjustment AS settlement
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = settlement.ReceiptLedgerId
            WHERE receipt.WarehouseId = header.WarehouseId AND receipt.ProductId = line.ProductId
                AND receipt.Id <= line.SnapshotLedgerId
        ) AS history
    ) AS valuation
    WHERE (header.ConfirmedCurrency IS NULL AND (line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotLedgerId IS NOT NULL))
       OR (header.ConfirmedCurrency IS NOT NULL AND (
           line.SnapshotBaseUnitMeasureId IS NULL OR line.SnapshotFactor IS NULL OR line.SnapshotFactor <= 0
           OR line.SnapshotBaseQuantity IS NULL OR line.SnapshotBaseQuantity < 0 OR line.SnapshotOnHandQuantity IS NULL
           OR line.SnapshotOnHandQuantity < 0 OR line.SnapshotInventoryValue IS NULL
           OR COALESCE(line.SnapshotLedgerId, 0) <> snapshot.LastLedger OR line.SnapshotOnHandQuantity <> snapshot.OnHand
           OR line.SnapshotInventoryValue <> valuation.StockValue
           OR CONVERT(decimal(19,0), line.CountedQuantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
              <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
           OR (line.SnapshotBaseQuantity > line.SnapshotOnHandQuantity AND line.SnapshotAcquisitionAmount IS NULL)
           OR (line.SnapshotBaseQuantity <= line.SnapshotOnHandQuantity AND line.SnapshotAcquisitionAmount IS NOT NULL)))
) THROW 51971, 'Stock count frozen quantity, warehouse watermark or valuation facts do not reconcile.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    LEFT JOIN dbo.InventoryDocument AS variance ON variance.Id = header.VarianceDocumentId
    LEFT JOIN dbo.StockCountAudit AS posting ON posting.CountId = header.Id AND posting.Action = 'Post'
    AND posting.Revision = header.Revision - CASE WHEN header.State = 5 THEN 1 ELSE 0 END
    WHERE header.State IN (3, 5) AND (
        posting.OperationId IS NULL OR posting.BusinessDate IS NULL
        OR (header.VarianceDocumentId IS NULL AND (header.State = 5 OR EXISTS (
            SELECT 1 FROM dbo.StockCountLine WHERE CountId = header.Id AND SnapshotBaseQuantity <> SnapshotOnHandQuantity)
            OR EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId = posting.OperationId)))
        OR (header.VarianceDocumentId IS NOT NULL AND (
            variance.DocumentType <> 'StockCountVariance' OR variance.State <> header.State OR variance.PostedOperationId <> posting.OperationId
            OR EXISTS (
                SELECT 1 FROM dbo.StockCountLine AS line
                LEFT JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = variance.PostedOperationId AND ledger.LineId = line.LineId
                LEFT JOIN dbo.InventoryDocumentCountVariance AS payload ON payload.DocumentId = variance.Id AND payload.LineId = line.LineId
                WHERE line.CountId = header.Id AND (
                    (line.SnapshotBaseQuantity = line.SnapshotOnHandQuantity AND ledger.Id IS NOT NULL)
                    OR (line.SnapshotBaseQuantity <> line.SnapshotOnHandQuantity AND (
                        ledger.Id IS NULL OR ledger.ProductId <> line.ProductId OR ledger.WarehouseId <> header.WarehouseId
                        OR ledger.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId
                        OR ledger.QuantityDelta <> line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity OR ledger.ValueDelta IS NULL
                        OR payload.LineId IS NULL OR payload.QuantityDelta <> ledger.QuantityDelta
                        OR (ledger.QuantityDelta > 0 AND (ledger.ValueDelta <> line.SnapshotAcquisitionAmount
                            OR payload.AcquisitionAmount IS NULL OR payload.AcquisitionAmount <> line.SnapshotAcquisitionAmount))
                        OR (ledger.QuantityDelta < 0 AND (payload.AcquisitionAmount IS NOT NULL
                            OR (line.SnapshotBaseQuantity = 0 AND ledger.ValueDelta <> -line.SnapshotInventoryValue))))))
            OR EXISTS (SELECT 1 FROM dbo.InventoryLedger AS ledger LEFT JOIN dbo.StockCountLine AS line
                ON line.CountId = header.Id AND line.LineId = ledger.LineId
                WHERE ledger.OperationId = variance.PostedOperationId AND line.LineId IS NULL)))
    ))
) THROW 51972, 'Stock count movements and mandatory audit disagree with the signed physical variance.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.StockCount AS header
    OUTER APPLY (SELECT COUNT_BIG(*) AS AuditCount FROM dbo.StockCountAudit WHERE CountId = header.Id) AS audits
    LEFT JOIN dbo.StockCountAudit AS latest ON latest.CountId = header.Id AND latest.Revision = header.Revision
    LEFT JOIN dbo.InventoryDocument AS variance ON variance.Id = header.VarianceDocumentId
    WHERE audits.AuditCount <> header.Revision OR latest.Revision IS NULL OR latest.ResultingState <> header.State
        OR (header.State = 5 AND (latest.Action <> 'Reverse' OR latest.OperationId IS NULL
            OR latest.OperationId <> variance.ReversalOperationId OR latest.BusinessDate IS NULL))
) THROW 51973, 'Stock count lifecycle audit has missing or conflicting revisions.', 1;

PRINT '04C-ORACLE-01 PASS: frozen stock snapshots, signed stock count variance and durable audit reconcile';
