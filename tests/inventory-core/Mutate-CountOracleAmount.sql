IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The count value probe requires an isolated fixture transaction.', 1;

DECLARE @MovementId bigint;
SELECT TOP (1) @MovementId = movement.Id
FROM dbo.StockCount AS header
JOIN dbo.InventoryDocument AS document ON document.Id = header.VarianceDocumentId
JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId
JOIN dbo.Product AS product ON product.Id = movement.ProductId
WHERE product.Number = '04C-GAIN' AND movement.QuantityDelta > 0;

IF @MovementId IS NULL
    THROW 51990, 'Missing stock count gain for the value mutation.', 1;

DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryLedger SET ValueDelta = ValueDelta + 1 WHERE Id = @MovementId;
