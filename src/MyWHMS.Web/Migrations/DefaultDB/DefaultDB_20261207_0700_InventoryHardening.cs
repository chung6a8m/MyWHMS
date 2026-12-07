using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0700)]
public sealed class DefaultDB_20261207_0700_InventoryHardening : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryOperation ADD SourceNamespace tinyint NOT NULL
                CONSTRAINT DF_InventoryOperation_SourceNamespace DEFAULT 0;
            """);

        Execute.Sql("""
            ALTER TABLE dbo.InventoryOperation DROP CONSTRAINT AK_InventoryOperation_Document;
            ALTER TABLE dbo.InventoryOperation ADD
                CONSTRAINT AK_InventoryOperation_Source UNIQUE (SourceNamespace, DocumentType, DocumentId),
                CONSTRAINT CK_InventoryOperation_SourceNamespace CHECK (SourceNamespace IN (0, 1));

            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_LifecycleRevision CHECK (
                Revision >= CASE WHEN State = 5 THEN 4 WHEN State = 3 THEN 3
                    WHEN State = 4 AND ConfirmedCurrency IS NOT NULL THEN 3 WHEN State IN (2, 4) THEN 2 ELSE 1 END);
            """);

        Execute.Sql("""
            ALTER TRIGGER dbo.TR_InventoryDocumentLine_Frozen ON dbo.InventoryDocumentLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM (SELECT DocumentId FROM inserted UNION SELECT DocumentId FROM deleted) AS changed
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON document.Id = changed.DocumentId
                    WHERE document.State <> 1
                ) THROW 51061, 'Inventory document lines are frozen after confirmation or cancellation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDocument_Lifecycle ON dbo.InventoryDocument AFTER INSERT, UPDATE, DELETE AS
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
                            OR EXISTS (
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
                            )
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
                                    CASE WHEN document.DocumentType IN ('GoodsReceive', 'SalesReturn') THEN SnapshotBaseQuantity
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
                                WHERE child.DependsOnDocumentId = document.Id AND child.State = 3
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
            CREATE TRIGGER dbo.TR_InventoryLedger_BoundDocument ON dbo.InventoryLedger AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS line
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.PostedOperationId = line.OperationId
                ) OR EXISTS (
                    SELECT 1 FROM inserted AS line
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.ReversalOperationId = line.OperationId
                ) THROW 51077, 'Inventory movements are sealed once the operation is bound to a document.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory history.");
}
