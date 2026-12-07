using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1600)]
public sealed class DefaultDB_20261207_1600_StockAdjustments : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.StockAdjustment (
                DocumentId bigint NOT NULL CONSTRAINT PK_StockAdjustment PRIMARY KEY
                    CONSTRAINT FK_StockAdjustment_Document REFERENCES dbo.InventoryDocument(Id),
                Number nvarchar(50) NOT NULL CONSTRAINT AK_StockAdjustment_Number UNIQUE,
                Kind tinyint NOT NULL,
                Reason nvarchar(250) NULL,
                ScrapWarehouseId int NULL CONSTRAINT FK_StockAdjustment_ScrapWarehouse REFERENCES dbo.Warehouse(Id),
                CONSTRAINT CK_StockAdjustment_Kind CHECK ((Kind IN (1, 2) AND ScrapWarehouseId IS NULL)
                    OR (Kind = 3 AND ScrapWarehouseId IS NOT NULL)),
                CONSTRAINT CK_StockAdjustment_Reason CHECK (Reason IS NULL OR
                    (DATALENGTH(Reason) > 0 AND DATALENGTH(Reason) = DATALENGTH(LTRIM(RTRIM(Reason)))))
            );
            CREATE INDEX IX_StockAdjustment_ScrapWarehouse ON dbo.StockAdjustment(ScrapWarehouseId, DocumentId)
                WHERE ScrapWarehouseId IS NOT NULL;

            CREATE TABLE dbo.StockAdjustmentAudit (
                DocumentId bigint NOT NULL CONSTRAINT FK_StockAdjustmentAudit_Adjustment REFERENCES dbo.StockAdjustment(DocumentId),
                Revision bigint NOT NULL,
                Action varchar(10) COLLATE Latin1_General_100_BIN2 NOT NULL,
                ActorUserId int NOT NULL,
                OccurredAtUtc datetime2(7) NOT NULL,
                OperationId uniqueidentifier NULL CONSTRAINT FK_StockAdjustmentAudit_Operation REFERENCES dbo.InventoryOperation(OperationId),
                CONSTRAINT PK_StockAdjustmentAudit PRIMARY KEY (DocumentId, Revision),
                CONSTRAINT CK_StockAdjustmentAudit_Revision CHECK (Revision > 0 AND ActorUserId > 0),
                CONSTRAINT CK_StockAdjustmentAudit_Action CHECK (DATALENGTH(Action) = LEN(Action) AND (
                    (Action IN ('Create', 'Update', 'Confirm', 'Cancel') AND OperationId IS NULL)
                    OR (Action IN ('Post', 'Reverse') AND OperationId IS NOT NULL)))
            );
            CREATE UNIQUE INDEX UX_StockAdjustmentAudit_Operation ON dbo.StockAdjustmentAudit(OperationId) WHERE OperationId IS NOT NULL;

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue)
                VALUES ('PositiveAdjustment', 'PADJ', 0), ('NegativeAdjustment', 'NADJ', 0), ('Scrapping', 'SCR', 0);
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockAdjustment_Facts ON dbo.StockAdjustment AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted AS prior LEFT JOIN inserted AS adjustment ON adjustment.DocumentId = prior.DocumentId
                    WHERE adjustment.DocumentId IS NULL)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS adjustment
                        LEFT JOIN deleted AS prior ON prior.DocumentId = adjustment.DocumentId
                        JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                            ON document.Id = adjustment.DocumentId
                        WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockAdjustment:', adjustment.DocumentId), 'Transaction'), 'NoLock') <> 'Exclusive'
                            OR document.State <> 1 OR (prior.DocumentId IS NULL AND document.Revision <> 1)
                            OR (prior.DocumentId IS NOT NULL AND (prior.Kind <> adjustment.Kind
                                OR CONVERT(varbinary(100), prior.Number) <> CONVERT(varbinary(100), adjustment.Number)))
                            OR document.DocumentType <> CASE adjustment.Kind
                                WHEN 1 THEN 'PositiveAdjustment' WHEN 2 THEN 'NegativeAdjustment' ELSE 'Scrapping' END
                            OR document.DependsOnDocumentId IS NOT NULL OR document.UsesAcquisitionAmounts <> 0
                            OR EXISTS (
                                SELECT CONVERT(varbinary(500), document.NegativeAdjustmentReason)
                                EXCEPT SELECT CASE WHEN adjustment.Kind = 2 THEN CONVERT(varbinary(500), adjustment.Reason) END)
                            OR NOT EXISTS (
                                SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                                WHERE DocumentId = adjustment.DocumentId)
                            OR EXISTS (
                                SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                                WHERE DocumentId = adjustment.DocumentId AND (ReservationOrderId IS NOT NULL OR OriginalLedgerId IS NOT NULL
                                    OR (adjustment.Kind = 3 AND WarehouseId <> adjustment.ScrapWarehouseId)))
                    ) THROW 51600, 'Invalid adjustment metadata or change to a frozen document.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockAdjustment_Audit ON dbo.StockAdjustmentAudit AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS entry
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON document.Id = entry.DocumentId
                    WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockAdjustment:', entry.DocumentId), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR entry.Revision <> document.Revision
                        OR (entry.Revision > 1 AND NOT EXISTS (
                            SELECT 1 FROM dbo.StockAdjustmentAudit WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockAdjustmentAudit (DocumentId, Revision)))
                            WHERE DocumentId = entry.DocumentId AND Revision = entry.Revision - 1))
                        OR NOT EXISTS (
                            SELECT 1 WHERE
                                (document.State = 1 AND ((entry.Action = 'Create' AND entry.Revision = 1)
                                    OR (entry.Action = 'Update' AND entry.Revision > 1)))
                                OR (document.State = 2 AND entry.Action = 'Confirm')
                                OR (document.State = 4 AND entry.Action = 'Cancel')
                                OR (document.State = 3 AND entry.Action = 'Post' AND entry.OperationId = document.PostedOperationId)
                                OR (document.State = 5 AND entry.Action = 'Reverse' AND entry.OperationId = document.ReversalOperationId)
                        )
                ) THROW 51601, 'Adjustment audit entries must immutably bind the current document revision and operation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockAdjustment_Document ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType IN ('PositiveAdjustment', 'NegativeAdjustment', 'Scrapping'))
                    AND NOT EXISTS (SELECT 1 FROM deleted WHERE DocumentType IN ('PositiveAdjustment', 'NegativeAdjustment', 'Scrapping'))
                    RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.StockAdjustment AS adjustment WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockAdjustment (DocumentId)))
                        ON adjustment.DocumentId = document.Id
                    WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockAdjustment:', document.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR document.DocumentType <> CASE adjustment.Kind
                            WHEN 1 THEN 'PositiveAdjustment' WHEN 2 THEN 'NegativeAdjustment' ELSE 'Scrapping' END
                        OR document.DependsOnDocumentId IS NOT NULL OR document.UsesAcquisitionAmounts <> 0
                        OR (document.State <> 1 AND EXISTS (
                            SELECT CONVERT(varbinary(500), document.NegativeAdjustmentReason)
                            EXCEPT SELECT CASE WHEN adjustment.Kind = 2 THEN CONVERT(varbinary(500), adjustment.Reason) END))
                ) THROW 51602, 'A linked adjustment document must retain its source type and be changed through the adjustment workflow.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockAdjustment_DocumentLine ON dbo.InventoryDocumentLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM (SELECT DocumentId FROM inserted UNION SELECT DocumentId FROM deleted) AS changed
                    JOIN dbo.StockAdjustment AS adjustment WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockAdjustment (DocumentId)))
                        ON adjustment.DocumentId = changed.DocumentId
                    WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockAdjustment:', adjustment.DocumentId), 'Transaction'), 'NoLock') <> 'Exclusive'
                ) THROW 51602, 'Linked adjustment lines must be changed through the adjustment workflow.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve stock adjustment history.");
}
