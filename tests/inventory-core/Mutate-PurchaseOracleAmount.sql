-- This probe is composed into a disposable transaction followed by Assert-PurchaseSchema.sql.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The purchase mutation probe requires an isolated fixture transaction.', 1;

DECLARE @BadAmountDocument bigint, @BadAmountLine bigint, @BadAmountLedger bigint;
SELECT TOP (1) @BadAmountDocument = document.Id, @BadAmountLine = ledger.LineId, @BadAmountLedger = ledger.Id
FROM dbo.InventoryDocument AS document
JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = document.PostedOperationId
JOIN dbo.Product AS product ON product.Id = ledger.ProductId
JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = document.Id
WHERE document.State = 3 AND product.Number = '03A-CUMULATIVE'
ORDER BY ledger.Id;
IF @BadAmountDocument IS NULL
    THROW 51990, 'Missing expected purchase amount mutation target.', 1;

DISABLE TRIGGER dbo.TR_InventoryDocumentReceiptAmount_Immutable ON dbo.InventoryDocumentReceiptAmount;
DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryDocumentReceiptAmount SET Amount = Amount + 1
WHERE DocumentId = @BadAmountDocument AND LineId = @BadAmountLine;
UPDATE dbo.InventoryLedger SET UnitCost = UnitCost + 1, ValueDelta = ValueDelta + 1 WHERE Id = @BadAmountLedger;
