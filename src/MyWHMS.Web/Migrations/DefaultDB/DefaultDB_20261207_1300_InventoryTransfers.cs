using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1300)]
public sealed class DefaultDB_20261207_1300_InventoryTransfers : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryDocument DROP CONSTRAINT CK_InventoryDocument_AmountType;
            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_AmountType CHECK (
                (UsesAcquisitionAmounts = 0 AND DocumentType <> 'TransferIn')
                OR (UsesAcquisitionAmounts = 1 AND DocumentType = 'GoodsReceive' AND DependsOnDocumentId IS NULL
                    AND NegativeAdjustmentReason IS NULL)
                OR (UsesAcquisitionAmounts = 1 AND DocumentType = 'TransferIn' AND DependsOnDocumentId IS NOT NULL
                    AND NegativeAdjustmentReason IS NULL));

            ALTER TABLE dbo.InventoryDocument ADD CONSTRAINT CK_InventoryDocument_TransferDispatch CHECK (
                DocumentType <> 'TransferOut' OR (DependsOnDocumentId IS NULL AND NegativeAdjustmentReason IS NULL));

            CREATE UNIQUE INDEX UX_InventoryDocument_EffectiveTransferReceipt ON dbo.InventoryDocument(DependsOnDocumentId)
                WHERE DocumentType = 'TransferIn' AND State <= 3;
            """);

        // Convert the amount to integer micro-units before multiplying for the rounded cost comparison.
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
                            CONVERT(decimal(28,0), acquisition.Amount * 1000000) * 1000000,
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
                                    CASE WHEN document.DocumentType IN ('GoodsReceive', 'SalesReturn', 'TransferIn') THEN SnapshotBaseQuantity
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
            CREATE TRIGGER dbo.TR_InventoryDocument_TransferFacts ON dbo.InventoryDocument AFTER INSERT, UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType IN ('TransferOut', 'TransferIn'))
                    AND NOT EXISTS (SELECT 1 FROM deleted WHERE DocumentType IN ('TransferOut', 'TransferIn'))
                    RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document JOIN deleted AS beforeDoc ON beforeDoc.Id = document.Id
                    WHERE document.DocumentType <> beforeDoc.DocumentType
                        AND (document.DocumentType IN ('TransferOut', 'TransferIn') OR beforeDoc.DocumentType IN ('TransferOut', 'TransferIn'))
                ) THROW 51082, 'A transfer leg cannot change its document type.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS dispatch
                    WHERE dispatch.DocumentType = 'TransferOut' AND dispatch.State = 2 AND (
                        (SELECT COUNT(DISTINCT WarehouseId) FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK)
                            WHERE DocumentId = dispatch.Id) <> 1
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = dispatch.Id
                                AND (AcquisitionUnitCost IS NOT NULL OR ReservationOrderId IS NOT NULL OR OriginalLedgerId IS NOT NULL)
                        )
                    )
                ) THROW 51082, 'A transfer dispatch requires unlinked outbound lines from one warehouse.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS dispatch
                    JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK) ON movement.OperationId = dispatch.PostedOperationId
                    WHERE dispatch.DocumentType = 'TransferOut' AND dispatch.State = 3
                        AND (movement.ValueDelta IS NULL OR movement.QuantityDelta >= 0)
                ) THROW 51082, 'A transfer dispatch requires valued outbound movements.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS receipt
                    LEFT JOIN dbo.InventoryDocument AS dispatch WITH (READCOMMITTEDLOCK) ON dispatch.Id = receipt.DependsOnDocumentId
                    WHERE receipt.DocumentType = 'TransferIn' AND receipt.State <= 3 AND (
                        dispatch.Id IS NULL OR dispatch.DocumentType <> 'TransferOut' OR dispatch.State <> 3
                        OR (receipt.State IN (2, 3) AND receipt.ConfirmedCurrency <> dispatch.ConfirmedCurrency)
                    )
                ) THROW 51083, 'A transfer receipt requires a posted dispatch with the same confirmed currency.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS receipt
                    WHERE receipt.DocumentType = 'TransferIn' AND receipt.State = 2 AND (
                        (SELECT COUNT(DISTINCT WarehouseId) FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK)
                            WHERE DocumentId = receipt.Id) <> 1
                        OR (SELECT COUNT_BIG(*) FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = receipt.Id)
                            <> (SELECT COUNT_BIG(*) FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = receipt.DependsOnDocumentId)
                        OR EXISTS (
                            SELECT LineId, ProductId, UnitMeasureId, Quantity, SnapshotBaseUnitMeasureId, SnapshotFactor,
                                SnapshotBaseQuantity, AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                            FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = receipt.Id
                            EXCEPT
                            SELECT LineId, ProductId, UnitMeasureId, Quantity, SnapshotBaseUnitMeasureId, SnapshotFactor,
                                SnapshotBaseQuantity, AcquisitionUnitCost, ReservationOrderId, ReservationLineId, OriginalLedgerId
                            FROM dbo.InventoryDocumentLine WITH (READCOMMITTEDLOCK) WHERE DocumentId = receipt.DependsOnDocumentId
                        )
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryDocumentLine AS receiptLine WITH (READCOMMITTEDLOCK)
                            JOIN dbo.InventoryDocumentLine AS dispatchLine WITH (READCOMMITTEDLOCK)
                                ON dispatchLine.DocumentId = receipt.DependsOnDocumentId AND dispatchLine.WarehouseId = receiptLine.WarehouseId
                            WHERE receiptLine.DocumentId = receipt.Id
                        )
                    )
                ) THROW 51083, 'A transfer receipt must copy every dispatch line and its snapshot into a different warehouse.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS receipt
                    JOIN dbo.InventoryDocument AS dispatch WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON dispatch.Id = receipt.DependsOnDocumentId
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                        ON line.DocumentId = receipt.Id
                    LEFT JOIN dbo.InventoryLedger AS original WITH (READCOMMITTEDLOCK, FORCESEEK (AK_InventoryLedger_OperationLine (OperationId, LineId)))
                        ON original.OperationId = dispatch.PostedOperationId AND original.LineId = line.LineId
                    LEFT JOIN dbo.InventoryDocumentReceiptAmount AS acquisition WITH (READCOMMITTEDLOCK,
                        FORCESEEK (PK_InventoryDocumentReceiptAmount (DocumentId, LineId)))
                        ON acquisition.DocumentId = receipt.Id AND acquisition.LineId = line.LineId
                    WHERE receipt.DocumentType = 'TransferIn' AND receipt.State = 3
                        AND (original.ValueDelta IS NULL OR acquisition.Amount IS NULL OR acquisition.Amount <> -original.ValueDelta)
                ) THROW 51083, 'A transfer receipt must acquire each line at its exact dispatch value.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryOperation_ManagedTransfer ON dbo.InventoryOperation AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS operation
                    WHERE operation.DocumentType IN ('TransferOut', 'TransferIn') AND (operation.SourceNamespace <> 1 OR NOT EXISTS (
                        SELECT 1 FROM dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK)
                        WHERE document.Id = operation.DocumentId AND document.State = 2 AND document.DocumentType = operation.DocumentType
                    ))
                ) THROW 51084, 'A new transfer movement requires a confirmed managed transfer document.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryDeficit_TransferDispatch ON dbo.InventoryDeficit AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS deficit
                    JOIN dbo.InventoryLedger AS movement ON movement.Id = deficit.IssueLedgerId
                    JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
                    WHERE operation.DocumentType = 'TransferOut' AND operation.SourceNamespace = 1
                ) THROW 51084, 'A transfer dispatch cannot create a deficit.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryValueAdjustment_TransferReceipt ON dbo.InventoryValueAdjustment AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS adjustment
                    JOIN dbo.InventoryLedger AS movement ON movement.Id = adjustment.ReceiptLedgerId
                    JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
                    WHERE operation.DocumentType = 'TransferIn' AND operation.SourceNamespace = 1
                ) THROW 51084, 'A transfer receipt cannot settle a deficit.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory transfer history.");
}
