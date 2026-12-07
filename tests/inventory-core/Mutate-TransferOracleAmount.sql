-- Mutate the value carried into an effective transfer receipt while retaining the exact dispatch.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The transfer amount probe requires an isolated fixture transaction.', 1;

DECLARE @ReceiptId bigint, @LineId bigint, @MovementId bigint;
SELECT TOP (1) @ReceiptId = receipt.Id, @LineId = movement.LineId, @MovementId = movement.Id
FROM dbo.WarehouseTransfer AS transfer
JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
JOIN dbo.InventoryLedger AS movement ON movement.OperationId = receipt.PostedOperationId
JOIN dbo.Product AS product ON product.Id = movement.ProductId
WHERE product.Number = '04A-WIDE-AMOUNT' AND transfer.State = 4;

IF @ReceiptId IS NULL
    THROW 51990, 'Missing effective transfer receipt fixture.', 1;

DISABLE TRIGGER dbo.TR_InventoryDocumentReceiptAmount_Immutable ON dbo.InventoryDocumentReceiptAmount;
DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryDocumentReceiptAmount SET Amount = Amount + 1
WHERE DocumentId = @ReceiptId AND LineId = @LineId;
UPDATE dbo.InventoryLedger SET ValueDelta = ValueDelta + 1 WHERE Id = @MovementId;
