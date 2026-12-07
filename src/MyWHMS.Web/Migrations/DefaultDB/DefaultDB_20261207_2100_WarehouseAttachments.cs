using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_2100)]
public sealed class DefaultDB_20261207_2100_WarehouseAttachments : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.WarehouseAttachment (
                Id uniqueidentifier NOT NULL CONSTRAINT PK_WarehouseAttachment PRIMARY KEY NONCLUSTERED
                    CONSTRAINT DF_WarehouseAttachment_Id DEFAULT NEWID(),
                PurchaseOrderId bigint NULL CONSTRAINT FK_WarehouseAttachment_PurchaseOrder REFERENCES dbo.PurchaseOrder(Id),
                PurchaseReceiptId bigint NULL CONSTRAINT FK_WarehouseAttachment_PurchaseReceipt REFERENCES dbo.PurchaseReceipt(DocumentId),
                SalesOrderId bigint NULL CONSTRAINT FK_WarehouseAttachment_SalesOrder REFERENCES dbo.SalesOrder(Id),
                SalesDeliveryId bigint NULL CONSTRAINT FK_WarehouseAttachment_SalesDelivery REFERENCES dbo.SalesDelivery(DocumentId),
                CommercialReturnId bigint NULL CONSTRAINT FK_WarehouseAttachment_CommercialReturn REFERENCES dbo.CommercialReturn(DocumentId),
                WarehouseTransferId bigint NULL CONSTRAINT FK_WarehouseAttachment_WarehouseTransfer REFERENCES dbo.WarehouseTransfer(Id),
                StockAdjustmentId bigint NULL CONSTRAINT FK_WarehouseAttachment_StockAdjustment REFERENCES dbo.StockAdjustment(DocumentId),
                StockCountId bigint NULL CONSTRAINT FK_WarehouseAttachment_StockCount REFERENCES dbo.StockCount(Id),
                OwnerKind AS CONVERT(varchar(24), CASE
                    WHEN PurchaseOrderId IS NOT NULL THEN 'PurchaseOrder' WHEN PurchaseReceiptId IS NOT NULL THEN 'PurchaseReceipt'
                    WHEN SalesOrderId IS NOT NULL THEN 'SalesOrder' WHEN SalesDeliveryId IS NOT NULL THEN 'SalesDelivery'
                    WHEN CommercialReturnId IS NOT NULL THEN 'CommercialReturn' WHEN WarehouseTransferId IS NOT NULL THEN 'WarehouseTransfer'
                    WHEN StockAdjustmentId IS NOT NULL THEN 'StockAdjustment' WHEN StockCountId IS NOT NULL THEN 'StockCount' END) PERSISTED,
                OwnerId AS COALESCE(PurchaseOrderId, PurchaseReceiptId, SalesOrderId, SalesDeliveryId,
                    CommercialReturnId, WarehouseTransferId, StockAdjustmentId, StockCountId) PERSISTED,
                Name nvarchar(180) NOT NULL,
                MediaType varchar(80) NOT NULL,
                Content varbinary(max) NOT NULL,
                Size AS CONVERT(int, DATALENGTH(Content)) PERSISTED,
                UploadedAtUtc datetime2(7) NOT NULL CONSTRAINT DF_WarehouseAttachment_UploadedAtUtc DEFAULT SYSUTCDATETIME(),
                CONSTRAINT CK_WarehouseAttachment_Owner CHECK (
                    (CASE WHEN PurchaseOrderId IS NULL THEN 0 ELSE 1 END + CASE WHEN PurchaseReceiptId IS NULL THEN 0 ELSE 1 END
                    + CASE WHEN SalesOrderId IS NULL THEN 0 ELSE 1 END + CASE WHEN SalesDeliveryId IS NULL THEN 0 ELSE 1 END
                    + CASE WHEN CommercialReturnId IS NULL THEN 0 ELSE 1 END + CASE WHEN WarehouseTransferId IS NULL THEN 0 ELSE 1 END
                    + CASE WHEN StockAdjustmentId IS NULL THEN 0 ELSE 1 END + CASE WHEN StockCountId IS NULL THEN 0 ELSE 1 END) = 1),
                CONSTRAINT CK_WarehouseAttachment_Size CHECK (Size BETWEEN 1 AND 10485760),
                CONSTRAINT CK_WarehouseAttachment_Name CHECK (DATALENGTH(Name) > 0
                    AND DATALENGTH(Name) = DATALENGTH(LTRIM(RTRIM(Name)))),
                CONSTRAINT CK_WarehouseAttachment_MediaType CHECK (MediaType IN ('application/pdf', 'image/png', 'image/jpeg',
                    'application/vnd.openxmlformats-officedocument.wordprocessingml.document',
                    'application/vnd.openxmlformats-officedocument.spreadsheetml.sheet'))
            );
            CREATE INDEX IX_WarehouseAttachment_Owner ON dbo.WarehouseAttachment(OwnerKind, OwnerId, UploadedAtUtc DESC, Id DESC)
                INCLUDE (Name, MediaType, Size);
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_WarehouseAttachment_Immutable ON dbo.WarehouseAttachment INSTEAD OF UPDATE AS
                THROW 51830, 'An attachment and its warehouse owner binding are immutable.', 1;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve stored attachments.");
}
