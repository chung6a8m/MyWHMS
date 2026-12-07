IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The adjustment value probe requires an isolated fixture transaction.', 1;

DECLARE @MovementId bigint;
SELECT TOP (1) @MovementId = movement.Id
FROM dbo.StockAdjustment AS adjustment
JOIN dbo.InventoryDocument AS document ON document.Id = adjustment.DocumentId
JOIN dbo.InventoryLedger AS movement ON movement.OperationId = document.PostedOperationId
JOIN dbo.Product AS product ON product.Id = movement.ProductId
WHERE adjustment.Kind = 1 AND product.Number = '04B-ROLLBACK';

IF @MovementId IS NULL
    THROW 51990, 'Missing positive adjustment fixture for the value mutation.', 1;

DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryLedger SET ValueDelta = ValueDelta + 1 WHERE Id = @MovementId;
