using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1000)]
public sealed class DefaultDB_20261207_1000_Purchasing : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.PurchaseOrder (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_PurchaseOrder PRIMARY KEY,
                Number varchar(32) NOT NULL CONSTRAINT AK_PurchaseOrder_Number UNIQUE,
                WarehouseId int NOT NULL CONSTRAINT FK_PurchaseOrder_Warehouse REFERENCES dbo.Warehouse(Id),
                VendorId int NOT NULL CONSTRAINT FK_PurchaseOrder_Vendor REFERENCES dbo.Vendor(Id),
                OrderDate date NOT NULL,
                TaxId int NULL CONSTRAINT FK_PurchaseOrder_Tax REFERENCES dbo.Tax(Id),
                State tinyint NOT NULL,
                Revision bigint NOT NULL,
                ConfirmedCurrency char(3) NULL,
                TaxRate decimal(9,6) NULL,
                Subtotal decimal(28,6) NULL,
                TaxAmount decimal(28,6) NULL,
                Total decimal(28,6) NULL,
                CONSTRAINT CK_PurchaseOrder_Revision CHECK (Revision > 0),
                CONSTRAINT CK_PurchaseOrder_Facts CHECK (
                    (State IN (1, 4) AND ConfirmedCurrency IS NULL AND TaxRate IS NULL
                        AND Subtotal IS NULL AND TaxAmount IS NULL AND Total IS NULL)
                    OR (State IN (2, 3, 4) AND ConfirmedCurrency IS NOT NULL AND TaxRate IS NOT NULL
                        AND Subtotal IS NOT NULL AND TaxAmount IS NOT NULL AND Total IS NOT NULL
                        AND TaxRate BETWEEN 0 AND 100 AND Subtotal >= 0 AND TaxAmount >= 0 AND Total = Subtotal + TaxAmount))
            );
            CREATE INDEX IX_PurchaseOrder_Warehouse ON dbo.PurchaseOrder(WarehouseId, Id);

            CREATE TABLE dbo.PurchaseOrderLine (
                PurchaseOrderId bigint NOT NULL CONSTRAINT FK_PurchaseOrderLine_Order REFERENCES dbo.PurchaseOrder(Id),
                LineId bigint NOT NULL,
                ProductId int NOT NULL CONSTRAINT FK_PurchaseOrderLine_Product REFERENCES dbo.Product(Id),
                UnitMeasureId int NOT NULL CONSTRAINT FK_PurchaseOrderLine_Unit REFERENCES dbo.UnitMeasure(Id),
                Quantity decimal(19,6) NOT NULL,
                UnitPrice decimal(19,6) NOT NULL,
                SnapshotBaseUnitMeasureId int NULL CONSTRAINT FK_PurchaseOrderLine_BaseUnit REFERENCES dbo.UnitMeasure(Id),
                SnapshotFactor decimal(19,9) NULL,
                SnapshotBaseQuantity decimal(19,6) NULL,
                LineAmount decimal(28,6) NULL,
                CONSTRAINT PK_PurchaseOrderLine PRIMARY KEY (PurchaseOrderId, LineId),
                CONSTRAINT CK_PurchaseOrderLine_QuantityPrice CHECK (LineId > 0 AND Quantity > 0 AND UnitPrice >= 0),
                CONSTRAINT CK_PurchaseOrderLine_Snapshot CHECK (
                    (SnapshotBaseUnitMeasureId IS NULL AND SnapshotFactor IS NULL AND SnapshotBaseQuantity IS NULL AND LineAmount IS NULL)
                    OR (SnapshotBaseUnitMeasureId IS NOT NULL AND SnapshotFactor IS NOT NULL
                        AND SnapshotBaseQuantity IS NOT NULL AND LineAmount IS NOT NULL
                        AND SnapshotFactor > 0 AND SnapshotBaseQuantity > 0 AND LineAmount >= 0))
            );
            CREATE INDEX IX_PurchaseOrderLine_Product ON dbo.PurchaseOrderLine(ProductId, PurchaseOrderId);

            CREATE TABLE dbo.PurchaseReceipt (
                DocumentId bigint NOT NULL CONSTRAINT PK_PurchaseReceipt PRIMARY KEY
                    CONSTRAINT FK_PurchaseReceipt_Document REFERENCES dbo.InventoryDocument(Id),
                PurchaseOrderId bigint NOT NULL CONSTRAINT FK_PurchaseReceipt_Order REFERENCES dbo.PurchaseOrder(Id),
                Number varchar(32) NOT NULL CONSTRAINT AK_PurchaseReceipt_Number UNIQUE,
                CONSTRAINT AK_PurchaseReceipt_OrderDocument UNIQUE (PurchaseOrderId, DocumentId)
            );

            CREATE TABLE dbo.PurchaseReceiptLine (
                DocumentId bigint NOT NULL,
                LineId bigint NOT NULL,
                PurchaseOrderId bigint NOT NULL,
                PurchaseOrderLineId bigint NOT NULL,
                CONSTRAINT PK_PurchaseReceiptLine PRIMARY KEY (DocumentId, LineId),
                CONSTRAINT AK_PurchaseReceiptLine_SourceLine UNIQUE (DocumentId, PurchaseOrderLineId),
                CONSTRAINT FK_PurchaseReceiptLine_Receipt FOREIGN KEY (PurchaseOrderId, DocumentId)
                    REFERENCES dbo.PurchaseReceipt(PurchaseOrderId, DocumentId),
                CONSTRAINT FK_PurchaseReceiptLine_OrderLine FOREIGN KEY (PurchaseOrderId, PurchaseOrderLineId)
                    REFERENCES dbo.PurchaseOrderLine(PurchaseOrderId, LineId),
                CONSTRAINT FK_PurchaseReceiptLine_DocumentLine FOREIGN KEY (DocumentId, LineId)
                    REFERENCES dbo.InventoryDocumentLine(DocumentId, LineId)
            );
            CREATE INDEX IX_PurchaseReceiptLine_OrderLine ON dbo.PurchaseReceiptLine(PurchaseOrderId, PurchaseOrderLineId, DocumentId)
                INCLUDE (LineId);

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue)
                VALUES ('PurchaseOrder', 'PO', 0), ('PurchaseReceipt', 'GR', 0);
            """);

        Execute.Sql("""
            CREATE FUNCTION dbo.RoundPurchaseMoney(@numerator decimal(38,0), @denominator decimal(19,0), @scaleReceipt bit)
            RETURNS decimal(28,6)
            AS
            BEGIN
                -- Divide the integral numerator before applying the receipt scale. Multiplying first can need 41 digits.
                DECLARE @remainder decimal(22,0) = @numerator % @denominator;
                DECLARE @quotient decimal(38,0) = (@numerator - @remainder) / @denominator;
                IF @scaleReceipt = 1
                BEGIN
                    SET @remainder = @remainder * 1000;
                    SET @quotient = @quotient * 1000 + (@remainder - @remainder % @denominator) / @denominator;
                    SET @remainder = @remainder % @denominator;
                END;
                IF @remainder * 2 > @denominator OR (@remainder * 2 = @denominator AND @quotient % 2 = 1)
                    SET @quotient = @quotient + 1;
                RETURN CONVERT(decimal(28,0), @quotient) * 0.000001;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_PurchaseOrder_Lifecycle ON dbo.PurchaseOrder AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted AS old LEFT JOIN inserted AS next ON next.Id = old.Id WHERE next.Id IS NULL)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS next LEFT JOIN deleted AS old ON old.Id = next.Id
                        WHERE (old.Id IS NULL AND (next.State <> 1 OR next.Revision <> 1))
                            OR (old.Id IS NOT NULL AND (
                                next.Revision - old.Revision <> 1 OR next.Number <> old.Number
                                OR NOT ((old.State = 1 AND next.State IN (1, 2, 4))
                                    OR (old.State = 2 AND next.State IN (3, 4)))
                                OR (next.State <> 1 AND EXISTS (
                                    SELECT next.WarehouseId, next.VendorId, next.OrderDate, next.TaxId
                                    EXCEPT SELECT old.WarehouseId, old.VendorId, old.OrderDate, old.TaxId))
                                OR (old.State = 2 AND EXISTS (
                                    SELECT next.ConfirmedCurrency, next.TaxRate, next.Subtotal, next.TaxAmount, next.Total
                                    EXCEPT SELECT old.ConfirmedCurrency, old.TaxRate, old.Subtotal, old.TaxAmount, old.Total))
                                OR (old.State = 1 AND next.State = 4 AND (next.ConfirmedCurrency IS NOT NULL OR EXISTS (
                                    SELECT 1 FROM dbo.PurchaseOrderLine AS line WITH (READCOMMITTEDLOCK)
                                    WHERE line.PurchaseOrderId = next.Id AND line.SnapshotBaseUnitMeasureId IS NOT NULL)))
                            ))
                    ) THROW 51100, 'Invalid purchase order lifecycle or mutation of frozen facts.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next
                    LEFT JOIN dbo.Tax AS tax WITH (READCOMMITTEDLOCK) ON tax.Id = next.TaxId
                    OUTER APPLY (
                        SELECT COUNT_BIG(*) AS LineCount, SUM(line.LineAmount) AS Subtotal
                        FROM dbo.PurchaseOrderLine AS line WITH (READCOMMITTEDLOCK) WHERE line.PurchaseOrderId = next.Id
                    ) AS totals
                    WHERE next.State = 2 AND (
                        NOT EXISTS (SELECT 1 FROM dbo.CompanySettings WITH (READCOMMITTEDLOCK)
                            WHERE Id = 1 AND BaseCurrency = next.ConfirmedCurrency)
                        OR totals.LineCount = 0 OR next.TaxRate <> COALESCE(tax.Percentage, 0)
                        OR totals.Subtotal IS NULL OR next.Subtotal <> totals.Subtotal
                        OR next.TaxAmount <> dbo.RoundPurchaseMoney(CONVERT(decimal(28,0), next.Subtotal * 1000000) *
                            CONVERT(decimal(9,0), next.TaxRate * 1000000), 100000000, 0)
                        OR EXISTS (
                            SELECT 1 FROM dbo.PurchaseOrderLine AS line WITH (READCOMMITTEDLOCK)
                            JOIN dbo.Product AS product WITH (READCOMMITTEDLOCK) ON product.Id = line.ProductId
                            LEFT JOIN dbo.ProductUnitConversion AS conversion WITH (READCOMMITTEDLOCK)
                                ON conversion.ProductId = line.ProductId AND conversion.UnitMeasureId = line.UnitMeasureId
                            WHERE line.PurchaseOrderId = next.Id AND (
                                product.Physical <> 1 OR line.SnapshotBaseUnitMeasureId IS NULL
                                OR line.SnapshotBaseUnitMeasureId <> product.BaseUnitMeasureId
                                OR (line.UnitMeasureId = product.BaseUnitMeasureId AND line.SnapshotFactor <> 1)
                                OR (line.UnitMeasureId <> product.BaseUnitMeasureId AND
                                    (conversion.Factor IS NULL OR line.SnapshotFactor <> conversion.Factor))
                                OR CONVERT(decimal(19,0), line.Quantity * 1000000) *
                                    CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                                    <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
                                OR line.LineAmount <> dbo.RoundPurchaseMoney(CONVERT(decimal(19,0), line.Quantity * 1000000) *
                                    CONVERT(decimal(19,0), line.UnitPrice * 1000000), 1000000, 0)
                            )
                        )
                    )
                ) THROW 51100, 'Purchase order confirmation requires frozen snapshots and exact tax-exclusive totals.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next WHERE next.State IN (3, 4) AND (
                        EXISTS (
                            SELECT 1 FROM dbo.PurchaseReceipt AS receipt
                            JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = receipt.DocumentId
                            WHERE receipt.PurchaseOrderId = next.Id AND document.State IN (1, 2))
                        OR (CASE WHEN next.State = 3 THEN 1 ELSE 0 END <> CASE WHEN EXISTS (
                            SELECT 1 FROM dbo.PurchaseReceipt AS receipt
                            JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = receipt.DocumentId
                            WHERE receipt.PurchaseOrderId = next.Id AND document.State = 3) THEN 1 ELSE 0 END)
                    )
                ) THROW 51100, 'Purchase order close or cancellation conflicts with receipt history.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_PurchaseOrderLine_Frozen ON dbo.PurchaseOrderLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM (SELECT PurchaseOrderId FROM inserted UNION SELECT PurchaseOrderId FROM deleted) AS changed
                    JOIN dbo.PurchaseOrder AS header WITH (READCOMMITTEDLOCK, FORCESEEK (PK_PurchaseOrder (Id)))
                        ON header.Id = changed.PurchaseOrderId
                    WHERE header.State <> 1
                ) THROW 51101, 'Purchase order lines are frozen after confirmation or cancellation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_PurchaseReceipt_Immutable ON dbo.PurchaseReceipt AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS receipt
                    JOIN dbo.PurchaseOrder AS header WITH (UPDLOCK, HOLDLOCK, FORCESEEK (PK_PurchaseOrder (Id)))
                        ON header.Id = receipt.PurchaseOrderId
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = receipt.DocumentId
                    WHERE header.State <> 2 OR document.State <> 1 OR document.DocumentType <> 'GoodsReceive'
                        OR document.UsesAcquisitionAmounts <> 1
                ) THROW 51102, 'Purchase receipt source identity is immutable and requires an open order and a draft amount-bearing receipt.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_PurchaseReceiptLine_Frozen ON dbo.PurchaseReceiptLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM (SELECT DocumentId FROM inserted UNION SELECT DocumentId FROM deleted) AS changed
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                        ON document.Id = changed.DocumentId
                    WHERE document.State <> 1
                ) OR EXISTS (
                    SELECT 1 FROM inserted AS link
                    JOIN dbo.PurchaseOrder AS header ON header.Id = link.PurchaseOrderId
                    JOIN dbo.PurchaseOrderLine AS source ON source.PurchaseOrderId = link.PurchaseOrderId AND source.LineId = link.PurchaseOrderLineId
                    JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId = link.DocumentId AND line.LineId = link.LineId
                    WHERE header.State <> 2 OR line.WarehouseId <> header.WarehouseId OR line.ProductId <> source.ProductId
                ) THROW 51103, 'Receipt lines must retain a matching purchase order source and freeze at confirmation or cancellation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_PurchaseReceipt_Lifecycle ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.PurchaseReceipt AS receipt WITH (READCOMMITTEDLOCK, FORCESEEK (PK_PurchaseReceipt (DocumentId)))
                        ON receipt.DocumentId = document.Id
                    JOIN dbo.PurchaseOrder AS header WITH (UPDLOCK, HOLDLOCK, FORCESEEK (PK_PurchaseOrder (Id)))
                        ON header.Id = receipt.PurchaseOrderId
                    WHERE document.State <> 1 AND (
                        header.State <> 2
                        OR (document.State IN (2, 3) AND document.ConfirmedCurrency <> header.ConfirmedCurrency)
                        OR NOT EXISTS (SELECT 1 FROM dbo.PurchaseReceiptLine WHERE DocumentId = document.Id)
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK)
                            LEFT JOIN dbo.PurchaseReceiptLine AS link WITH (READCOMMITTEDLOCK)
                                ON link.DocumentId = line.DocumentId AND link.LineId = line.LineId
                            LEFT JOIN dbo.PurchaseOrderLine AS source WITH (READCOMMITTEDLOCK)
                                ON source.PurchaseOrderId = link.PurchaseOrderId AND source.LineId = link.PurchaseOrderLineId
                            WHERE line.DocumentId = document.Id AND (
                                link.LineId IS NULL OR line.WarehouseId <> header.WarehouseId OR line.ProductId <> source.ProductId
                                OR (document.State IN (2, 3, 5) AND line.SnapshotBaseUnitMeasureId <> source.SnapshotBaseUnitMeasureId)
                            )
                        )
                    )
                ) THROW 51104, 'Purchase receipt transition requires an open order and matching frozen source lines.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.PurchaseReceiptLine AS link WITH (READCOMMITTEDLOCK) ON link.DocumentId = document.Id
                    JOIN dbo.PurchaseOrderLine AS source WITH (READCOMMITTEDLOCK)
                        ON source.PurchaseOrderId = link.PurchaseOrderId AND source.LineId = link.PurchaseOrderLineId
                    JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK)
                        ON movement.OperationId = document.PostedOperationId AND movement.LineId = link.LineId
                    CROSS APPLY (
                        SELECT SUM(priorMovement.QuantityDelta) AS Quantity, SUM(priorMovement.ValueDelta) AS Amount,
                            MAX(priorMovement.Id) AS LatestMovementId
                        FROM dbo.PurchaseReceiptLine AS prior WITH (READCOMMITTEDLOCK)
                        JOIN dbo.InventoryDocument AS priorDocument WITH (READCOMMITTEDLOCK)
                            ON priorDocument.Id = prior.DocumentId AND priorDocument.State = 3
                        JOIN dbo.InventoryLedger AS priorMovement WITH (READCOMMITTEDLOCK)
                            ON priorMovement.OperationId = priorDocument.PostedOperationId AND priorMovement.LineId = prior.LineId
                        WHERE prior.PurchaseOrderId = link.PurchaseOrderId AND prior.PurchaseOrderLineId = link.PurchaseOrderLineId
                    ) AS cumulative
                    WHERE document.State = 3 AND (
                        cumulative.LatestMovementId <> movement.Id OR cumulative.Quantity IS NULL OR cumulative.Quantity > source.SnapshotBaseQuantity
                        OR cumulative.Amount IS NULL OR cumulative.Amount <> dbo.RoundPurchaseMoney(
                            CONVERT(decimal(19,0), cumulative.Quantity * 1000000) * CONVERT(decimal(19,0), source.UnitPrice * 1000000),
                            CONVERT(decimal(19,0), source.SnapshotFactor * 1000000000), 1)
                    )
                ) THROW 51104, 'Purchase receipt must post its exact cumulative allocation within the remaining order quantity.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.PurchaseReceiptLine AS source WITH (READCOMMITTEDLOCK) ON source.DocumentId = document.Id
                    JOIN dbo.InventoryLedger AS original WITH (READCOMMITTEDLOCK)
                        ON original.OperationId = document.PostedOperationId AND original.LineId = source.LineId
                    JOIN dbo.PurchaseReceiptLine AS later WITH (READCOMMITTEDLOCK) ON later.PurchaseOrderId = source.PurchaseOrderId
                        AND later.PurchaseOrderLineId = source.PurchaseOrderLineId AND later.DocumentId <> source.DocumentId
                    JOIN dbo.InventoryDocument AS laterDocument WITH (READCOMMITTEDLOCK) ON laterDocument.Id = later.DocumentId AND laterDocument.State = 3
                    JOIN dbo.InventoryLedger AS movement WITH (READCOMMITTEDLOCK)
                        ON movement.OperationId = laterDocument.PostedOperationId AND movement.LineId = later.LineId
                    WHERE document.State = 5 AND movement.Id > original.Id
                ) THROW 51104, 'Purchase receipt reversal must compensate the latest effective receipt on every order line.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve purchase history.");
}
