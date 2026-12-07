-- Alter a final unreversed shipment, leaving other shipment prefixes and compensation bindings intact.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The sales mutation probe requires an isolated fixture transaction.', 1;

DECLARE @WrongSalesValueLedger bigint;
SELECT TOP (1) @WrongSalesValueLedger = movement.Id
FROM dbo.InventoryLedger AS movement
JOIN dbo.InventoryDocument AS document ON document.PostedOperationId = movement.OperationId AND document.State = 3
JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = document.Id
JOIN dbo.Product AS product ON product.Id = movement.ProductId
WHERE product.Number = '03B-VALUATION'
ORDER BY movement.Id DESC;
IF @WrongSalesValueLedger IS NULL
    THROW 51990, 'Missing expected sales moving-average-value mutation target.', 1;

DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryLedger SET UnitCost = UnitCost + 1, ValueDelta = ValueDelta - 1 WHERE Id = @WrongSalesValueLedger;
