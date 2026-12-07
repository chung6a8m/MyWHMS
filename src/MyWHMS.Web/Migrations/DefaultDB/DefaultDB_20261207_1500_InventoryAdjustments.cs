using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1500)]
public sealed class DefaultDB_20261207_1500_InventoryAdjustments : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_AdjustmentFacts CHECK (
                DocumentType NOT IN ('PositiveAdjustment', 'Scrapping')
                OR (DependsOnDocumentId IS NULL AND NegativeAdjustmentReason IS NULL AND UsesAcquisitionAmounts = 0));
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
                            OR EXISTS (
                                SELECT LineId, WarehouseId, ProductId, SnapshotBaseUnitMeasureId,
                                    CASE WHEN document.DocumentType IN ('GoodsReceive', 'SalesReturn', 'TransferIn', 'PositiveAdjustment') THEN SnapshotBaseQuantity
                                        ELSE -SnapshotBaseQuantity END,
                                    AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                                FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id
                                EXCEPT
                                SELECT LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
                                    AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                                FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK) WHERE OperationId = operation.OperationId
                            )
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
            CREATE TRIGGER dbo.TR_InventoryDocument_AdjustmentFacts ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType IN ('PositiveAdjustment', 'Scrapping'))
                    AND NOT EXISTS (SELECT 1 FROM deleted WHERE DocumentType IN ('PositiveAdjustment', 'Scrapping')) RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document JOIN deleted AS previous ON previous.Id = document.Id
                    WHERE document.DocumentType <> previous.DocumentType
                        AND (document.DocumentType IN ('PositiveAdjustment', 'Scrapping')
                            OR previous.DocumentType IN ('PositiveAdjustment', 'Scrapping'))
                ) THROW 51085, 'A positive adjustment or scrapping document cannot change its document type.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                        ON line.DocumentId = document.Id
                    WHERE document.State = 2 AND document.DocumentType IN ('PositiveAdjustment', 'Scrapping') AND (
                        line.ReservationOrderId IS NOT NULL OR line.OriginalLedgerId IS NOT NULL
                        OR (document.DocumentType = 'PositiveAdjustment' AND (line.AcquisitionUnitCost IS NULL OR line.AcquisitionUnitCost < 0))
                        OR (document.DocumentType = 'Scrapping' AND line.AcquisitionUnitCost IS NOT NULL)
                    )
                ) THROW 51085, 'Adjustment or scrap lines require the corresponding unlinked acquisition facts.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    WHERE document.State = 2 AND document.DocumentType = 'Scrapping' AND (
                        SELECT COUNT(DISTINCT WarehouseId)
                        FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                        WHERE DocumentId = document.Id
                    ) <> 1
                ) THROW 51085, 'Scrapping requires stock from one warehouse.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3 AND DocumentType = 'PositiveAdjustment')
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                            ON line.DocumentId = document.Id
                        JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId, LineId)))
                            ON movement.OperationId = document.PostedOperationId AND movement.LineId = line.LineId
                        -- Multiply integer micro-units exactly, then compare the stored amount to the half-micro-unit boundary.
                        CROSS APPLY (VALUES (
                            CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000),
                            CONVERT(decimal(19,0), line.AcquisitionUnitCost * 1000000),
                            CONVERT(decimal(28,0), movement.ValueDelta * 1000000)
                        )) AS scaled(Quantity, Price, Amount)
                        CROSS APPLY (VALUES (ABS(scaled.Quantity * scaled.Price - scaled.Amount * 1000000))) AS rounding(Distance)
                        WHERE document.State = 3 AND document.DocumentType = 'PositiveAdjustment' AND (
                            line.AcquisitionUnitCost IS NULL OR movement.UnitCost IS NULL OR movement.ValueDelta IS NULL
                            OR movement.UnitCost <> line.AcquisitionUnitCost OR rounding.Distance > 500000
                            OR (rounding.Distance = 500000 AND scaled.Amount % 2 <> 0)
                        )
                    ) THROW 51085, 'A positive adjustment must retain its frozen price and exactly rounded acquisition amount.', 1;
                END;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3 AND DocumentType = 'Scrapping')
                BEGIN
                    IF EXISTS (
                        SELECT 1 FROM inserted AS document
                        JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId)))
                            ON movement.OperationId = document.PostedOperationId
                        WHERE document.State = 3 AND document.DocumentType = 'Scrapping' AND (
                            movement.ValueDelta IS NULL OR movement.UnitCost IS NULL OR NOT EXISTS (
                                SELECT 1 FROM dbo.InventoryBalance AS stock WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryBalance (WarehouseId, ProductId)))
                                WHERE stock.WarehouseId = movement.WarehouseId AND stock.ProductId = movement.ProductId
                                    AND stock.OnHandQuantity >= stock.ReservedQuantity
                            )
                        )
                    ) THROW 51085, 'Scrapping requires valued outflow within the available stock.', 1;
                END;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryOperation_ManagedAdjustment ON dbo.InventoryOperation AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType IN ('PositiveAdjustment', 'Scrapping')) RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS operation
                    WHERE operation.DocumentType IN ('PositiveAdjustment', 'Scrapping') AND (operation.SourceNamespace <> 1 OR NOT EXISTS (
                        SELECT 1 FROM dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        WHERE document.Id = operation.DocumentId AND document.State = 2 AND document.DocumentType = operation.DocumentType
                    ))
                ) THROW 51086, 'A new positive adjustment or scrapping operation requires a confirmed managed document.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDeficit_Scrapping ON dbo.InventoryDeficit AFTER INSERT, UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM inserted AS deficit
                    JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryLedger (Id)))
                        ON movement.Id = deficit.IssueLedgerId
                    JOIN dbo.InventoryOperation AS operation WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryOperation (OperationId)))
                        ON operation.OperationId = movement.OperationId
                    WHERE operation.DocumentType = 'Scrapping' AND operation.SourceNamespace = 1
                ) THROW 51086, 'Scrapping cannot create or deepen a deficit.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory adjustments.");
}
