using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0900)]
public sealed class DefaultDB_20261207_0900_InventoryReceiptAmounts : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryDocument ADD UsesAcquisitionAmounts bit NOT NULL
                CONSTRAINT DF_InventoryDocument_UsesAcquisitionAmounts DEFAULT 0;
            """);

        Execute.Sql("""
            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_AmountType CHECK (
                UsesAcquisitionAmounts = 0 OR (DocumentType = 'GoodsReceive' AND DependsOnDocumentId IS NULL
                    AND NegativeAdjustmentReason IS NULL));

            CREATE TABLE dbo.InventoryDocumentReceiptAmount (
                DocumentId bigint NOT NULL,
                LineId bigint NOT NULL,
                Amount decimal(28,6) NOT NULL,
                CONSTRAINT PK_InventoryDocumentReceiptAmount PRIMARY KEY (DocumentId, LineId),
                CONSTRAINT FK_InventoryDocumentReceiptAmount_Line FOREIGN KEY (DocumentId, LineId)
                    REFERENCES dbo.InventoryDocumentLine(DocumentId, LineId),
                CONSTRAINT CK_InventoryDocumentReceiptAmount_NonNegative CHECK (Amount >= 0)
            );
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocumentReceiptAmount_Confirmed ON dbo.InventoryDocumentReceiptAmount AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS amount
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON document.Id = amount.DocumentId
                    WHERE document.UsesAcquisitionAmounts = 0 OR document.State <> 2
                ) THROW 51081, 'A receipt amount requires a confirmed amount-bearing document.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocumentReceiptAmount_Immutable ON dbo.InventoryDocumentReceiptAmount
            INSTEAD OF UPDATE, DELETE AS
                THROW 51081, 'Receipt acquisition amounts are immutable.', 1;
            """);

        Execute.Sql("""
            ALTER TRIGGER dbo.TR_InventoryDocument_SealFacts ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document JOIN deleted AS beforeDoc ON beforeDoc.Id = document.Id
                    WHERE beforeDoc.UsesAcquisitionAmounts <> document.UsesAcquisitionAmounts
                ) THROW 51081, 'A stock document cannot change its acquisition mode.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                        ON line.DocumentId = document.Id
                    WHERE document.State = 2 AND document.UsesAcquisitionAmounts = 1 AND line.AcquisitionUnitCost IS NOT NULL
                ) THROW 51081, 'Amount-bearing receipts cannot accept a price-only line.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId, LineId)))
                            ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
                        LEFT JOIN dbo.InventoryDocumentReceiptAmount AS acquisition WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentReceiptAmount (DocumentId, LineId)))
                            ON acquisition.DocumentId = line.DocumentId AND acquisition.LineId = line.LineId
                        -- Compare the integer distance from the proposed cost to the exact quotient.
                        -- The boundary belongs to the candidate only when its last digit is even.
                        CROSS APPLY (VALUES (
                            CONVERT(decimal(34,0), acquisition.Amount * 1000000000000),
                            CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000),
                            CONVERT(decimal(19,0), movement.UnitCost * 1000000)
                        )) AS scaled(Numerator, Quantity, Cost)
                        CROSS APPLY (VALUES (
                            ABS(scaled.Numerator - scaled.Quantity * scaled.Cost), scaled.Quantity / 2
                        )) AS rounding(Distance, Midpoint)
                        WHERE document.State = 3 AND (
                            movement.ReversesLedgerId IS NOT NULL
                            OR (document.DocumentType = 'GoodsReceive' AND document.UsesAcquisitionAmounts = 0 AND (
                                movement.UnitCost IS NULL OR line.AcquisitionUnitCost IS NULL
                                OR movement.UnitCost <> line.AcquisitionUnitCost
                            ))
                            OR (document.UsesAcquisitionAmounts = 1 AND (
                                acquisition.Amount IS NULL OR movement.ValueDelta IS NULL OR movement.ValueDelta <> acquisition.Amount
                                OR movement.UnitCost IS NULL OR line.AcquisitionUnitCost IS NOT NULL
                                OR rounding.Distance > rounding.Midpoint
                                OR (rounding.Distance = rounding.Midpoint AND scaled.Cost % 2 <> 0)
                            ))
                        )
                    ) THROW 51080, 'A posting must bind original movements and retain its receipt cost facts.', 1;
                END;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 5)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = document.ReversalOperationId
                            AND reversal.ReversesOperationId = document.PostedOperationId
                        WHERE document.State = 5 AND (reversal.DocumentDate IS NULL OR reversal.DocumentDate <> reversal.BusinessDate)
                    ) THROW 51080, 'A reversal document date must equal its business date.', 1;
                END;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.InventoryDocumentReceiptAmount AS amount WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentReceiptAmount (DocumentId)))
                        ON amount.DocumentId = document.Id
                    WHERE document.State = 4
                ) THROW 51081, 'A cancelled receipt cannot retain an acquisition allocation.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 4 AND ConfirmedCurrency IS NULL)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        WHERE document.State = 4 AND document.ConfirmedCurrency IS NULL
                            AND (line.SnapshotBaseUnitMeasureId IS NOT NULL OR line.SnapshotFactor IS NOT NULL OR line.SnapshotBaseQuantity IS NOT NULL)
                    ) THROW 51080, 'Document cancellation from Draft requires empty confirmation snapshots.', 1;
                END;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory history.");
}
