using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1900)]
public sealed class DefaultDB_20261207_1900_StockCountPostingWatermark : Migration
{
    public override void Up() => Execute.Sql("""
        CREATE TRIGGER dbo.TR_StockCount_PostingWatermark ON dbo.StockCount AFTER UPDATE AS
        BEGIN
            SET NOCOUNT ON;

            IF NOT EXISTS (SELECT 1 FROM inserted AS counted JOIN deleted AS prior ON prior.Id = counted.Id
                WHERE prior.State = 2 AND counted.State = 3)
                RETURN;

            -- Check every frozen key under the same transaction-owned lock as a stock writer.
            -- Only the stock operation bound to this count revision can be newer than the snapshot.
            IF EXISTS (
                SELECT 1 FROM inserted AS counted
                JOIN deleted AS prior ON prior.Id = counted.Id
                JOIN dbo.StockCountLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                    ON line.CountId = counted.Id
                LEFT JOIN dbo.StockCountAudit AS posting WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountAudit (CountId, Revision)))
                    ON posting.CountId = counted.Id AND posting.Revision = counted.Revision AND posting.Action = 'Post'
                    AND posting.InputRevision = prior.Revision AND posting.VarianceDocumentId = counted.VarianceDocumentId
                WHERE prior.State = 2 AND counted.State = 3 AND (
                    ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Balance:', counted.WarehouseId, ':', line.ProductId), 'Transaction'), 'NoLock') <> 'Exclusive'
                    OR line.SnapshotLedgerId IS NULL
                    OR EXISTS (
                        SELECT 1 FROM dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK,
                            FORCESEEK (IX_InventoryLedger_StockKey (WarehouseId, ProductId)))
                        WHERE movement.WarehouseId = counted.WarehouseId AND movement.ProductId = line.ProductId
                            AND movement.Id > line.SnapshotLedgerId
                            AND (posting.OperationId IS NULL OR movement.OperationId <> posting.OperationId)
                    )
                )
            ) THROW 51805, 'Posting a stock count requires locked keys and an unchanged movement position.', 1;
        END;
        """);

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve stock count history.");
}
