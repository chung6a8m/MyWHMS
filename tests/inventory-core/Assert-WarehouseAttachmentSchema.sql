SET NOCOUNT ON;

IF OBJECT_ID('dbo.WarehouseAttachment', 'U') IS NULL
    OR NOT EXISTS (SELECT 1 FROM sys.triggers WHERE object_id = OBJECT_ID('dbo.TR_WarehouseAttachment_Immutable') AND is_disabled = 0)
    OR (SELECT COUNT(*) FROM sys.foreign_keys WHERE parent_object_id = OBJECT_ID('dbo.WarehouseAttachment')
        AND is_disabled = 0 AND is_not_trusted = 0) <> 8
    THROW 52030, 'Attachment storage requires an immutable binding to exactly one supported warehouse owner.', 1;
GO

IF EXISTS (
    SELECT 1 FROM dbo.WarehouseAttachment
    WHERE OwnerKind IS NULL OR OwnerId IS NULL OR DATALENGTH(Content) <> Size
        OR Size NOT BETWEEN 1 AND 10485760
        OR (CASE WHEN PurchaseOrderId IS NULL THEN 0 ELSE 1 END + CASE WHEN PurchaseReceiptId IS NULL THEN 0 ELSE 1 END
            + CASE WHEN SalesOrderId IS NULL THEN 0 ELSE 1 END + CASE WHEN SalesDeliveryId IS NULL THEN 0 ELSE 1 END
            + CASE WHEN CommercialReturnId IS NULL THEN 0 ELSE 1 END + CASE WHEN WarehouseTransferId IS NULL THEN 0 ELSE 1 END
            + CASE WHEN StockAdjustmentId IS NULL THEN 0 ELSE 1 END + CASE WHEN StockCountId IS NULL THEN 0 ELSE 1 END) <> 1
) THROW 52031, 'Stored attachment bytes or owner binding disagree with metadata.', 1;

PRINT '05C-ATTACHMENT-SCHEMA PASS: owner binding and stored bytes are consistent';
