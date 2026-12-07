SET NOCOUNT ON;

IF EXISTS (
    SELECT required.TableName, required.ColumnName, required.Precision, required.Scale
    FROM (VALUES
        (N'PurchaseOrder', N'TaxRate', 9, 6),
        (N'PurchaseOrder', N'Subtotal', 28, 6),
        (N'PurchaseOrder', N'TaxAmount', 28, 6),
        (N'PurchaseOrder', N'Total', 28, 6),
        (N'PurchaseOrderLine', N'Quantity', 19, 6),
        (N'PurchaseOrderLine', N'UnitPrice', 19, 6),
        (N'PurchaseOrderLine', N'SnapshotFactor', 19, 9),
        (N'PurchaseOrderLine', N'SnapshotBaseQuantity', 19, 6),
        (N'PurchaseOrderLine', N'LineAmount', 28, 6),
        (N'InventoryDocumentReceiptAmount', N'Amount', 28, 6)
    ) AS required(TableName, ColumnName, Precision, Scale)
    EXCEPT
    SELECT OBJECT_NAME(column_table.object_id), column_table.name, column_table.precision, column_table.scale
    FROM sys.columns AS column_table
    WHERE OBJECT_SCHEMA_NAME(column_table.object_id) = 'dbo' AND TYPE_NAME(column_table.system_type_id) = 'decimal'
)
    THROW 51900, 'PO/receipt SQL precision contract is absent or incorrect.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.PurchaseOrder AS purchase
    WHERE NOT EXISTS (SELECT 1 FROM dbo.PurchaseOrderLine AS line WHERE line.PurchaseOrderId = purchase.Id)
       OR (purchase.State = 1 AND purchase.ConfirmedCurrency IS NOT NULL)
       OR (purchase.State IN (2, 3) AND purchase.ConfirmedCurrency IS NULL)
       OR (purchase.ConfirmedCurrency IS NULL AND (purchase.TaxRate IS NOT NULL OR purchase.Subtotal IS NOT NULL
            OR purchase.TaxAmount IS NOT NULL OR purchase.Total IS NOT NULL))
       OR (purchase.ConfirmedCurrency IS NOT NULL AND (purchase.TaxRate IS NULL OR purchase.Subtotal IS NULL
            OR purchase.TaxAmount IS NULL OR purchase.Total IS NULL))
)
    THROW 51901, 'PO header lacks required lines or contradicts its confirmation facts.', 1;

-- Quantity and UOM are immutable confirmation facts. Scale to integers to avoid SQL division rounding.
IF EXISTS (
    SELECT 1 FROM dbo.PurchaseOrderLine AS line
    INNER JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = line.PurchaseOrderId
    WHERE (purchase.ConfirmedCurrency IS NULL AND (line.SnapshotBaseUnitMeasureId IS NOT NULL
            OR line.SnapshotFactor IS NOT NULL OR line.SnapshotBaseQuantity IS NOT NULL OR line.LineAmount IS NOT NULL))
       OR (purchase.ConfirmedCurrency IS NOT NULL AND (line.UnitPrice IS NULL OR line.SnapshotBaseUnitMeasureId IS NULL
            OR line.SnapshotFactor IS NULL OR line.SnapshotBaseQuantity IS NULL OR line.LineAmount IS NULL
            OR (line.SnapshotBaseUnitMeasureId = line.UnitMeasureId AND line.SnapshotFactor <> 1)
            OR CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
               <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000))
)
    THROW 51902, 'PO line frozen source quantity or conversion is inconsistent.', 1;

-- Verify midpoint-to-even from integer quotient and remainder, including tax once at subtotal.
-- Phase and Key refer to a PO line extension, PO tax, or later receipt-row amount calculation.
CREATE TABLE #MoneyInputs (
    Phase tinyint NOT NULL,
    Id bigint NOT NULL,
    LineId bigint NOT NULL,
    Numerator decimal(38,0) NOT NULL,
    Denominator decimal(19,0) NOT NULL,
    Multiplier int NOT NULL,
    Actual decimal(28,0) NOT NULL,
    PRIMARY KEY (Phase, Id, LineId)
);

INSERT #MoneyInputs (Phase, Id, LineId, Numerator, Denominator, Multiplier, Actual)
SELECT 1, line.PurchaseOrderId, line.LineId,
    CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.UnitPrice * 1000000),
    1000000, 1, CONVERT(decimal(28,0), line.LineAmount * 1000000)
FROM dbo.PurchaseOrderLine AS line
WHERE line.SnapshotBaseQuantity IS NOT NULL;

IF EXISTS (
    SELECT 1 FROM dbo.PurchaseOrder AS purchase
    CROSS APPLY (SELECT SUM(line.LineAmount) AS Expected FROM dbo.PurchaseOrderLine AS line WHERE line.PurchaseOrderId = purchase.Id) AS lines
    WHERE purchase.ConfirmedCurrency IS NOT NULL AND (lines.Expected IS NULL OR lines.Expected <> purchase.Subtotal OR
        CONVERT(decimal(29,6), purchase.Subtotal + purchase.TaxAmount) <> purchase.Total OR
        (purchase.TaxId IS NULL AND purchase.TaxRate <> 0))
)
    THROW 51903, 'PO subtotal or tax-inclusive total fails independent reconciliation.', 1;

INSERT #MoneyInputs (Phase, Id, LineId, Numerator, Denominator, Multiplier, Actual)
SELECT 2, purchase.Id, 0,
    CONVERT(decimal(28,0), purchase.Subtotal * 1000000) * CONVERT(decimal(9,0), purchase.TaxRate * 1000000),
    100000000, 1, CONVERT(decimal(28,0), purchase.TaxAmount * 1000000)
FROM dbo.PurchaseOrder AS purchase
WHERE purchase.ConfirmedCurrency IS NOT NULL;

IF EXISTS (
    SELECT 1 FROM dbo.PurchaseReceipt AS receipt
    INNER JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = receipt.PurchaseOrderId
    INNER JOIN dbo.InventoryDocument AS document ON document.Id = receipt.DocumentId
    WHERE document.DocumentType <> 'GoodsReceive' OR document.UsesAcquisitionAmounts <> 1
       OR (document.ConfirmedCurrency IS NOT NULL AND (purchase.ConfirmedCurrency IS NULL
            OR purchase.ConfirmedCurrency <> document.ConfirmedCurrency))
       OR (purchase.State IN (3, 4) AND document.State IN (1, 2))
       OR (purchase.State = 4 AND document.State = 3)
       OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine AS line WHERE line.DocumentId = document.Id)
       OR EXISTS (
            SELECT LineId FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id
            EXCEPT
            SELECT LineId FROM dbo.PurchaseReceiptLine WHERE DocumentId = document.Id
       )
)
    THROW 51904, 'Receipt header or line linkage disagrees with its source order or document state.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.PurchaseReceiptLine AS link
    INNER JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = link.DocumentId
    INNER JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = receipt.PurchaseOrderId
    INNER JOIN dbo.PurchaseOrderLine AS sourceLine ON sourceLine.PurchaseOrderId = link.PurchaseOrderId
        AND sourceLine.LineId = link.PurchaseOrderLineId
    INNER JOIN dbo.InventoryDocument AS document ON document.Id = link.DocumentId
    INNER JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
    LEFT JOIN dbo.InventoryDocumentReceiptAmount AS allocation ON allocation.DocumentId = line.DocumentId AND allocation.LineId = line.LineId
    WHERE link.PurchaseOrderId <> receipt.PurchaseOrderId OR line.WarehouseId <> purchase.WarehouseId
       OR line.ProductId <> sourceLine.ProductId OR line.AcquisitionUnitCost IS NOT NULL
       OR (line.SnapshotBaseUnitMeasureId IS NOT NULL AND (sourceLine.SnapshotBaseUnitMeasureId IS NULL
            OR line.SnapshotBaseUnitMeasureId <> sourceLine.SnapshotBaseUnitMeasureId))
       OR (document.State IN (3, 5) AND allocation.Amount IS NULL)
       OR (document.State NOT IN (3, 5) AND allocation.Amount IS NOT NULL)
)
    THROW 51905, 'Receipt lines fail the shared source, warehouse, product, UOM or allocation-state contract.', 1;

SELECT link.PurchaseOrderId, link.PurchaseOrderLineId, link.DocumentId, link.LineId, document.State,
    document.PostedOperationId, document.ReversalOperationId, movement.Id AS LedgerId, compensation.Id AS ReverseLedgerId,
    line.WarehouseId, line.ProductId, line.SnapshotBaseUnitMeasureId AS BaseUnitMeasureId,
    line.SnapshotBaseQuantity AS Quantity, allocation.Amount, movement.UnitCost,
    sourceLine.UnitPrice, sourceLine.SnapshotFactor AS PriceFactor, sourceLine.SnapshotBaseQuantity AS OrderQuantity,
    sourceLine.LineAmount AS OrderAmount
INTO #PurchaseHistory
FROM dbo.PurchaseReceiptLine AS link
INNER JOIN dbo.InventoryDocument AS document ON document.Id = link.DocumentId AND document.State IN (3, 5)
INNER JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
INNER JOIN dbo.PurchaseOrderLine AS sourceLine ON sourceLine.PurchaseOrderId = link.PurchaseOrderId AND sourceLine.LineId = link.PurchaseOrderLineId
LEFT JOIN dbo.InventoryDocumentReceiptAmount AS allocation ON allocation.DocumentId = link.DocumentId AND allocation.LineId = link.LineId
LEFT JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId AND movement.LineId = link.LineId
LEFT JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId = movement.Id;

IF EXISTS (
    SELECT 1 FROM #PurchaseHistory AS pair
    LEFT JOIN dbo.InventoryOperation AS operation ON operation.OperationId = pair.PostedOperationId
    LEFT JOIN dbo.InventoryLedger AS original ON original.Id = pair.LedgerId
    LEFT JOIN dbo.InventoryLedger AS reversal ON reversal.Id = pair.ReverseLedgerId
    WHERE pair.Quantity IS NULL OR pair.Amount IS NULL OR original.Id IS NULL OR original.ValueDelta IS NULL
       OR original.UnitCost IS NULL OR original.ReversesLedgerId IS NOT NULL OR original.ValueDelta <> pair.Amount
       OR original.QuantityDelta <> pair.Quantity OR original.WarehouseId <> pair.WarehouseId OR original.ProductId <> pair.ProductId
       OR original.BaseUnitMeasureId <> pair.BaseUnitMeasureId OR operation.OperationId IS NULL OR operation.SourceNamespace <> 1
       OR operation.DocumentType <> 'GoodsReceive' OR operation.DocumentId <> pair.DocumentId
       OR (pair.State = 3 AND reversal.Id IS NOT NULL)
       OR (pair.State = 5 AND (reversal.Id IS NULL OR reversal.Id <= original.Id OR reversal.OperationId <> pair.ReversalOperationId
            OR reversal.ValueDelta IS NULL OR reversal.ValueDelta <> -pair.Amount OR reversal.QuantityDelta <> -pair.Quantity))
)
    THROW 51906, 'Receipt allocation does not bind to its original or compensated inventory movement.', 1;

CREATE UNIQUE CLUSTERED INDEX IX_PurchaseHistory_SourceSequence
    ON #PurchaseHistory (PurchaseOrderId, PurchaseOrderLineId, LedgerId);

IF EXISTS (
    SELECT 1 FROM #PurchaseHistory AS reversed
    INNER JOIN #PurchaseHistory AS later ON later.PurchaseOrderId = reversed.PurchaseOrderId
        AND later.PurchaseOrderLineId = reversed.PurchaseOrderLineId AND later.LedgerId > reversed.LedgerId
    WHERE reversed.ReverseLedgerId IS NOT NULL AND later.LedgerId < reversed.ReverseLedgerId
        AND (later.ReverseLedgerId IS NULL OR later.ReverseLedgerId > reversed.ReverseLedgerId)
)
    THROW 51907, 'A reversal removed an interior effective allocation from a purchase line.', 1;

-- Use the earlier ledger sequence and reversal positions to reconstruct the exact allocation prefix as it stood at Post.
SELECT currentRow.LedgerId, currentRow.Quantity, currentRow.Amount, currentRow.UnitPrice, currentRow.PriceFactor,
    currentRow.OrderQuantity, currentRow.UnitCost,
    COALESCE(prior.Quantity, 0) AS PriorQuantity, COALESCE(prior.Amount, 0) AS PriorAmount
INTO #PurchasePrefix
FROM #PurchaseHistory AS currentRow
OUTER APPLY (
    SELECT SUM(beforeRow.Quantity) AS Quantity, SUM(beforeRow.Amount) AS Amount
    FROM #PurchaseHistory AS beforeRow
    WHERE beforeRow.PurchaseOrderId = currentRow.PurchaseOrderId AND beforeRow.PurchaseOrderLineId = currentRow.PurchaseOrderLineId
        AND beforeRow.LedgerId < currentRow.LedgerId
        AND (beforeRow.ReverseLedgerId IS NULL OR beforeRow.ReverseLedgerId > currentRow.LedgerId)
) AS prior;

IF EXISTS (SELECT 1 FROM #PurchasePrefix WHERE Quantity + PriorQuantity > OrderQuantity)
    THROW 51908, 'A purchase posting exceeded its source line remaining quantity at the time of posting.', 1;

INSERT #MoneyInputs (Phase, Id, LineId, Numerator, Denominator, Multiplier, Actual)
SELECT 3, prefix.LedgerId, 0,
    CONVERT(decimal(19,0), (CONVERT(decimal(19,6), prefix.PriorQuantity) + prefix.Quantity) * 1000000)
        * CONVERT(decimal(19,0), prefix.UnitPrice * 1000000),
    CONVERT(decimal(19,0), prefix.PriceFactor * 1000000000), 1000,
    CONVERT(decimal(28,0), (CONVERT(decimal(28,6), prefix.PriorAmount) + prefix.Amount) * 1000000)
FROM #PurchasePrefix AS prefix;

INSERT #MoneyInputs (Phase, Id, LineId, Numerator, Denominator, Multiplier, Actual)
SELECT 4, prefix.LedgerId, 0,
    CONVERT(decimal(28,0), prefix.Amount * 1000000) * 1000000,
    CONVERT(decimal(19,0), prefix.Quantity * 1000000), 1,
    CONVERT(decimal(28,0), prefix.UnitCost * 1000000)
FROM #PurchasePrefix AS prefix;

-- Dividing before scaling the remainder keeps the largest unrounded numerator inside decimal(38,0).
SELECT input.Phase, input.Id, input.LineId, input.Actual,
    unrounded.Value + CASE WHEN 2 * remainder.Final > input.Denominator OR
        (2 * remainder.Final = input.Denominator AND unrounded.Value % 2 = 1) THEN 1 ELSE 0 END AS Expected
INTO #PurchaseExpected
FROM #MoneyInputs AS input
CROSS APPLY (SELECT input.Numerator % input.Denominator AS Initial) AS parts
CROSS APPLY (SELECT (parts.Initial * input.Multiplier) % input.Denominator AS Final) AS remainder
CROSS APPLY (SELECT
    CONVERT(decimal(28,0), (input.Numerator - parts.Initial) / input.Denominator) * input.Multiplier +
    CONVERT(decimal(28,0), (parts.Initial * input.Multiplier - remainder.Final) / input.Denominator) AS Value) AS unrounded;

IF EXISTS (SELECT 1 FROM #PurchaseExpected WHERE Actual <> Expected)
BEGIN
    SELECT Phase, Id, LineId, Actual, Expected FROM #PurchaseExpected WHERE Actual <> Expected ORDER BY Phase, Id, LineId;
    THROW 51909, 'Independent midpoint-to-even arithmetic disagrees with a PO extension, subtotal tax, receipt allocation or base unit cost.', 1;
END;

IF EXISTS (
    SELECT 1
    FROM #PurchaseHistory WHERE State = 3
    GROUP BY PurchaseOrderId, PurchaseOrderLineId, OrderQuantity, OrderAmount
    HAVING SUM(Quantity) > OrderQuantity OR SUM(Amount) > OrderAmount OR
        (SUM(Quantity) = OrderQuantity AND SUM(Amount) <> OrderAmount)
)
    THROW 51910, 'Effective fulfillment exceeds a PO line or fails full-quantity reconciliation.', 1;

-- Include unrelated warehouse/product events and deficit-settlement values when comparing the projection.
IF EXISTS (
    SELECT 1 FROM (SELECT DISTINCT WarehouseId, ProductId FROM #PurchaseHistory) AS keys
    LEFT JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = keys.WarehouseId AND balance.ProductId = keys.ProductId
    CROSS APPLY (
        SELECT SUM(event.Quantity) AS Quantity, SUM(event.Amount) AS Amount
        FROM (
            SELECT movement.QuantityDelta AS Quantity, movement.ValueDelta AS Amount
            FROM dbo.InventoryLedger AS movement
            WHERE movement.WarehouseId = keys.WarehouseId AND movement.ProductId = keys.ProductId
            UNION ALL
            SELECT CONVERT(decimal(19,6), 0), adjustment.ValueDelta
            FROM dbo.InventoryValueAdjustment AS adjustment
            INNER JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
            WHERE receipt.WarehouseId = keys.WarehouseId AND receipt.ProductId = keys.ProductId
        ) AS event
    ) AS ledgerTotal
    WHERE balance.WarehouseId IS NULL OR balance.InventoryValue IS NULL OR
        balance.OnHandQuantity <> ledgerTotal.Quantity OR balance.InventoryValue <> ledgerTotal.Amount
)
    THROW 51911, 'Purchase-related stocked quantities or values differ from the signed ledger and adjustment stream.', 1;

SELECT COUNT_BIG(*) AS ReceiptLines, COALESCE(SUM(Quantity), 0) AS OriginalQuantity,
    COALESCE(SUM(Amount), 0) AS GrossAcquisition, COUNT_BIG(ReverseLedgerId) AS ReversedLines
FROM #PurchaseHistory;

SELECT COUNT_BIG(*) AS EffectiveReceiptLines, COALESCE(SUM(Quantity), 0) AS EffectiveQuantity,
    COALESCE(SUM(Amount), 0) AS EffectiveAcquisition
FROM #PurchaseHistory WHERE State = 3;

DROP TABLE #PurchaseExpected, #PurchasePrefix, #PurchaseHistory, #MoneyInputs;
