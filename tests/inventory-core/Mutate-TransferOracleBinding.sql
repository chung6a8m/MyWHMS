IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The transfer binding probe requires an isolated fixture transaction.', 1;

DECLARE @Probe varchar(20) = '$(ProbeCase)';
DECLARE @TransferId bigint = (SELECT TransferId FROM dbo.WarehouseTransferCommand
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a01');
IF @TransferId IS NULL
    THROW 51990, 'Missing historical transfer fixture.', 1;

DISABLE TRIGGER dbo.TR_WarehouseTransferCommand_Binding ON dbo.WarehouseTransferCommand;
IF @Probe = 'Missing'
    DELETE dbo.WarehouseTransferCommand WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a02';
IF @Probe = 'ReceiptDate'
    UPDATE dbo.WarehouseTransferCommand SET ReceiptDate = DATEADD(day, 1, ReceiptDate)
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a02';
IF @Probe = 'ExplicitDateLost'
BEGIN
    UPDATE dbo.WarehouseTransferCommand SET ReceiptDate = NULL
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a02' AND ReceiptDate IS NOT NULL;
    IF @@ROWCOUNT <> 1 THROW 51990, 'Missing original explicit receipt-date fixture.', 1;
END;
IF @Probe = 'OmittedDateAdded'
BEGIN
    UPDATE command SET ReceiptDate = document.DocumentDate
    FROM dbo.WarehouseTransferCommand AS command
    JOIN dbo.InventoryDocument AS document ON document.Id = command.InventoryDocumentId
    WHERE command.OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a05' AND command.ReceiptDate IS NULL;
    IF @@ROWCOUNT <> 1 THROW 51990, 'Missing original omitted receipt-date fixture.', 1;
END;
IF @Probe = 'HistoricalState'
BEGIN
    ALTER TABLE dbo.WarehouseTransferCommand NOCHECK CONSTRAINT CK_WarehouseTransferCommand_Action;
    UPDATE dbo.WarehouseTransferCommand SET ResultingState = 4
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a03' AND ResultingState = 3;
    IF @@ROWCOUNT <> 1 THROW 51990, 'Missing nonfinal historical transfer command.', 1;
END;
IF @Probe = 'Reason'
    UPDATE dbo.WarehouseTransferCommand SET ReversalReason = N'Changed reason'
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a03';
IF @Probe = 'Revision'
    UPDATE dbo.WarehouseTransferCommand SET InputRevision = InputRevision - 1, ResultingRevision = ResultingRevision - 1
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a01';
IF @Probe = 'Audit'
    DELETE dbo.WarehouseTransferCommand WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a04';
IF @Probe = 'Duplicate'
BEGIN
    ALTER TABLE dbo.WarehouseTransferCommand DROP CONSTRAINT AK_WarehouseTransferCommand_Revision, PK_WarehouseTransferCommand;
    INSERT dbo.WarehouseTransferCommand SELECT * FROM dbo.WarehouseTransferCommand
    WHERE OperationId = '8c5af5b7-92f4-4da5-89e7-041299040a02';
END;
