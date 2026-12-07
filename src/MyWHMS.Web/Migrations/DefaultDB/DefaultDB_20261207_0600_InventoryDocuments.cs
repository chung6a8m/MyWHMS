using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0600)]
public sealed class DefaultDB_20261207_0600_InventoryDocuments : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryOperation ADD ReversesOperationId uniqueidentifier NULL, ReversalReason nvarchar(250) NULL;
            ALTER TABLE dbo.InventoryLedger ADD ReversesLedgerId bigint NULL;

            CREATE TABLE dbo.InventoryDocument (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_InventoryDocument PRIMARY KEY,
                DocumentType varchar(40) COLLATE Latin1_General_100_BIN2 NOT NULL,
                DocumentDate date NOT NULL,
                State tinyint NOT NULL,
                Revision bigint NOT NULL,
                DependsOnDocumentId bigint NULL,
                NegativeAdjustmentReason nvarchar(250) NULL,
                ConfirmedCurrency char(3) NULL,
                PostedOperationId uniqueidentifier NULL,
                ReversalOperationId uniqueidentifier NULL,
                CONSTRAINT FK_InventoryDocument_Dependency FOREIGN KEY (DependsOnDocumentId) REFERENCES dbo.InventoryDocument(Id),
                CONSTRAINT FK_InventoryDocument_Post FOREIGN KEY (PostedOperationId) REFERENCES dbo.InventoryOperation(OperationId),
                CONSTRAINT FK_InventoryDocument_Reversal FOREIGN KEY (ReversalOperationId) REFERENCES dbo.InventoryOperation(OperationId),
                CONSTRAINT CK_InventoryDocument_Dependency CHECK (DependsOnDocumentId IS NULL OR DependsOnDocumentId < Id),
                CONSTRAINT CK_InventoryDocument_Revision CHECK (Revision > 0),
                CONSTRAINT CK_InventoryDocument_State CHECK (
                    (State = 1 AND ConfirmedCurrency IS NULL AND PostedOperationId IS NULL AND ReversalOperationId IS NULL)
                    OR (State = 2 AND ConfirmedCurrency IS NOT NULL AND PostedOperationId IS NULL AND ReversalOperationId IS NULL)
                    OR (State = 3 AND ConfirmedCurrency IS NOT NULL AND PostedOperationId IS NOT NULL AND ReversalOperationId IS NULL)
                    OR (State = 4 AND PostedOperationId IS NULL AND ReversalOperationId IS NULL)
                    OR (State = 5 AND ConfirmedCurrency IS NOT NULL AND PostedOperationId IS NOT NULL AND ReversalOperationId IS NOT NULL))
            );
            CREATE UNIQUE INDEX UX_InventoryDocument_Post ON dbo.InventoryDocument(PostedOperationId) WHERE PostedOperationId IS NOT NULL;
            CREATE UNIQUE INDEX UX_InventoryDocument_Reversal ON dbo.InventoryDocument(ReversalOperationId) WHERE ReversalOperationId IS NOT NULL;
            CREATE INDEX IX_InventoryDocument_Dependency ON dbo.InventoryDocument(DependsOnDocumentId, State);

            CREATE TABLE dbo.InventoryDocumentLine (
                DocumentId bigint NOT NULL,
                LineId bigint NOT NULL,
                WarehouseId int NOT NULL,
                ProductId int NOT NULL,
                UnitMeasureId int NOT NULL,
                Quantity decimal(19,6) NOT NULL,
                AcquisitionUnitCost decimal(19,6) NULL,
                ReservationOrderId bigint NULL,
                ReservationLineId bigint NULL,
                OriginalLedgerId bigint NULL,
                SnapshotBaseUnitMeasureId int NULL,
                SnapshotFactor decimal(19,9) NULL,
                SnapshotBaseQuantity decimal(19,6) NULL,
                CONSTRAINT PK_InventoryDocumentLine PRIMARY KEY (DocumentId, LineId),
                CONSTRAINT FK_InventoryDocumentLine_Document FOREIGN KEY (DocumentId) REFERENCES dbo.InventoryDocument(Id),
                CONSTRAINT FK_InventoryDocumentLine_Warehouse FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouse(Id),
                CONSTRAINT FK_InventoryDocumentLine_Product FOREIGN KEY (ProductId) REFERENCES dbo.Product(Id),
                CONSTRAINT FK_InventoryDocumentLine_Unit FOREIGN KEY (UnitMeasureId) REFERENCES dbo.UnitMeasure(Id),
                CONSTRAINT FK_InventoryDocumentLine_BaseUnit FOREIGN KEY (SnapshotBaseUnitMeasureId) REFERENCES dbo.UnitMeasure(Id),
                CONSTRAINT FK_InventoryDocumentLine_Reservation FOREIGN KEY (ReservationOrderId, ReservationLineId)
                    REFERENCES dbo.InventoryReservation(OrderId, LineId),
                CONSTRAINT FK_InventoryDocumentLine_Original FOREIGN KEY (OriginalLedgerId) REFERENCES dbo.InventoryLedger(Id),
                CONSTRAINT CK_InventoryDocumentLine_Quantity CHECK (LineId > 0 AND Quantity > 0),
                CONSTRAINT CK_InventoryDocumentLine_Reservation CHECK (
                    (ReservationOrderId IS NULL AND ReservationLineId IS NULL) OR (ReservationOrderId IS NOT NULL AND ReservationLineId IS NOT NULL)),
                CONSTRAINT CK_InventoryDocumentLine_Snapshot CHECK (
                    (SnapshotBaseUnitMeasureId IS NULL AND SnapshotFactor IS NULL AND SnapshotBaseQuantity IS NULL)
                    OR (SnapshotBaseUnitMeasureId IS NOT NULL AND SnapshotFactor IS NOT NULL AND SnapshotFactor > 0
                        AND SnapshotBaseQuantity IS NOT NULL AND SnapshotBaseQuantity > 0))
            );
            CREATE INDEX IX_InventoryDocumentLine_Product ON dbo.InventoryDocumentLine(ProductId, DocumentId);
            """);

        Execute.Sql("""
            ALTER TABLE dbo.InventoryOperation ADD CONSTRAINT FK_InventoryOperation_Reverses FOREIGN KEY (ReversesOperationId)
                REFERENCES dbo.InventoryOperation(OperationId);
            ALTER TABLE dbo.InventoryOperation ADD CONSTRAINT CK_InventoryOperation_Reverses CHECK (
                (ReversesOperationId IS NULL AND ReversalReason IS NULL) OR
                (ReversesOperationId IS NOT NULL AND ReversesOperationId <> OperationId AND ReversalReason IS NOT NULL AND LEN(ReversalReason) > 0));
            CREATE UNIQUE INDEX UX_InventoryOperation_Reverses ON dbo.InventoryOperation(ReversesOperationId) WHERE ReversesOperationId IS NOT NULL;

            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT FK_InventoryLedger_Reverses FOREIGN KEY (ReversesLedgerId)
                REFERENCES dbo.InventoryLedger(Id);
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT CK_InventoryLedger_Reverses CHECK (ReversesLedgerId IS NULL OR ReversesLedgerId <> Id);
            CREATE UNIQUE INDEX UX_InventoryLedger_Reverses ON dbo.InventoryLedger(ReversesLedgerId) WHERE ReversesLedgerId IS NOT NULL;

            ALTER TABLE dbo.InventoryLedger DROP CONSTRAINT CK_InventoryLedger_Reservation;
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT CK_InventoryLedger_Reservation CHECK (
                (ReservationOrderId IS NULL AND ReservationLineId IS NULL) OR
                (ReservationOrderId IS NOT NULL AND ReservationLineId IS NOT NULL AND (QuantityDelta < 0 OR ReversesLedgerId IS NOT NULL)));
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocumentLine_Frozen ON dbo.InventoryDocumentLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM (
                        SELECT DocumentId FROM inserted UNION SELECT DocumentId FROM deleted
                    ) AS changed
                    JOIN dbo.InventoryDocument AS document ON document.Id = changed.DocumentId
                    WHERE document.State <> 1
                ) THROW 51061, 'Inventory document lines are frozen after confirmation or cancellation.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory document history.");
}
