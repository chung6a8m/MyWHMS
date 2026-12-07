using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1400)]
public sealed class DefaultDB_20261207_1400_WarehouseTransfers : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.WarehouseTransfer (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_WarehouseTransfer PRIMARY KEY,
                Number nvarchar(50) NOT NULL CONSTRAINT AK_WarehouseTransfer_Number UNIQUE,
                SourceWarehouseId int NOT NULL CONSTRAINT FK_WarehouseTransfer_Source REFERENCES dbo.Warehouse(Id),
                DestinationWarehouseId int NOT NULL CONSTRAINT FK_WarehouseTransfer_Destination REFERENCES dbo.Warehouse(Id),
                DispatchDocumentId bigint NOT NULL CONSTRAINT AK_WarehouseTransfer_Dispatch UNIQUE
                    CONSTRAINT FK_WarehouseTransfer_Dispatch REFERENCES dbo.InventoryDocument(Id),
                ReceiptDocumentId bigint NULL CONSTRAINT FK_WarehouseTransfer_Receipt REFERENCES dbo.InventoryDocument(Id),
                State tinyint NOT NULL,
                Revision bigint NOT NULL,
                CONSTRAINT CK_WarehouseTransfer_Route CHECK (SourceWarehouseId <> DestinationWarehouseId),
                CONSTRAINT CK_WarehouseTransfer_Revision CHECK (Revision > 0),
                CONSTRAINT CK_WarehouseTransfer_State CHECK (
                    (State IN (1, 2, 3, 5, 6) AND ReceiptDocumentId IS NULL)
                    OR (State = 4 AND ReceiptDocumentId IS NOT NULL AND ReceiptDocumentId > DispatchDocumentId))
            );
            CREATE UNIQUE INDEX UX_WarehouseTransfer_Receipt ON dbo.WarehouseTransfer(ReceiptDocumentId)
                WHERE ReceiptDocumentId IS NOT NULL;
            CREATE INDEX IX_WarehouseTransfer_Source ON dbo.WarehouseTransfer(SourceWarehouseId, Id);
            CREATE INDEX IX_WarehouseTransfer_Destination ON dbo.WarehouseTransfer(DestinationWarehouseId, Id);

            CREATE TABLE dbo.WarehouseTransferCommand (
                OperationId uniqueidentifier NOT NULL CONSTRAINT PK_WarehouseTransferCommand PRIMARY KEY
                    CONSTRAINT FK_WarehouseTransferCommand_Operation REFERENCES dbo.InventoryOperation(OperationId),
                TransferId bigint NOT NULL CONSTRAINT FK_WarehouseTransferCommand_Transfer REFERENCES dbo.WarehouseTransfer(Id),
                Action tinyint NOT NULL,
                InputRevision bigint NOT NULL,
                ResultingState tinyint NOT NULL,
                ResultingRevision bigint NOT NULL,
                InventoryDocumentId bigint NOT NULL CONSTRAINT FK_WarehouseTransferCommand_Document REFERENCES dbo.InventoryDocument(Id),
                ReversalReason nvarchar(250) NULL,
                ReceiptDate date NULL,
                CONSTRAINT AK_WarehouseTransferCommand_Revision UNIQUE (TransferId, InputRevision),
                CONSTRAINT CK_WarehouseTransferCommand_Revision CHECK (InputRevision > 0 AND ResultingRevision - InputRevision = 1),
                CONSTRAINT CK_WarehouseTransferCommand_Action CHECK (
                    (Action = 3 AND ResultingState = 3 AND ReversalReason IS NULL AND ReceiptDate IS NULL)
                    OR (Action = 4 AND ResultingState = 4 AND ReversalReason IS NULL)
                    OR (Action IN (5, 6) AND ((Action = 5 AND ResultingState = 3) OR (Action = 6 AND ResultingState = 6))
                        AND ReversalReason IS NOT NULL AND LEN(ReversalReason) > 0 AND ReceiptDate IS NULL))
            );
            CREATE INDEX IX_WarehouseTransferCommand_Document ON dbo.WarehouseTransferCommand(InventoryDocumentId);

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue) VALUES ('WarehouseTransfer', 'TR', 0);
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_WarehouseTransfer_Lifecycle ON dbo.WarehouseTransfer AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted AS old LEFT JOIN inserted AS next ON next.Id = old.Id WHERE next.Id IS NULL)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS next LEFT JOIN deleted AS old ON old.Id = next.Id
                        WHERE (old.Id IS NULL AND (next.State <> 1 OR next.Revision <> 1))
                            OR (old.Id IS NOT NULL AND (
                                ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:WarehouseTransfer:', old.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                                OR next.Revision - old.Revision <> 1 OR next.Number <> old.Number
                                OR next.DispatchDocumentId <> old.DispatchDocumentId
                                OR NOT ((old.State = 1 AND next.State IN (1, 2, 5))
                                    OR (old.State = 2 AND next.State IN (3, 5))
                                    OR (old.State = 3 AND next.State IN (4, 6))
                                    OR (old.State = 4 AND next.State = 3))
                                OR (next.State <> 1 AND (next.SourceWarehouseId <> old.SourceWarehouseId
                                    OR next.DestinationWarehouseId <> old.DestinationWarehouseId))
                            ))
                    ) THROW 51400, 'Invalid warehouse transfer lifecycle or mutation of frozen route.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next
                    JOIN dbo.InventoryDocument AS dispatch WITH (READCOMMITTEDLOCK) ON dispatch.Id = next.DispatchDocumentId
                    WHERE dispatch.DocumentType <> 'TransferOut' OR dispatch.DependsOnDocumentId IS NOT NULL
                        OR dispatch.State <> CASE next.State WHEN 4 THEN 3 WHEN 5 THEN 4 WHEN 6 THEN 5 ELSE next.State END
                        OR (next.State IN (1, 2, 5) AND dispatch.Revision <> next.Revision)
                        OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = dispatch.Id)
                        OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK)
                            WHERE DocumentId = dispatch.Id AND WarehouseId <> next.SourceWarehouseId)
                ) THROW 51400, 'The transfer must retain the dispatch document for its source warehouse.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next JOIN deleted AS old ON old.Id = next.Id
                    WHERE next.State IN (3, 4, 6) AND NOT EXISTS (
                        SELECT 1 FROM dbo.WarehouseTransferCommand AS command WITH (READCOMMITTEDLOCK)
                        WHERE command.TransferId = next.Id AND command.InputRevision = old.Revision
                            AND command.ResultingState = next.State AND command.ResultingRevision = next.Revision
                            AND command.Action = CASE WHEN old.State = 2 THEN 3 WHEN next.State = 4 THEN 4
                                WHEN old.State = 4 THEN 5 ELSE 6 END
                            AND command.InventoryDocumentId = CASE command.Action WHEN 4 THEN next.ReceiptDocumentId
                                WHEN 5 THEN old.ReceiptDocumentId ELSE next.DispatchDocumentId END
                    )
                ) THROW 51400, 'The transfer transition requires a corresponding durable stock command.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_WarehouseTransferCommand_Binding ON dbo.WarehouseTransferCommand AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS command
                        JOIN dbo.WarehouseTransfer AS transfer WITH (READCOMMITTEDLOCK) ON transfer.Id = command.TransferId
                        JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = command.InventoryDocumentId
                        JOIN dbo.InventoryOperation AS operation WITH (READCOMMITTEDLOCK) ON operation.OperationId = command.OperationId
                        WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:WarehouseTransfer:', transfer.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                            OR transfer.Revision <> command.InputRevision OR operation.SourceNamespace <> 1
                            OR operation.DocumentId <> document.Id
                            OR NOT EXISTS (
                                SELECT 1 WHERE
                                    (command.Action = 3 AND transfer.State = 2 AND document.Id = transfer.DispatchDocumentId
                                        AND document.State = 3 AND operation.OperationId = document.PostedOperationId
                                        AND operation.ReversesOperationId IS NULL)
                                    OR (command.Action = 4 AND transfer.State = 3 AND document.DocumentType = 'TransferIn'
                                        AND document.DependsOnDocumentId = transfer.DispatchDocumentId AND document.State = 3
                                        AND operation.OperationId = document.PostedOperationId AND operation.ReversesOperationId IS NULL
                                        AND (command.ReceiptDate IS NULL OR command.ReceiptDate = document.DocumentDate)
                                        AND NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK)
                                            WHERE DocumentId = document.Id AND WarehouseId <> transfer.DestinationWarehouseId))
                                    OR (command.Action IN (5, 6) AND document.State = 5
                                        AND ((command.Action = 5 AND transfer.State = 4 AND document.Id = transfer.ReceiptDocumentId)
                                            OR (command.Action = 6 AND transfer.State = 3 AND document.Id = transfer.DispatchDocumentId))
                                        AND operation.OperationId = document.ReversalOperationId
                                        AND operation.ReversesOperationId = document.PostedOperationId
                                        AND CONVERT(varbinary(500), operation.ReversalReason) = CONVERT(varbinary(500), command.ReversalReason))
                            )
                    ) THROW 51401, 'A transfer command must immutably bind the matching managed inventory operation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_WarehouseTransfer_StockDocument ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN deleted AS prior ON prior.Id = document.Id
                    LEFT JOIN dbo.WarehouseTransfer AS transfer WITH (READCOMMITTEDLOCK)
                        ON transfer.DispatchDocumentId = COALESCE(document.DependsOnDocumentId, document.Id)
                    WHERE (document.DocumentType IN ('TransferOut', 'TransferIn') OR prior.DocumentType IN ('TransferOut', 'TransferIn'))
                        AND (transfer.Id IS NULL OR document.DocumentType <> prior.DocumentType
                            OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:WarehouseTransfer:', transfer.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                            OR NOT EXISTS (
                                SELECT 1 WHERE
                                    (document.DocumentType = 'TransferOut' AND document.Id = transfer.DispatchDocumentId
                                        AND ((transfer.State = 1 AND document.State IN (1, 2, 4))
                                            OR (transfer.State = 2 AND document.State IN (3, 4))
                                            OR (transfer.State = 3 AND document.State = 5)))
                                    OR (document.DocumentType = 'TransferIn' AND document.DependsOnDocumentId = transfer.DispatchDocumentId
                                        AND ((transfer.State = 3 AND ((prior.State = 1 AND document.State = 2)
                                            OR (prior.State = 2 AND document.State = 3)))
                                            OR (transfer.State = 4 AND document.Id = transfer.ReceiptDocumentId AND document.State = 5))
                                        AND NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK)
                                            WHERE DocumentId = document.Id AND WarehouseId <> transfer.DestinationWarehouseId))
                            )
                        )
                ) THROW 51402, 'Stock document changes must be synchronized by the warehouse transfer workflow.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve transfer history.");
}
