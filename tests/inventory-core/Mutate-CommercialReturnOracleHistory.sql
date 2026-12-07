-- Mutations use the separate-process replay fixture on a disposable LocalDB database.
SET QUOTED_IDENTIFIER ON;
IF @@TRANCOUNT <> 1 OR DB_NAME() <> 'InventoryFresh'
    THROW 51990, 'The commercial return mutation probe requires an isolated fixture transaction.', 1;

DECLARE @Probe varchar(24) = '$(ProbeCase)';
DECLARE @Post uniqueidentifier = '7962851f-f8c8-489b-976d-a25fa372dba1';
DECLARE @Reverse uniqueidentifier = '7962851f-f8c8-489b-976d-a25fa372dba2';
DECLARE @Return bigint, @Source bigint, @Line bigint;
SELECT @Return = document.Id, @Source = document.DependsOnDocumentId, @Line = line.LineId
FROM dbo.InventoryDocument AS document
JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = document.Id
JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = document.Id
WHERE document.PostedOperationId = @Post AND document.ReversalOperationId = @Reverse
    AND document.State = 5 AND document.DocumentType = 'PurchaseReturn'
    AND line.Quantity = 1 AND line.SnapshotFactor = 1 AND line.SnapshotBaseQuantity = 1;
IF @Return IS NULL
    THROW 51990, 'Missing the expected reversed purchase return mutation target.', 1;

IF @Probe = 'MetadataGuard'
    DELETE dbo.CommercialReturn WHERE DocumentId = @Return;
ELSE IF @Probe = 'MissingMetadata'
BEGIN
    DISABLE TRIGGER dbo.TR_CommercialReturn_Binding ON dbo.CommercialReturn;
    DELETE dbo.CommercialReturn WHERE DocumentId = @Return;
    IF @@ROWCOUNT <> 1 THROW 51990, 'The return metadata mutation did not change exactly one row.', 1;
    ENABLE TRIGGER dbo.TR_CommercialReturn_Binding ON dbo.CommercialReturn;
END
ELSE IF @Probe IN ('SourceIdentity', 'FrozenUom', 'QuantityValue')
BEGIN
    DISABLE TRIGGER dbo.TR_CommercialReturn_Line, dbo.TR_InventoryDocumentLine_Frozen ON dbo.InventoryDocumentLine;
    IF @Probe = 'SourceIdentity'
    BEGIN
        DECLARE @WrongLedger bigint = (
            SELECT MIN(movement.Id)
            FROM dbo.PurchaseReceipt AS receipt
            JOIN dbo.InventoryDocument AS original ON original.Id = receipt.DocumentId
            JOIN dbo.InventoryLedger AS movement ON movement.OperationId = original.PostedOperationId
            WHERE original.Id <> @Source);
        IF @WrongLedger IS NULL THROW 51990, 'Missing the replacement source movement from another receipt.', 1;
        UPDATE dbo.InventoryDocumentLine SET OriginalLedgerId = @WrongLedger WHERE DocumentId = @Return AND LineId = @Line;
    END;
    IF @Probe = 'FrozenUom'
        UPDATE dbo.InventoryDocumentLine SET Quantity = 0.5, SnapshotFactor = 2 WHERE DocumentId = @Return AND LineId = @Line;
    IF @Probe = 'QuantityValue'
    BEGIN
        UPDATE dbo.InventoryDocumentLine SET Quantity = 1.5, SnapshotBaseQuantity = 1.5
        WHERE DocumentId = @Return AND LineId = @Line;
        -- Keep the return and its compensation balanced while assigning the wrong cumulative value.
        DISABLE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger;
        UPDATE dbo.InventoryLedger SET QuantityDelta = -1.5, ValueDelta = -33.333334 WHERE OperationId = @Post AND LineId = @Line;
        UPDATE dbo.InventoryLedger SET QuantityDelta = 1.5, ValueDelta = 33.333334 WHERE OperationId = @Reverse AND LineId = @Line;
        IF @@ROWCOUNT <> 1 THROW 51990, 'The return allocation mutation missed its compensation.', 1;
        ENABLE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger;
    END;
    ENABLE TRIGGER dbo.TR_CommercialReturn_Line, dbo.TR_InventoryDocumentLine_Frozen ON dbo.InventoryDocumentLine;
END
ELSE IF @Probe = 'Compensation'
BEGIN
    DISABLE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger;
    UPDATE dbo.InventoryLedger SET ValueDelta = ValueDelta + 0.000001 WHERE OperationId = @Reverse AND LineId = @Line;
    IF @@ROWCOUNT <> 1 THROW 51990, 'The return compensation mutation did not change exactly one row.', 1;
    ENABLE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger;
END
ELSE
    THROW 51990, 'Unknown commercial return mutation probe.', 1;

IF EXISTS (SELECT 1 FROM sys.triggers WHERE is_disabled = 1 AND name IN (
    'TR_CommercialReturn_Binding', 'TR_CommercialReturn_Line', 'TR_InventoryDocumentLine_Frozen', 'TR_InventoryLedger_Immutable'))
    THROW 51990, 'Restore all mutation guards before running the return oracle.', 1;
PRINT CONCAT('05R-RETURN-MUTATION ', @Probe, ': return=', @Return, ', source=', @Source,
    ', line=', @Line, ', post=', CONVERT(varchar(36), @Post), ', reverse=', CONVERT(varchar(36), @Reverse),
    '; changed disposable history with guards restored before reconciliation');
