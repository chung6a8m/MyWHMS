using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1700)]
public sealed class DefaultDB_20261207_1700_InventoryCountVariance : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_CountVariance CHECK (
                DocumentType <> 'StockCountVariance'
                OR (DependsOnDocumentId IS NULL AND NegativeAdjustmentReason IS NULL AND UsesAcquisitionAmounts = 0));

            CREATE TABLE dbo.InventoryDocumentCountVariance (
                DocumentId bigint NOT NULL,
                LineId bigint NOT NULL,
                QuantityDelta decimal(19,6) NOT NULL,
                AcquisitionAmount decimal(28,6) NULL,
                CONSTRAINT PK_InventoryDocumentCountVariance PRIMARY KEY (DocumentId, LineId),
                CONSTRAINT FK_InventoryDocumentCountVariance_Line FOREIGN KEY (DocumentId, LineId)
                    REFERENCES dbo.InventoryDocumentLine(DocumentId, LineId),
                CONSTRAINT CK_InventoryDocumentCountVariance_Direction CHECK (
                    (QuantityDelta > 0 AND AcquisitionAmount IS NOT NULL AND AcquisitionAmount >= 0)
                    OR (QuantityDelta < 0 AND AcquisitionAmount IS NULL))
            );
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocumentCountVariance_Facts ON dbo.InventoryDocumentCountVariance
            AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS variance
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON document.Id = variance.DocumentId
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId, LineId)))
                        ON line.DocumentId = variance.DocumentId AND line.LineId = variance.LineId
                    WHERE document.DocumentType <> 'StockCountVariance' OR document.State <> 1
                        OR ABS(variance.QuantityDelta) <> line.Quantity
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', document.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                ) THROW 51700, 'Signed variance facts are immutable and require a matching stock count draft line.', 1;
            END;
            """);

        Execute.Sql("""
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
                            OR (document.DocumentType <> 'TransferIn' AND EXISTS (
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

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocument_CountVariance ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType = 'StockCountVariance')
                    AND NOT EXISTS (SELECT 1 FROM deleted WHERE DocumentType = 'StockCountVariance') RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document JOIN deleted AS prior ON prior.Id = document.Id
                    WHERE (document.DocumentType = 'StockCountVariance' OR prior.DocumentType = 'StockCountVariance')
                        AND (document.DocumentType <> prior.DocumentType
                            OR document.State NOT IN (2, 3, 5)
                            OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', document.Id), 'Transaction'), 'NoLock') <> 'Exclusive')
                ) THROW 51701, 'A stock count variance requires its managed inventory lifecycle.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 2 AND DocumentType = 'StockCountVariance')
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        LEFT JOIN dbo.InventoryDocumentCountVariance AS variance
                            WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentCountVariance (DocumentId, LineId)))
                            ON variance.DocumentId = document.Id AND variance.LineId = line.LineId
                        WHERE document.State = 2 AND document.DocumentType = 'StockCountVariance'
                            AND (variance.LineId IS NULL OR line.AcquisitionUnitCost IS NOT NULL OR line.ReservationOrderId IS NOT NULL
                                OR line.OriginalLedgerId IS NOT NULL OR line.SnapshotBaseUnitMeasureId IS NULL
                                OR line.SnapshotBaseUnitMeasureId <> line.UnitMeasureId OR line.SnapshotFactor <> 1
                                OR line.SnapshotBaseQuantity <> ABS(variance.QuantityDelta) OR line.Quantity <> ABS(variance.QuantityDelta))
                    ) OR EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        WHERE document.State = 2 AND document.DocumentType = 'StockCountVariance'
                        GROUP BY document.Id, line.WarehouseId, line.ProductId HAVING COUNT_BIG(*) > 1
                    ) THROW 51701, 'Confirmation requires one signed variance in base units per stock key.', 1;
                END;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3 AND DocumentType = 'StockCountVariance')
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        JOIN dbo.InventoryDocumentCountVariance AS variance
                            WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentCountVariance (DocumentId, LineId)))
                            ON variance.DocumentId = document.Id AND variance.LineId = line.LineId
                        LEFT JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId, LineId)))
                            ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
                        CROSS APPLY (VALUES (
                            CONVERT(decimal(28,0), variance.AcquisitionAmount * 1000000) * 1000000,
                            CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000),
                            CONVERT(decimal(19,0), movement.UnitCost * 1000000)
                        )) AS scaled(Numerator, Quantity, Cost)
                        CROSS APPLY (VALUES (
                            ABS(scaled.Numerator - scaled.Quantity * scaled.Cost), scaled.Quantity / 2
                        )) AS rounding(Distance, Midpoint)
                        WHERE document.State = 3 AND document.DocumentType = 'StockCountVariance' AND (
                            movement.Id IS NULL OR movement.WarehouseId <> line.WarehouseId OR movement.ProductId <> line.ProductId
                            OR movement.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId OR movement.QuantityDelta <> variance.QuantityDelta
                            OR movement.AcquisitionUnitCost IS NOT NULL OR movement.ReservationOrderId IS NOT NULL
                            OR movement.OriginalLedgerId IS NOT NULL OR movement.ReversesLedgerId IS NOT NULL
                            OR movement.ValueDelta IS NULL OR movement.UnitCost IS NULL
                            OR (variance.QuantityDelta > 0 AND (movement.ValueDelta <> variance.AcquisitionAmount
                                OR rounding.Distance > rounding.Midpoint
                                OR (rounding.Distance = rounding.Midpoint AND scaled.Cost % 2 <> 0)))
                            OR NOT EXISTS (
                                SELECT 1 FROM dbo.InventoryBalance AS stock WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryBalance (WarehouseId, ProductId)))
                                WHERE stock.WarehouseId = line.WarehouseId AND stock.ProductId = line.ProductId
                                    AND stock.OnHandQuantity >= stock.ReservedQuantity
                            )
                            OR EXISTS (SELECT 1 FROM dbo.InventoryDeficit WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDeficit (IssueLedgerId)))
                                WHERE IssueLedgerId = movement.Id)
                            OR EXISTS (SELECT 1 FROM dbo.InventoryValueAdjustment
                                WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryValueAdjustment (ReceiptLedgerId)))
                                WHERE ReceiptLedgerId = movement.Id)
                        )
                    ) THROW 51702, 'Posting requires exact valued count movements without deficit or reservation consumption.', 1;
                END;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryOperation_ManagedCountVariance ON dbo.InventoryOperation AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType = 'StockCountVariance') RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS operation
                    WHERE operation.DocumentType = 'StockCountVariance' AND (operation.SourceNamespace <> 1 OR NOT EXISTS (
                        SELECT 1 FROM dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        WHERE document.Id = operation.DocumentId AND document.State = 2 AND document.DocumentType = operation.DocumentType
                            AND ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:Lifecycle:', document.Id), 'Transaction'), 'NoLock') = 'Exclusive'
                    ))
                ) THROW 51703, 'A new count variance operation requires a confirmed managed document.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve stock count variance history.");
}
