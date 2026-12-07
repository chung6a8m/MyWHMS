SET NOCOUNT ON;

IF OBJECT_ID('dbo.WarehouseTransfer', 'U') IS NULL OR OBJECT_ID('dbo.WarehouseTransferCommand', 'U') IS NULL
    OR OBJECT_ID('dbo.TR_WarehouseTransfer_Lifecycle', 'TR') IS NULL
    OR OBJECT_ID('dbo.TR_WarehouseTransferCommand_Binding', 'TR') IS NULL
    OR OBJECT_ID('dbo.TR_WarehouseTransfer_StockDocument', 'TR') IS NULL
    THROW 51940, 'Missing transfer tables or lifecycle guards.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.WarehouseTransfer AS transfer
    JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = transfer.DispatchDocumentId
    LEFT JOIN dbo.InventoryDocument AS receipt ON receipt.Id = transfer.ReceiptDocumentId
    OUTER APPLY (
        SELECT COUNT_BIG(*) AS ReceiptCount, MIN(child.Id) AS ReceiptId
        FROM dbo.InventoryDocument AS child
        WHERE child.DependsOnDocumentId = dispatch.Id AND child.DocumentType = 'TransferIn' AND child.State = 3
    ) AS effective
    WHERE transfer.SourceWarehouseId = transfer.DestinationWarehouseId OR dispatch.DocumentType <> 'TransferOut'
        OR dispatch.State <> CASE transfer.State WHEN 4 THEN 3 WHEN 5 THEN 4 WHEN 6 THEN 5 ELSE transfer.State END
        OR effective.ReceiptCount <> CASE transfer.State WHEN 4 THEN 1 ELSE 0 END
        OR (transfer.State = 4 AND (transfer.ReceiptDocumentId IS NULL OR receipt.Id <> effective.ReceiptId))
        OR (transfer.State <> 4 AND transfer.ReceiptDocumentId IS NOT NULL)
        OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = dispatch.Id AND WarehouseId <> transfer.SourceWarehouseId)
        OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = receipt.Id AND WarehouseId <> transfer.DestinationWarehouseId)
) THROW 51941, 'Transfer state and effective dispatch or receipt diverged.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.InventoryDocument AS receipt
    JOIN dbo.InventoryDocument AS dispatch ON dispatch.Id = receipt.DependsOnDocumentId
    JOIN dbo.WarehouseTransfer AS transfer ON transfer.DispatchDocumentId = dispatch.Id
    CROSS APPLY (
        SELECT WarehouseId, LineId, ProductId, BaseUnitMeasureId, QuantityDelta, ValueDelta
        FROM dbo.InventoryLedger WHERE OperationId = dispatch.PostedOperationId
    ) AS issue
    LEFT JOIN dbo.InventoryLedger AS incoming ON incoming.OperationId = receipt.PostedOperationId AND incoming.LineId = issue.LineId
    LEFT JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId = receipt.Id AND amount.LineId = issue.LineId
    WHERE receipt.DocumentType = 'TransferIn' AND receipt.State IN (3, 5) AND (
        issue.WarehouseId <> transfer.SourceWarehouseId OR incoming.WarehouseId <> transfer.DestinationWarehouseId
        OR incoming.Id IS NULL OR incoming.ProductId <> issue.ProductId OR incoming.BaseUnitMeasureId <> issue.BaseUnitMeasureId
        OR incoming.QuantityDelta <> -issue.QuantityDelta OR ISNULL(incoming.ValueDelta, -1) <> -issue.ValueDelta
        OR ISNULL(amount.Amount, -1) <> incoming.ValueDelta
        OR EXISTS (SELECT 1 FROM dbo.InventoryValueAdjustment WHERE ReceiptLedgerId = incoming.Id)
    )
) THROW 51942, 'Transfer receipt did not carry the exact dispatch quantity and value.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.WarehouseTransferCommand AS command
    LEFT JOIN dbo.InventoryOperation AS operation ON operation.OperationId = command.OperationId
    LEFT JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
    LEFT JOIN dbo.WarehouseTransfer AS transfer ON transfer.Id = command.TransferId
    WHERE operation.OperationId IS NULL OR document.Id IS NULL OR transfer.Id IS NULL
        OR operation.DocumentId <> document.Id OR operation.SourceNamespace <> 1
        OR command.ResultingRevision <> command.InputRevision + 1 OR command.ResultingRevision > transfer.Revision
        OR (command.Action IN (3, 6) AND transfer.DispatchDocumentId <> document.Id)
        OR (command.Action IN (4, 5) AND (document.DocumentType <> 'TransferIn' OR document.DependsOnDocumentId <> transfer.DispatchDocumentId))
        OR (command.Action IN (3, 4) AND (document.PostedOperationId IS NULL OR document.PostedOperationId <> command.OperationId
            OR operation.ReversesOperationId IS NOT NULL OR (command.ReceiptDate IS NOT NULL AND command.ReceiptDate <> document.DocumentDate)))
        OR (command.Action IN (5, 6) AND (document.ReversalOperationId IS NULL OR document.ReversalOperationId <> command.OperationId
            OR operation.ReversesOperationId IS NULL OR operation.ReversesOperationId <> document.PostedOperationId
            OR EXISTS (SELECT CONVERT(varbinary(500), operation.ReversalReason)
                EXCEPT SELECT CONVERT(varbinary(500), command.ReversalReason))))
) THROW 51943, 'Transfer operation receipt disagrees with immutable inventory facts.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.InventoryDocument AS document
    CROSS APPLY (VALUES (document.PostedOperationId, CASE document.DocumentType WHEN 'TransferOut' THEN 3 ELSE 4 END),
        (document.ReversalOperationId, CASE document.DocumentType WHEN 'TransferOut' THEN 6 ELSE 5 END)) AS expected(OperationId, Action)
    LEFT JOIN dbo.WarehouseTransfer AS transfer ON transfer.DispatchDocumentId =
        CASE document.DocumentType WHEN 'TransferOut' THEN document.Id ELSE document.DependsOnDocumentId END
    WHERE document.DocumentType IN ('TransferOut', 'TransferIn') AND expected.OperationId IS NOT NULL
        AND (SELECT COUNT_BIG(*) FROM dbo.WarehouseTransferCommand AS command
            WHERE command.OperationId = expected.OperationId AND command.Action = expected.Action
                AND command.TransferId = transfer.Id AND command.InventoryDocumentId = document.Id) <> 1
) THROW 51944, 'A historical transfer stock operation does not have exactly one command audit binding.', 1;

IF EXISTS (
    SELECT 1 FROM (
        SELECT command.*, ROW_NUMBER() OVER (PARTITION BY TransferId ORDER BY InputRevision DESC) AS LatestRank,
            LAG(Action, 1, 0) OVER (PARTITION BY TransferId ORDER BY InputRevision) AS PriorAction,
            LAG(InventoryDocumentId) OVER (PARTITION BY TransferId ORDER BY InputRevision) AS PriorDocumentId
        FROM dbo.WarehouseTransferCommand AS command
    ) AS history
    JOIN dbo.WarehouseTransfer AS transfer ON transfer.Id = history.TransferId
    WHERE history.ResultingRevision <> transfer.Revision - history.LatestRank + 1
        OR history.ResultingState <> CASE history.Action WHEN 3 THEN 3 WHEN 4 THEN 4 WHEN 5 THEN 3 WHEN 6 THEN 6 ELSE 0 END
        OR (history.LatestRank = 1 AND history.ResultingState <> transfer.State)
        OR NOT ((history.Action = 3 AND history.PriorAction = 0 AND history.InputRevision >= 2)
            OR (history.Action IN (4, 6) AND history.PriorAction IN (3, 5))
            OR (history.Action = 5 AND history.PriorAction = 4 AND history.InventoryDocumentId = history.PriorDocumentId))
) THROW 51945, 'Transfer command revisions do not form the historical transition sequence.', 1;

-- The fixture submits these two inputs explicitly in TransferWorkflowContracts.
-- A stock document stores the effective date and cannot recover whether it was supplied.
DECLARE @HistoricalFixture bigint = (SELECT TransferId FROM dbo.WarehouseTransferCommand
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a01');
IF @HistoricalFixture IS NOT NULL
BEGIN
    IF EXISTS (
        SELECT expected.OperationId, expected.InputRevision, expected.ReceiptDate
        FROM (VALUES
            (CONVERT(uniqueidentifier, '8c5af5b7-92f4-4da5-89e7-041299040a02'), 3, CONVERT(date, '20261207')),
            (CONVERT(uniqueidentifier, '8c5af5b7-92f4-4da5-89e7-041299040a05'), 5, CONVERT(date, NULL))
        ) AS expected(OperationId, InputRevision, ReceiptDate)
        EXCEPT
        SELECT OperationId, InputRevision, ReceiptDate FROM dbo.WarehouseTransferCommand
        WHERE TransferId = @HistoricalFixture AND Action = 4
    ) THROW 51946, 'Historical transfer fixture receipt date differs from its original command input.', 1;
    PRINT 'F20-02 PASS: both historical transfer fixture receipt-date tuples match their original inputs';
END;

PRINT '04A-ORACLE-01 PASS: independent transfer state, exact acquisition, and operation bindings';
