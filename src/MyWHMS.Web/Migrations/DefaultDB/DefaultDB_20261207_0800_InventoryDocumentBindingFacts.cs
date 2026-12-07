using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0800)]
public sealed class DefaultDB_20261207_0800_InventoryDocumentBindingFacts : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocument_SealFacts ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId, LineId)))
                            ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
                        WHERE document.State = 3 AND (
                            movement.ReversesLedgerId IS NOT NULL
                            OR (document.DocumentType = 'GoodsReceive' AND (
                                movement.UnitCost IS NULL OR line.AcquisitionUnitCost IS NULL
                                OR movement.UnitCost <> line.AcquisitionUnitCost
                            ))
                        )
                    ) THROW 51080, 'A posting must bind original movements and retain the confirmed receipt unit cost.', 1;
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

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 4 AND ConfirmedCurrency IS NULL)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        WHERE document.State = 4 AND document.ConfirmedCurrency IS NULL
                            AND (line.SnapshotBaseUnitMeasureId IS NOT NULL
                                OR line.SnapshotFactor IS NOT NULL OR line.SnapshotBaseQuantity IS NOT NULL)
                    ) THROW 51080, 'Document cancellation from Draft requires empty confirmation snapshots.', 1;
                END;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory history.");
}
