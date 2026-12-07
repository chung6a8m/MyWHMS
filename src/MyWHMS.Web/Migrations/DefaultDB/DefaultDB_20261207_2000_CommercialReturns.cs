using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_2000)]
public sealed class DefaultDB_20261207_2000_CommercialReturns : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.CommercialReturn (
                DocumentId bigint NOT NULL CONSTRAINT PK_CommercialReturn PRIMARY KEY
                    CONSTRAINT FK_CommercialReturn_Document REFERENCES dbo.InventoryDocument(Id),
                WarehouseId int NOT NULL CONSTRAINT FK_CommercialReturn_Warehouse REFERENCES dbo.Warehouse(Id),
                Number nvarchar(100) NOT NULL CONSTRAINT AK_CommercialReturn_Number UNIQUE,
                CONSTRAINT CK_CommercialReturn_Number CHECK (DATALENGTH(Number) > 0
                    AND DATALENGTH(Number) = DATALENGTH(LTRIM(RTRIM(Number))))
            );
            CREATE INDEX IX_CommercialReturn_Warehouse ON dbo.CommercialReturn(WarehouseId, DocumentId);

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue) VALUES ('CommercialReturn', 'RET', 0);
            """);

        Execute.Sql("""
            CREATE VIEW dbo.CommercialReturnValidLine AS
            SELECT line.DocumentId, line.LineId
            FROM dbo.CommercialReturn AS metadata
            JOIN dbo.InventoryDocument AS returned ON returned.Id = metadata.DocumentId
            JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = returned.Id
            JOIN dbo.InventoryDocument AS original ON original.Id = returned.DependsOnDocumentId
            JOIN dbo.InventoryLedger AS movement ON movement.Id = line.OriginalLedgerId AND movement.OperationId = original.PostedOperationId
            JOIN dbo.InventoryDocumentLine AS originLine ON originLine.DocumentId = original.Id AND originLine.LineId = movement.LineId
            LEFT JOIN dbo.PurchaseReceipt AS receipt ON receipt.DocumentId = original.Id
            LEFT JOIN dbo.PurchaseOrder AS purchase ON purchase.Id = receipt.PurchaseOrderId
            LEFT JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = original.Id
            LEFT JOIN dbo.SalesOrder AS sale ON sale.Id = delivery.SalesOrderId
            WHERE ((returned.DocumentType = 'PurchaseReturn' AND original.DocumentType = 'GoodsReceive'
                        AND purchase.WarehouseId = metadata.WarehouseId AND movement.QuantityDelta > 0 AND movement.ValueDelta >= 0)
                    OR (returned.DocumentType = 'SalesReturn' AND original.DocumentType = 'Delivery'
                        AND sale.WarehouseId = metadata.WarehouseId AND movement.QuantityDelta < 0 AND movement.ValueDelta <= 0))
                AND movement.OriginalLedgerId IS NULL AND movement.ReversesLedgerId IS NULL AND movement.UnitCost IS NOT NULL
                AND line.WarehouseId = metadata.WarehouseId AND line.WarehouseId = originLine.WarehouseId
                AND line.WarehouseId = movement.WarehouseId AND line.ProductId = originLine.ProductId AND line.ProductId = movement.ProductId
                AND line.AcquisitionUnitCost IS NULL AND line.ReservationOrderId IS NULL AND line.ReservationLineId IS NULL
                AND originLine.SnapshotBaseUnitMeasureId = movement.BaseUnitMeasureId
                AND line.UnitMeasureId IN (originLine.UnitMeasureId, originLine.SnapshotBaseUnitMeasureId)
                AND (line.SnapshotBaseQuantity IS NULL OR (
                    line.SnapshotBaseUnitMeasureId = originLine.SnapshotBaseUnitMeasureId
                    AND line.SnapshotFactor = CASE WHEN line.UnitMeasureId = originLine.SnapshotBaseUnitMeasureId THEN 1 ELSE originLine.SnapshotFactor END
                    AND CONVERT(decimal(19,0), line.Quantity * 1000000) * CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                        = CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000));
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_CommercialReturn_Binding ON dbo.CommercialReturn AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS metadata
                    JOIN dbo.InventoryDocument AS returned WITH (READCOMMITTEDLOCK) ON returned.Id = metadata.DocumentId
                    LEFT JOIN dbo.InventoryDocument AS original WITH (READCOMMITTEDLOCK) ON original.Id = returned.DependsOnDocumentId
                    WHERE returned.State <> 1 OR returned.Revision <> 1 OR returned.UsesAcquisitionAmounts <> 0
                        OR returned.NegativeAdjustmentReason IS NOT NULL
                        OR original.Id IS NULL OR original.State <> 3
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', original.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = returned.Id)
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryDocumentLine AS line
                            LEFT JOIN dbo.CommercialReturnValidLine AS valid
                                ON valid.DocumentId = line.DocumentId AND valid.LineId = line.LineId
                            WHERE line.DocumentId = returned.Id AND (valid.LineId IS NULL OR line.SnapshotBaseQuantity IS NOT NULL))
                        OR EXISTS (
                            SELECT OriginalLedgerId FROM dbo.InventoryDocumentLine WHERE DocumentId = returned.Id
                            GROUP BY OriginalLedgerId HAVING COUNT(*) > 1)
                ) THROW 51820, 'A commercial return must immutably bind a new draft to distinct posted source lines.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_CommercialReturn_Line ON dbo.InventoryDocumentLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM (SELECT DocumentId FROM inserted UNION SELECT DocumentId FROM deleted) AS changed
                    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = changed.DocumentId
                    JOIN dbo.InventoryDocument AS returned WITH (READCOMMITTEDLOCK) ON returned.Id = metadata.DocumentId
                    WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', returned.DependsOnDocumentId), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', returned.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                ) OR EXISTS (
                    SELECT 1 FROM inserted AS line
                    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = line.DocumentId
                    LEFT JOIN dbo.CommercialReturnValidLine AS valid ON valid.DocumentId = line.DocumentId AND valid.LineId = line.LineId
                    WHERE valid.LineId IS NULL OR EXISTS (
                        SELECT 1 FROM dbo.InventoryDocumentLine AS other
                        WHERE other.DocumentId = line.DocumentId AND other.OriginalLedgerId = line.OriginalLedgerId AND other.LineId <> line.LineId)
                ) THROW 51821, 'Commercial return lines require locked documents, distinct source lines and exact source unit facts.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_CommercialReturn_Document ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM inserted AS returned
                    JOIN deleted AS prior ON prior.Id = returned.Id
                    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = returned.Id
                    WHERE returned.DocumentType <> prior.DocumentType
                        OR returned.DependsOnDocumentId IS NULL OR returned.DependsOnDocumentId <> prior.DependsOnDocumentId
                        OR returned.UsesAcquisitionAmounts <> 0 OR returned.NegativeAdjustmentReason IS NOT NULL
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', returned.DependsOnDocumentId), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', returned.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR (returned.State = 2 AND (
                            NOT EXISTS (
                                SELECT 1 FROM dbo.InventoryDocument AS original WITH (READCOMMITTEDLOCK)
                                WHERE original.Id = returned.DependsOnDocumentId AND original.State = 3
                                    AND original.ConfirmedCurrency = returned.ConfirmedCurrency)
                            OR EXISTS (
                                SELECT 1 FROM dbo.InventoryDocumentLine AS line
                                LEFT JOIN dbo.CommercialReturnValidLine AS valid
                                    ON valid.DocumentId = line.DocumentId AND valid.LineId = line.LineId
                                WHERE line.DocumentId = returned.Id AND (valid.LineId IS NULL OR line.SnapshotBaseQuantity IS NULL))))
                ) THROW 51822, 'A commercial return must keep its source and confirm exact frozen source units.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS original
                    JOIN dbo.InventoryDocument AS returned WITH (READCOMMITTEDLOCK) ON returned.DependsOnDocumentId = original.Id
                    JOIN dbo.CommercialReturn AS metadata ON metadata.DocumentId = returned.Id
                    WHERE original.State = 5 AND original.DocumentType IN ('GoodsReceive', 'Delivery') AND returned.State IN (1, 2, 3)
                ) THROW 51823, 'Cancel pending returns and reverse posted returns before reversing their source.', 1;
            END;
            """);

        AllowSourceFrozenUnitSnapshots();
    }

    // Commercial returns validate snapshots against the original movement in their own guard.
    // Other inventory documents retain their existing lifecycle and snapshot rules.
    private void AllowSourceFrozenUnitSnapshots() => Execute.Sql("""
            ALTER TRIGGER dbo.TR_InventoryDocument_Lifecycle ON dbo.InventoryDocument AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                -- Draft creation has no existing facts or operation bindings to read.
                IF NOT EXISTS (SELECT 1 FROM deleted)
                BEGIN
                    IF EXISTS (SELECT 1 FROM inserted WHERE State <> 1 OR Revision <> 1)
                        THROW 51070, 'Inventory documents must start as Draft at revision one.', 1;
                    RETURN;
                END;

                IF EXISTS (
                    SELECT 1 FROM deleted AS beforeDoc LEFT JOIN inserted AS afterDoc ON afterDoc.Id = beforeDoc.Id
                    WHERE afterDoc.Id IS NULL
                ) OR EXISTS (
                    SELECT 1 FROM inserted AS afterDoc LEFT JOIN deleted AS beforeDoc ON beforeDoc.Id = afterDoc.Id
                    WHERE (beforeDoc.Id IS NULL AND (afterDoc.State <> 1 OR afterDoc.Revision <> 1))
                       OR (beforeDoc.Id IS NOT NULL AND (
                            afterDoc.Revision - beforeDoc.Revision <> 1
                            OR NOT (
                                (beforeDoc.State = 1 AND afterDoc.State IN (1, 2, 4))
                                OR (beforeDoc.State = 2 AND afterDoc.State IN (3, 4))
                                OR (beforeDoc.State = 3 AND afterDoc.State = 5)
                            )
                            OR (afterDoc.State <> 1 AND EXISTS (
                                SELECT afterDoc.DocumentType, afterDoc.DocumentDate, afterDoc.DependsOnDocumentId,
                                    CONVERT(varbinary(500), afterDoc.NegativeAdjustmentReason)
                                EXCEPT
                                SELECT beforeDoc.DocumentType, beforeDoc.DocumentDate, beforeDoc.DependsOnDocumentId,
                                    CONVERT(varbinary(500), beforeDoc.NegativeAdjustmentReason)
                            ))
                            OR (beforeDoc.State = 1 AND afterDoc.State = 4 AND afterDoc.ConfirmedCurrency IS NOT NULL)
                            OR (beforeDoc.State IN (2, 3) AND afterDoc.ConfirmedCurrency <> beforeDoc.ConfirmedCurrency)
                            OR (beforeDoc.State = 2 AND afterDoc.ConfirmedCurrency IS NULL)
                            OR (beforeDoc.State = 3 AND afterDoc.PostedOperationId <> beforeDoc.PostedOperationId)
                       ))
                ) THROW 51070, 'Invalid inventory document lifecycle or mutation of historical facts.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 2)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        WHERE document.State = 2 AND (
                            NOT EXISTS (
                                SELECT 1 FROM dbo.CompanySettings WITH (READCOMMITTEDLOCK)
                                WHERE Id = 1 AND BaseCurrency = document.ConfirmedCurrency
                            )
                            OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = document.Id)
                            OR (document.DocumentType <> 'TransferIn'
                                AND NOT EXISTS (SELECT 1 FROM dbo.CommercialReturn WHERE DocumentId = document.Id)
                                AND EXISTS (
                                SELECT 1 FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK)
                                JOIN dbo.Product AS product ON product.Id = line.ProductId
                                LEFT JOIN dbo.ProductUnitConversion AS conversion
                                    ON conversion.ProductId = line.ProductId AND conversion.UnitMeasureId = line.UnitMeasureId
                                WHERE line.DocumentId = document.Id AND (
                                    line.SnapshotBaseUnitMeasureId IS NULL OR line.SnapshotBaseUnitMeasureId <> product.BaseUnitMeasureId
                                    OR (line.UnitMeasureId = product.BaseUnitMeasureId AND line.SnapshotFactor <> 1)
                                    OR (line.UnitMeasureId <> product.BaseUnitMeasureId AND
                                        (conversion.Factor IS NULL OR line.SnapshotFactor <> conversion.Factor))
                                    OR CONVERT(decimal(19,0), line.Quantity * 1000000) *
                                        CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                                        <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
                                )
                            ))
                        )
                    ) THROW 51071, 'Inventory document confirmation requires complete and exact base unit snapshots.', 1;
                END;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryOperation AS operation ON operation.OperationId = document.PostedOperationId
                        WHERE document.State = 3 AND (
                            operation.SourceNamespace <> 1 OR operation.DocumentId <> document.Id
                            OR operation.DocumentType <> document.DocumentType OR operation.DocumentDate IS NULL
                            OR operation.DocumentDate <> document.DocumentDate OR operation.BaseCurrency <> document.ConfirmedCurrency
                            OR operation.ReversesOperationId IS NOT NULL
                            OR EXISTS (
                                SELECT CONVERT(varbinary(500), operation.NegativeAdjustmentReason)
                                EXCEPT SELECT CONVERT(varbinary(500), document.NegativeAdjustmentReason)
                            )
                            OR (document.DependsOnDocumentId IS NOT NULL AND NOT EXISTS (
                                SELECT 1 FROM dbo.InventoryDocument AS parent WITH (READCOMMITTEDLOCK)
                                WHERE parent.Id = document.DependsOnDocumentId AND parent.State = 3
                            ))
                            -- Count variance movements are checked against the signed companion facts.
                            OR (document.DocumentType <> 'StockCountVariance' AND EXISTS (
                                SELECT LineId, WarehouseId, ProductId, SnapshotBaseUnitMeasureId,
                                    CASE WHEN document.DocumentType IN ('GoodsReceive', 'SalesReturn', 'TransferIn', 'PositiveAdjustment') THEN SnapshotBaseQuantity
                                        ELSE -SnapshotBaseQuantity END,
                                    AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                                FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id
                                EXCEPT
                                SELECT LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
                                    AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                                FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = operation.OperationId
                            ))
                            OR (SELECT COUNT_BIG(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id)
                                <> (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = operation.OperationId)
                        )
                    ) THROW 51072, 'Inventory document posting must bind its own matching operation and movements.', 1;
                END;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 5)
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId = document.ReversalOperationId
                        WHERE document.State = 5 AND (
                            reversal.SourceNamespace <> 1 OR reversal.DocumentType <> 'InventoryReversal' OR reversal.DocumentId <> document.Id
                            OR reversal.ReversesOperationId IS NULL OR reversal.ReversesOperationId <> document.PostedOperationId
                            OR reversal.BaseCurrency <> document.ConfirmedCurrency
                            OR EXISTS (
                                SELECT 1 FROM dbo.InventoryDocument AS child WITH (READCOMMITTEDLOCK)
                                WHERE child.DependsOnDocumentId = document.Id
                                    AND (child.State = 3 OR (child.DocumentType = 'TransferIn' AND child.State <= 2))
                            )
                            OR EXISTS (
                                SELECT Id, LineId, WarehouseId, ProductId, BaseUnitMeasureId, -QuantityDelta,
                                    -ValueDelta, UnitCost, ReservationOrderId, ReservationLineId
                                FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = document.PostedOperationId
                                EXCEPT
                                SELECT ReversesLedgerId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
                                    ValueDelta, UnitCost, ReservationOrderId, ReservationLineId
                                FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = reversal.OperationId
                            )
                            OR (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = document.PostedOperationId)
                                <> (SELECT COUNT_BIG(*) FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = reversal.OperationId)
                        )
                    ) THROW 51073, 'Inventory document reversal must bind complete exact compensation after its dependents.', 1;
                END;
            END;
            """);

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve commercial return history.");
}
