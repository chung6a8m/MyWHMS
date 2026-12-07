-- Move a genuine reversal to an earlier equal-value receipt, keeping both compensating facts and bindings coherent.
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The purchase mutation probe requires an isolated fixture transaction.', 1;

DECLARE @EarlyDocument bigint, @EarlyOperation uniqueidentifier, @EarlyLedger bigint,
    @LateDocument bigint, @MovedOperation uniqueidentifier, @MovedLedger bigint;
SELECT TOP (1) @EarlyDocument = document.Id, @EarlyOperation = document.PostedOperationId, @EarlyLedger = ledger.Id
FROM dbo.InventoryDocument AS document
JOIN dbo.InventoryLedger AS ledger ON ledger.OperationId = document.PostedOperationId
JOIN dbo.Product AS product ON product.Id = ledger.ProductId
JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = document.Id
WHERE document.State = 3 AND product.Number = '03A-CUMULATIVE' AND ledger.ValueDelta = 33.333333
ORDER BY ledger.Id;
SELECT TOP (1) @LateDocument = document.Id, @MovedOperation = document.ReversalOperationId, @MovedLedger = compensation.Id
FROM dbo.InventoryDocument AS document
JOIN dbo.InventoryLedger AS compensation ON compensation.OperationId = document.ReversalOperationId
JOIN dbo.Product AS product ON product.Id = compensation.ProductId
JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = document.Id
WHERE document.State = 5 AND product.Number = '03A-CUMULATIVE' AND compensation.ValueDelta = -33.333333
ORDER BY compensation.Id;
IF @EarlyDocument IS NULL OR @LateDocument IS NULL
    THROW 51990, 'Missing expected purchase reversal sequence mutation targets.', 1;

DISABLE TRIGGER ALL ON dbo.InventoryDocument;
DISABLE TRIGGER ALL ON dbo.InventoryOperation;
DISABLE TRIGGER ALL ON dbo.InventoryLedger;
UPDATE dbo.InventoryDocument SET State = 3, Revision = Revision - 1, ReversalOperationId = NULL WHERE Id = @LateDocument;
UPDATE dbo.InventoryOperation SET ReversesOperationId = @EarlyOperation, DocumentId = @EarlyDocument WHERE OperationId = @MovedOperation;
UPDATE dbo.InventoryLedger SET ReversesLedgerId = @EarlyLedger WHERE Id = @MovedLedger;
UPDATE dbo.InventoryDocument SET State = 5, Revision = Revision + 1, ReversalOperationId = @MovedOperation WHERE Id = @EarlyDocument;
