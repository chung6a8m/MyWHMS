SET NOCOUNT ON;

IF OBJECT_ID(N'dbo.SalesOrder', N'U') IS NULL OR OBJECT_ID(N'dbo.SalesOrderLine', N'U') IS NULL
    OR OBJECT_ID(N'dbo.SalesDelivery', N'U') IS NULL OR OBJECT_ID(N'dbo.SalesReservationClaim', N'U') IS NULL
    OR OBJECT_ID(N'dbo.SalesReservationOrderKey', N'SO') IS NULL
    THROW 51920, 'Sales order, delivery, or reservation ownership schema is missing.', 1;

IF EXISTS (SELECT 1 FROM dbo.VersionInfo WHERE Version = 20261207120000) AND
    (SELECT COUNT(*) FROM sys.triggers WHERE is_disabled = 0 AND
        (name = 'TR_InventoryReservation_SalesRelease' AND parent_id = OBJECT_ID('dbo.InventoryReservation')
         OR name = 'TR_InventoryReservationOrder_SalesRelease' AND parent_id = OBJECT_ID('dbo.InventoryReservationOrder'))) <> 2
    THROW 51920, 'The terminal sales reservation guards must be present and enabled.', 1;

IF EXISTS (
    SELECT expected.TableName, expected.ColumnName, expected.Precision, expected.Scale
    FROM (VALUES
        (N'SalesOrder', N'TaxRate', 9, 6), (N'SalesOrder', N'Subtotal', 28, 6),
        (N'SalesOrder', N'TaxAmount', 28, 6), (N'SalesOrder', N'Total', 28, 6),
        (N'SalesOrderLine', N'Quantity', 19, 6), (N'SalesOrderLine', N'UnitPrice', 19, 6),
        (N'SalesOrderLine', N'SnapshotFactor', 19, 9), (N'SalesOrderLine', N'SnapshotBaseQuantity', 19, 6),
        (N'SalesOrderLine', N'LineAmount', 28, 6)
    ) AS expected(TableName, ColumnName, Precision, Scale)
    EXCEPT
    SELECT OBJECT_NAME(c.object_id), c.name, c.precision, c.scale FROM sys.columns AS c
    WHERE OBJECT_SCHEMA_NAME(c.object_id) = 'dbo' AND TYPE_NAME(c.system_type_id) = 'decimal'
)
    THROW 51921, 'Sales quantities, rates, prices or values violate their stored precision contract.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.SalesOrder AS sales
    LEFT JOIN dbo.SalesReservationClaim AS claim ON claim.ReservationOrderId = sales.ReservationOrderId
    LEFT JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = sales.ReservationOrderId
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SalesOrderLine AS line WHERE line.SalesOrderId = sales.Id)
       OR (sales.State IN (2, 3) AND sales.ReservationOrderId IS NULL)
       OR (sales.State = 1 AND sales.ReservationOrderId IS NOT NULL)
       OR (sales.ReservationOrderId IS NULL AND (sales.ConfirmedCurrency IS NOT NULL OR sales.TaxRate IS NOT NULL
            OR sales.Subtotal IS NOT NULL OR sales.TaxAmount IS NOT NULL OR sales.Total IS NOT NULL))
       OR (sales.ReservationOrderId IS NOT NULL AND (claim.SalesOrderId IS NULL OR claim.SalesOrderId <> sales.Id
            OR reservation.OrderId IS NULL OR sales.ConfirmedCurrency IS NULL OR sales.TaxRate IS NULL
            OR sales.Subtotal IS NULL OR sales.TaxAmount IS NULL OR sales.Total IS NULL
            OR (sales.State = 2 AND reservation.ReleaseAction IS NOT NULL)
            OR (sales.State = 3 AND COALESCE(reservation.ReleaseAction, 0) <> 2)
            OR (sales.State = 4 AND COALESCE(reservation.ReleaseAction, 0) <> 1)))
) OR EXISTS (
    SELECT 1 FROM dbo.SalesReservationClaim AS claim
    LEFT JOIN dbo.SalesOrder AS sales ON sales.Id = claim.SalesOrderId AND sales.ReservationOrderId = claim.ReservationOrderId
    WHERE sales.Id IS NULL
)
    THROW 51922, 'Sales order lifecycle does not reconcile to immutable reservation ownership and release.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.SalesOrderLine AS line
    JOIN dbo.SalesOrder AS sales ON sales.Id = line.SalesOrderId
    LEFT JOIN dbo.InventoryReservation AS reservation ON reservation.OrderId = sales.ReservationOrderId AND reservation.LineId = line.LineId
    WHERE (sales.ReservationOrderId IS NULL AND (line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotFactor IS NOT NULL
        OR line.SnapshotBaseQuantity IS NOT NULL OR line.LineAmount IS NOT NULL))
       OR (sales.ReservationOrderId IS NOT NULL AND (line.UnitPrice IS NULL OR line.SnapshotBaseUnitMeasureId IS NULL
        OR line.SnapshotFactor IS NULL OR line.SnapshotBaseQuantity IS NULL OR line.LineAmount IS NULL
        OR (line.SnapshotBaseUnitMeasureId = line.UnitMeasureId AND line.SnapshotFactor <> 1)
        OR CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
            <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
        OR reservation.LineId IS NULL OR reservation.WarehouseId <> sales.WarehouseId OR reservation.ProductId <> line.ProductId
        OR reservation.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId OR reservation.OriginalQuantity <> line.SnapshotBaseQuantity))
) OR EXISTS (
    SELECT 1 FROM dbo.InventoryReservation AS reservation
    JOIN dbo.SalesOrder AS sales ON sales.ReservationOrderId = reservation.OrderId
    WHERE NOT EXISTS (SELECT 1 FROM dbo.SalesOrderLine AS line WHERE line.SalesOrderId = sales.Id AND line.LineId = reservation.LineId)
)
    THROW 51923, 'Frozen sales units do not reconcile to original source-line reservations.', 1;

-- Reconcile the tax-exclusive line extensions and one order tax. Integer remainders avoid SQL ROUND half-away behavior.
IF EXISTS (
    SELECT 1 FROM dbo.SalesOrder AS sales
    CROSS APPLY (SELECT SUM(line.LineAmount) AS Subtotal FROM dbo.SalesOrderLine AS line
        WHERE line.SalesOrderId = sales.Id AND line.LineAmount IS NOT NULL) AS lines
    WHERE sales.ConfirmedCurrency IS NOT NULL AND (lines.Subtotal IS NULL OR lines.Subtotal <> sales.Subtotal
        OR sales.Total <> sales.Subtotal + sales.TaxAmount OR (sales.TaxId IS NULL AND sales.TaxRate <> 0))
)
    THROW 51924, 'Sales subtotal or total does not reconcile to recorded lines and the applied tax.', 1;

IF EXISTS (
    SELECT 1 FROM (
        SELECT CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.UnitPrice * 1000000) AS Numerator,
            CONVERT(decimal(19,0), 1000000) AS Denominator, CONVERT(decimal(28,0), line.LineAmount * 1000000) AS Actual
        FROM dbo.SalesOrderLine AS line WHERE line.LineAmount IS NOT NULL
        UNION ALL
        SELECT CONVERT(decimal(28,0), sales.Subtotal * 1000000) * CONVERT(decimal(9,0), sales.TaxRate * 1000000),
            CONVERT(decimal(19,0), 100000000), CONVERT(decimal(28,0), sales.TaxAmount * 1000000)
        FROM dbo.SalesOrder AS sales WHERE sales.Subtotal IS NOT NULL
    ) AS commercial
    CROSS APPLY (SELECT commercial.Numerator % commercial.Denominator AS Value) AS remainder
    CROSS APPLY (SELECT CONVERT(decimal(28,0), (commercial.Numerator - remainder.Value) / commercial.Denominator) AS Value) AS quotient
    WHERE commercial.Actual <> quotient.Value + CASE WHEN 2 * remainder.Value > commercial.Denominator OR
        (2 * remainder.Value = commercial.Denominator AND quotient.Value % 2 = 1) THEN 1 ELSE 0 END
)
    THROW 51924, 'Independent midpoint-to-even rounding disagrees with an SO extension or subtotal tax.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.SalesDelivery AS delivery
    JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId
    JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
    WHERE document.DocumentType <> 'Delivery' OR document.UsesAcquisitionAmounts <> 0
       OR sales.ReservationOrderId IS NULL OR (sales.State IN (3, 4) AND document.State IN (1, 2))
       OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine AS line WHERE line.DocumentId = delivery.DocumentId)
) OR EXISTS (
    SELECT 1 FROM dbo.SalesDelivery AS delivery
    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = delivery.DocumentId
    JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
    LEFT JOIN dbo.SalesOrderLine AS source ON source.SalesOrderId = sales.Id AND source.LineId = line.ReservationLineId
    WHERE source.LineId IS NULL OR line.ReservationOrderId IS NULL OR line.ReservationOrderId <> sales.ReservationOrderId
       OR line.WarehouseId <> sales.WarehouseId OR line.ProductId <> source.ProductId
       OR (line.SnapshotBaseUnitMeasureId IS NOT NULL AND line.SnapshotBaseUnitMeasureId <> source.SnapshotBaseUnitMeasureId)
) OR EXISTS (
    SELECT 1 FROM dbo.SalesDelivery AS delivery JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = delivery.DocumentId
    GROUP BY line.DocumentId, line.ReservationLineId HAVING COUNT_BIG(*) > 1
)
    THROW 51925, 'Delivery source identity, warehouse, product or order state is inconsistent.', 1;

SELECT sales.Id AS SalesOrderId, sales.ReservationOrderId, line.ReservationLineId, document.Id AS DocumentId,
    document.State, line.LineId, line.WarehouseId, line.ProductId, line.SnapshotBaseUnitMeasureId AS BaseUnitMeasureId,
    line.SnapshotBaseQuantity AS Quantity, document.PostedOperationId, document.ReversalOperationId,
    original.Id AS LedgerId, reversal.Id AS ReversalLedgerId
INTO #SalesShipments
FROM dbo.SalesDelivery AS delivery
JOIN dbo.SalesOrder AS sales ON sales.Id = delivery.SalesOrderId
JOIN dbo.InventoryDocument AS document ON document.Id = delivery.DocumentId AND document.State IN (3, 5)
JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
LEFT JOIN dbo.InventoryLedger AS original ON original.OperationId = document.PostedOperationId AND original.LineId = line.LineId
LEFT JOIN dbo.InventoryLedger AS reversal ON reversal.ReversesLedgerId = original.Id;

IF EXISTS (
    SELECT 1 FROM #SalesShipments AS shipment
    LEFT JOIN dbo.InventoryOperation AS posted ON posted.OperationId = shipment.PostedOperationId
    LEFT JOIN dbo.InventoryLedger AS original ON original.Id = shipment.LedgerId
    LEFT JOIN dbo.InventoryOperation AS reversed ON reversed.OperationId = shipment.ReversalOperationId
    LEFT JOIN dbo.InventoryLedger AS reversal ON reversal.Id = shipment.ReversalLedgerId
    WHERE shipment.Quantity IS NULL OR posted.OperationId IS NULL OR posted.SourceNamespace <> 1 OR posted.DocumentType <> 'Delivery'
       OR posted.DocumentId <> shipment.DocumentId OR original.Id IS NULL OR original.ReversesLedgerId IS NOT NULL
       OR original.ValueDelta IS NULL OR original.UnitCost IS NULL OR original.QuantityDelta <> -shipment.Quantity
       OR original.WarehouseId <> shipment.WarehouseId OR original.ProductId <> shipment.ProductId
       OR original.BaseUnitMeasureId <> shipment.BaseUnitMeasureId OR original.ReservationOrderId IS NULL
       OR original.ReservationOrderId <> shipment.ReservationOrderId OR original.ReservationLineId <> shipment.ReservationLineId
       OR (shipment.State = 3 AND reversal.Id IS NOT NULL)
       OR (shipment.State = 5 AND (reversed.OperationId IS NULL OR reversed.ReversesOperationId IS NULL
            OR reversed.ReversesOperationId <> posted.OperationId OR reversal.Id IS NULL OR reversal.Id <= original.Id
            OR reversal.OperationId <> reversed.OperationId OR reversal.QuantityDelta <> -original.QuantityDelta
            OR reversal.ValueDelta IS NULL OR reversal.ValueDelta <> -original.ValueDelta OR reversal.UnitCost <> original.UnitCost
            OR reversal.ReservationOrderId IS NULL OR reversal.ReservationOrderId <> original.ReservationOrderId
            OR reversal.ReservationLineId <> original.ReservationLineId))
) OR EXISTS (
    SELECT 1 FROM dbo.InventoryLedger AS movement
    JOIN dbo.SalesReservationClaim AS claim ON claim.ReservationOrderId = movement.ReservationOrderId
    WHERE NOT EXISTS (SELECT 1 FROM #SalesShipments AS shipment WHERE shipment.ReservationOrderId = claim.ReservationOrderId
        AND shipment.SalesOrderId = claim.SalesOrderId AND (shipment.LedgerId = movement.Id OR shipment.ReversalLedgerId = movement.Id))
)
    THROW 51925, 'Posted delivery or reversal movement does not use its bound order-line reservation.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.InventoryReservation AS reservation
    JOIN dbo.SalesOrder AS sales ON sales.ReservationOrderId = reservation.OrderId
    CROSS APPLY (SELECT COALESCE(SUM(shipment.Quantity), 0) AS Effective FROM #SalesShipments AS shipment
        WHERE shipment.ReservationOrderId = reservation.OrderId AND shipment.ReservationLineId = reservation.LineId
            AND shipment.State = 3) AS shipped
    WHERE shipped.Effective <> reservation.OriginalQuantity - reservation.RemainingQuantity - reservation.ReleasedQuantity
       OR (sales.State = 2 AND reservation.ReleasedQuantity <> 0)
       OR (sales.State IN (3, 4) AND (reservation.RemainingQuantity <> 0
            OR reservation.ReleasedQuantity <> reservation.OriginalQuantity - shipped.Effective))
)
    THROW 51926, 'Effective delivery quantity and terminal releases do not reconcile against original order-line reservations.', 1;

-- Compare the independently aggregated on-hand quantity and valuation at each original sequence position to its outflow.
SELECT shipment.LedgerId, shipment.Quantity, original.ValueDelta, original.UnitCost,
    CONVERT(decimal(19,6), prefix.Quantity) AS BasisQuantity, CONVERT(decimal(28,6), prefix.Value) AS BasisValue,
    original.PriorBasisQuantity, original.PriorBasisValue
INTO #SalesOutflowBasis
FROM #SalesShipments AS shipment
JOIN dbo.InventoryLedger AS original ON original.Id = shipment.LedgerId
CROSS APPLY (
    SELECT SUM(events.Quantity) AS Quantity, SUM(events.Value) AS Value FROM (
        SELECT movement.QuantityDelta AS Quantity, movement.ValueDelta AS Value
        FROM dbo.InventoryLedger AS movement WHERE movement.WarehouseId = shipment.WarehouseId
            AND movement.ProductId = shipment.ProductId AND movement.Id < shipment.LedgerId
        UNION ALL
        SELECT CONVERT(decimal(19,6), 0), adjustment.ValueDelta
        FROM dbo.InventoryValueAdjustment AS adjustment
        JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
        WHERE receipt.WarehouseId = shipment.WarehouseId AND receipt.ProductId = shipment.ProductId AND receipt.Id < shipment.LedgerId
    ) AS events
) AS prefix;

IF EXISTS (
    SELECT 1 FROM #SalesOutflowBasis AS basis
    WHERE basis.BasisQuantity IS NULL OR basis.BasisQuantity < basis.Quantity OR basis.BasisValue IS NULL OR basis.BasisValue < 0
       OR basis.PriorBasisQuantity IS NULL OR basis.PriorBasisValue IS NULL OR basis.PriorBasisQuantity <> basis.BasisQuantity
       OR basis.PriorBasisValue <> basis.BasisValue
)
    THROW 51927, 'Delivery moving-average basis does not match the stock ledger prefix.', 1;

IF EXISTS (
    SELECT 1 FROM #SalesOutflowBasis AS basis
    CROSS APPLY (SELECT CONVERT(decimal(19,0), basis.BasisQuantity * 1000000) AS Denominator,
        CONVERT(decimal(19,0), basis.Quantity * 1000000) AS Shipped,
        CONVERT(decimal(28,0), basis.BasisValue * 1000000) AS Value) AS scaled
    CROSS APPLY (SELECT scaled.Value % scaled.Denominator AS Value) AS remainder
    -- Divide the value before multiplying by quantity so the largest products fit in SQL decimal(38,0).
    CROSS APPLY (SELECT CONVERT(decimal(19,0), (scaled.Value - remainder.Value) / scaled.Denominator) AS WholeCost,
        CONVERT(decimal(19,0), remainder.Value) * scaled.Shipped AS FractionalReceipt,
        scaled.Value * 1000000 AS UnitNumerator) AS parts
    CROSS APPLY (SELECT parts.FractionalReceipt % scaled.Denominator AS Outflow, parts.UnitNumerator % scaled.Denominator AS UnitCost) AS final
    CROSS APPLY (SELECT parts.WholeCost * scaled.Shipped + CONVERT(decimal(28,0),
            (parts.FractionalReceipt - final.Outflow) / scaled.Denominator) AS Outflow,
        CONVERT(decimal(19,0), (parts.UnitNumerator - final.UnitCost) / scaled.Denominator) AS UnitCost) AS quotient
    WHERE CONVERT(decimal(28,0), -basis.ValueDelta * 1000000) <> quotient.Outflow + CASE WHEN
            2 * final.Outflow > scaled.Denominator OR (2 * final.Outflow = scaled.Denominator AND quotient.Outflow % 2 = 1) THEN 1 ELSE 0 END
       OR CONVERT(decimal(19,0), basis.UnitCost * 1000000) <> quotient.UnitCost + CASE WHEN
            2 * final.UnitCost > scaled.Denominator OR (2 * final.UnitCost = scaled.Denominator AND quotient.UnitCost % 2 = 1) THEN 1 ELSE 0 END
)
    THROW 51928, 'Delivery signed value or unit cost disagrees with independent moving-average rounding.', 1;

IF EXISTS (
    SELECT 1 FROM (
        SELECT DISTINCT reservation.WarehouseId, reservation.ProductId FROM dbo.InventoryReservation AS reservation
        JOIN dbo.SalesReservationClaim AS claim ON claim.ReservationOrderId = reservation.OrderId
    ) AS stock
    LEFT JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId = stock.WarehouseId AND balance.ProductId = stock.ProductId
    CROSS APPLY (
        SELECT COALESCE(SUM(reservation.RemainingQuantity), 0) AS Quantity
        FROM dbo.InventoryReservation AS reservation
        JOIN dbo.InventoryReservationOrder AS ownerOrder ON ownerOrder.OrderId = reservation.OrderId AND ownerOrder.ReleaseAction IS NULL
        WHERE reservation.WarehouseId = stock.WarehouseId AND reservation.ProductId = stock.ProductId
    ) AS reserved
    CROSS APPLY (
        SELECT SUM(events.Quantity) AS Quantity, SUM(events.Value) AS Value FROM (
            SELECT movement.QuantityDelta AS Quantity, movement.ValueDelta AS Value
            FROM dbo.InventoryLedger AS movement WHERE movement.WarehouseId = stock.WarehouseId AND movement.ProductId = stock.ProductId
            UNION ALL
            SELECT CONVERT(decimal(19,6), 0), adjustment.ValueDelta FROM dbo.InventoryValueAdjustment AS adjustment
            JOIN dbo.InventoryLedger AS receipt ON receipt.Id = adjustment.ReceiptLedgerId
            WHERE receipt.WarehouseId = stock.WarehouseId AND receipt.ProductId = stock.ProductId
        ) AS events
    ) AS ledger
    WHERE balance.WarehouseId IS NULL OR balance.InventoryValue IS NULL OR ledger.Quantity IS NULL OR ledger.Value IS NULL
        OR balance.ReservedQuantity <> reserved.Quantity OR balance.OnHandQuantity <> ledger.Quantity OR balance.InventoryValue <> ledger.Value
)
    THROW 51929, 'Sales-affected stock projection disagrees with the ledger and active reservations.', 1;

SELECT COUNT_BIG(*) AS SalesOrders, COALESCE(SUM(CONVERT(bigint, IIF(ReservationOrderId IS NULL, 0, 1))), 0) AS Reservations
FROM dbo.SalesOrder;
SELECT COUNT_BIG(*) AS OriginalShipments, COALESCE(SUM(Quantity), 0) AS OriginalQuantity,
    COALESCE(SUM(CONVERT(bigint, IIF(ReversalLedgerId IS NULL, 0, 1))), 0) AS ReversedShipments,
    COALESCE(SUM(CASE WHEN State = 3 THEN Quantity ELSE 0 END), 0) AS EffectiveQuantity
FROM #SalesShipments;
DROP TABLE #SalesOutflowBasis, #SalesShipments;
