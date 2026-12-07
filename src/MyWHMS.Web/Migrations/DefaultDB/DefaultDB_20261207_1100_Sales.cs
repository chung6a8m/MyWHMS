using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1100)]
public sealed class DefaultDB_20261207_1100_Sales : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.SalesOrder (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_SalesOrder PRIMARY KEY,
                Number varchar(32) NOT NULL CONSTRAINT AK_SalesOrder_Number UNIQUE,
                WarehouseId int NOT NULL CONSTRAINT FK_SalesOrder_Warehouse REFERENCES dbo.Warehouse(Id),
                CustomerId int NOT NULL CONSTRAINT FK_SalesOrder_Customer REFERENCES dbo.Customer(Id),
                OrderDate date NOT NULL,
                TaxId int NULL CONSTRAINT FK_SalesOrder_Tax REFERENCES dbo.Tax(Id),
                State tinyint NOT NULL,
                Revision bigint NOT NULL,
                ConfirmedCurrency char(3) NULL,
                TaxRate decimal(9,6) NULL,
                Subtotal decimal(28,6) NULL,
                TaxAmount decimal(28,6) NULL,
                Total decimal(28,6) NULL,
                ReservationOrderId bigint NULL CONSTRAINT FK_SalesOrder_Reservation REFERENCES dbo.InventoryReservationOrder(OrderId),
                CONSTRAINT CK_SalesOrder_Revision CHECK (Revision > 0),
                CONSTRAINT CK_SalesOrder_Facts CHECK (
                    (State IN (1, 4) AND ConfirmedCurrency IS NULL AND TaxRate IS NULL AND ReservationOrderId IS NULL
                        AND Subtotal IS NULL AND TaxAmount IS NULL AND Total IS NULL)
                    OR (State IN (2, 3, 4) AND ConfirmedCurrency IS NOT NULL AND TaxRate IS NOT NULL AND ReservationOrderId IS NOT NULL
                        AND Subtotal IS NOT NULL AND TaxAmount IS NOT NULL AND Total IS NOT NULL
                        AND TaxRate BETWEEN 0 AND 100 AND Subtotal >= 0 AND TaxAmount >= 0 AND Total = Subtotal + TaxAmount))
            );
            CREATE INDEX IX_SalesOrder_Warehouse ON dbo.SalesOrder(WarehouseId, Id);
            CREATE UNIQUE INDEX UX_SalesOrder_Reservation ON dbo.SalesOrder(ReservationOrderId) WHERE ReservationOrderId IS NOT NULL;

            CREATE TABLE dbo.SalesOrderLine (
                SalesOrderId bigint NOT NULL CONSTRAINT FK_SalesOrderLine_Order REFERENCES dbo.SalesOrder(Id),
                LineId bigint NOT NULL,
                ProductId int NOT NULL CONSTRAINT FK_SalesOrderLine_Product REFERENCES dbo.Product(Id),
                UnitMeasureId int NOT NULL CONSTRAINT FK_SalesOrderLine_Unit REFERENCES dbo.UnitMeasure(Id),
                Quantity decimal(19,6) NOT NULL,
                UnitPrice decimal(19,6) NOT NULL,
                SnapshotBaseUnitMeasureId int NULL CONSTRAINT FK_SalesOrderLine_BaseUnit REFERENCES dbo.UnitMeasure(Id),
                SnapshotFactor decimal(19,9) NULL,
                SnapshotBaseQuantity decimal(19,6) NULL,
                LineAmount decimal(28,6) NULL,
                CONSTRAINT PK_SalesOrderLine PRIMARY KEY (SalesOrderId, LineId),
                CONSTRAINT CK_SalesOrderLine_QuantityPrice CHECK (LineId > 0 AND Quantity > 0 AND UnitPrice >= 0),
                CONSTRAINT CK_SalesOrderLine_Snapshot CHECK (
                    (SnapshotBaseUnitMeasureId IS NULL AND SnapshotFactor IS NULL AND SnapshotBaseQuantity IS NULL AND LineAmount IS NULL)
                    OR (SnapshotBaseUnitMeasureId IS NOT NULL AND SnapshotFactor IS NOT NULL
                        AND SnapshotBaseQuantity IS NOT NULL AND LineAmount IS NOT NULL
                        AND SnapshotFactor > 0 AND SnapshotBaseQuantity > 0 AND LineAmount >= 0))
            );
            CREATE INDEX IX_SalesOrderLine_Product ON dbo.SalesOrderLine(ProductId, SalesOrderId);

            CREATE SEQUENCE dbo.SalesReservationOrderKey AS bigint START WITH 1000000000000000000 INCREMENT BY 1 NO CYCLE NO CACHE;
            CREATE TABLE dbo.SalesReservationClaim (
                ReservationOrderId bigint NOT NULL CONSTRAINT PK_SalesReservationClaim PRIMARY KEY,
                SalesOrderId bigint NOT NULL CONSTRAINT AK_SalesReservationClaim_Order UNIQUE
                    CONSTRAINT FK_SalesReservationClaim_Order REFERENCES dbo.SalesOrder(Id),
                CONSTRAINT CK_SalesReservationClaim_Key CHECK (ReservationOrderId > 0)
            );

            CREATE TABLE dbo.SalesDelivery (
                DocumentId bigint NOT NULL CONSTRAINT PK_SalesDelivery PRIMARY KEY
                    CONSTRAINT FK_SalesDelivery_Document REFERENCES dbo.InventoryDocument(Id),
                SalesOrderId bigint NOT NULL CONSTRAINT FK_SalesDelivery_Order REFERENCES dbo.SalesOrder(Id),
                Number varchar(32) NOT NULL CONSTRAINT AK_SalesDelivery_Number UNIQUE
            );
            CREATE INDEX IX_SalesDelivery_Order ON dbo.SalesDelivery(SalesOrderId, DocumentId);
            CREATE INDEX IX_InventoryDocumentLine_Reservation ON dbo.InventoryDocumentLine(ReservationOrderId, ReservationLineId, DocumentId)
                INCLUDE (SnapshotBaseQuantity) WHERE ReservationOrderId IS NOT NULL AND ReservationLineId IS NOT NULL;

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue) VALUES ('SalesOrder', 'SO', 0), ('SalesDelivery', 'DO', 0);
            """);

        Execute.Sql("""
            CREATE FUNCTION dbo.SalesReservationBalanceMatches(@warehouseId int, @productId int)
            RETURNS TABLE
            AS RETURN (
                SELECT 1 AS Matches
                FROM dbo.InventoryBalance AS balance WITH (HOLDLOCK, ROWLOCK, FORCESEEK (PK_InventoryBalance (WarehouseId, ProductId)))
                OUTER APPLY (
                    SELECT SUM(allocation.RemainingQuantity) AS Reserved
                    FROM dbo.InventoryReservation AS allocation WITH (READCOMMITTEDLOCK,
                        FORCESEEK (IX_InventoryReservation_Balance (WarehouseId, ProductId)))
                    WHERE allocation.WarehouseId = @warehouseId AND allocation.ProductId = @productId
                ) AS allocations
                WHERE balance.WarehouseId = @warehouseId AND balance.ProductId = @productId
                    AND balance.ReservedQuantity = COALESCE(allocations.Reserved, 0)
            );
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_SalesReservationClaim_Immutable ON dbo.SalesReservationClaim AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS claim
                    JOIN dbo.SalesOrder AS header WITH (UPDLOCK, HOLDLOCK, FORCESEEK (PK_SalesOrder (Id))) ON header.Id = claim.SalesOrderId
                    WHERE header.State <> 1 OR EXISTS (
                        SELECT 1 FROM dbo.InventoryReservationOrder AS reservation WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryReservationOrder (OrderId)))
                        WHERE reservation.OrderId = claim.ReservationOrderId)
                ) THROW 51115, 'A sales reservation claim is immutable and must precede creation of its reservation.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_SalesOrder_Lifecycle ON dbo.SalesOrder AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted AS old LEFT JOIN inserted AS next ON next.Id = old.Id WHERE next.Id IS NULL)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS next LEFT JOIN deleted AS old ON old.Id = next.Id
                        WHERE (old.Id IS NULL AND (next.State <> 1 OR next.Revision <> 1))
                            OR (old.Id IS NOT NULL AND (
                                next.Revision - old.Revision <> 1 OR CONVERT(varbinary(32), next.Number) <> CONVERT(varbinary(32), old.Number)
                                OR NOT ((old.State = 1 AND next.State IN (1, 2, 4)) OR (old.State = 2 AND next.State IN (3, 4)))
                                OR (next.State <> 1 AND EXISTS (
                                    SELECT next.WarehouseId, next.CustomerId, next.OrderDate, next.TaxId
                                    EXCEPT SELECT old.WarehouseId, old.CustomerId, old.OrderDate, old.TaxId))
                                OR (old.State = 2 AND EXISTS (
                                    SELECT next.ConfirmedCurrency, next.TaxRate, next.Subtotal, next.TaxAmount, next.Total, next.ReservationOrderId
                                    EXCEPT SELECT old.ConfirmedCurrency, old.TaxRate, old.Subtotal, old.TaxAmount, old.Total, old.ReservationOrderId))
                                OR (old.State = 1 AND next.State = 4 AND (next.ConfirmedCurrency IS NOT NULL OR EXISTS (
                                    SELECT 1 FROM dbo.SalesOrderLine AS line WITH (READCOMMITTEDLOCK)
                                    WHERE line.SalesOrderId = next.Id AND line.SnapshotBaseUnitMeasureId IS NOT NULL) OR EXISTS (
                                    SELECT 1 FROM dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK)
                                    WHERE claim.SalesOrderId = next.Id)))
                            ))
                    ) THROW 51110, 'Invalid sales order lifecycle or mutation of frozen facts.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next
                    LEFT JOIN dbo.Tax AS tax WITH (READCOMMITTEDLOCK) ON tax.Id = next.TaxId
                    OUTER APPLY (
                        SELECT COUNT_BIG(*) AS LineCount, SUM(line.LineAmount) AS Subtotal
                        FROM dbo.SalesOrderLine AS line WITH (READCOMMITTEDLOCK) WHERE line.SalesOrderId = next.Id
                    ) AS totals
                    WHERE next.State = 2 AND (
                        NOT EXISTS (SELECT 1 FROM dbo.CompanySettings WITH (READCOMMITTEDLOCK)
                            WHERE Id = 1 AND BaseCurrency = next.ConfirmedCurrency)
                        OR NOT EXISTS (
                            SELECT 1 FROM dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK)
                            JOIN dbo.InventoryReservationOrder AS reservation WITH (READCOMMITTEDLOCK) ON reservation.OrderId = claim.ReservationOrderId
                            WHERE claim.SalesOrderId = next.Id AND claim.ReservationOrderId = next.ReservationOrderId AND reservation.ReleaseAction IS NULL)
                        OR totals.LineCount = 0 OR next.TaxRate <> COALESCE(tax.Percentage, 0)
                        OR totals.Subtotal IS NULL OR next.Subtotal <> totals.Subtotal
                        OR next.TaxAmount <> dbo.RoundPurchaseMoney(CONVERT(decimal(28,0), next.Subtotal * 1000000) *
                            CONVERT(decimal(9,0), next.TaxRate * 1000000), 100000000, 0)
                        OR totals.LineCount <> (SELECT COUNT_BIG(*) FROM dbo.InventoryReservation WITH (READCOMMITTEDLOCK)
                            WHERE OrderId = next.ReservationOrderId)
                        OR EXISTS (
                            SELECT 1 FROM dbo.SalesOrderLine AS line WITH (READCOMMITTEDLOCK)
                            JOIN dbo.Product AS product WITH (READCOMMITTEDLOCK) ON product.Id = line.ProductId
                            LEFT JOIN dbo.ProductUnitConversion AS conversion WITH (READCOMMITTEDLOCK)
                                ON conversion.ProductId = line.ProductId AND conversion.UnitMeasureId = line.UnitMeasureId
                            LEFT JOIN dbo.InventoryReservation AS allocation WITH (READCOMMITTEDLOCK)
                                ON allocation.OrderId = next.ReservationOrderId AND allocation.LineId = line.LineId
                            WHERE line.SalesOrderId = next.Id AND (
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
                                OR allocation.OrderId IS NULL OR allocation.WarehouseId <> next.WarehouseId
                                OR allocation.ProductId <> line.ProductId OR allocation.BaseUnitMeasureId <> line.SnapshotBaseUnitMeasureId
                                OR allocation.OriginalQuantity <> line.SnapshotBaseQuantity
                                OR allocation.RemainingQuantity <> allocation.OriginalQuantity OR allocation.ReleasedQuantity <> 0
                            )
                        )
                    )
                ) THROW 51110, 'Sales confirmation requires exact frozen commercial facts and a full reservation for every line.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS next WHERE next.State IN (3, 4) AND (
                        EXISTS (
                            SELECT 1 FROM dbo.SalesDelivery AS delivery
                            JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = delivery.DocumentId
                            WHERE delivery.SalesOrderId = next.Id AND document.State IN (1, 2))
                        OR (next.ReservationOrderId IS NOT NULL AND (
                            NOT EXISTS (SELECT 1 FROM dbo.InventoryReservationOrder AS reservation WITH (READCOMMITTEDLOCK)
                                WHERE reservation.OrderId = next.ReservationOrderId AND reservation.ReleaseAction = CASE WHEN next.State = 3 THEN 2 ELSE 1 END)
                            OR EXISTS (
                                SELECT 1 FROM dbo.InventoryReservation AS allocation WITH (READCOMMITTEDLOCK)
                                OUTER APPLY (
                                    SELECT SUM(line.SnapshotBaseQuantity) AS Delivered
                                    FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK)
                                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = line.DocumentId AND document.State = 3
                                    JOIN dbo.SalesDelivery AS delivery WITH (READCOMMITTEDLOCK) ON delivery.DocumentId = document.Id AND delivery.SalesOrderId = next.Id
                                    WHERE line.ReservationOrderId = allocation.OrderId AND line.ReservationLineId = allocation.LineId
                                ) AS fulfillment
                                WHERE allocation.OrderId = next.ReservationOrderId AND (allocation.RemainingQuantity <> 0
                                    OR allocation.ReleasedQuantity <> allocation.OriginalQuantity - CONVERT(decimal(19,6), COALESCE(fulfillment.Delivered, 0)))
                            )
                        ))
                    )
                ) THROW 51110, 'Pending deliveries or unmatched reservation release prevent ending the sales order.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS header
                    JOIN dbo.SalesOrderLine AS line WITH (READCOMMITTEDLOCK) ON line.SalesOrderId = header.Id
                    WHERE header.ReservationOrderId IS NOT NULL AND header.State IN (2, 3, 4)
                        AND NOT EXISTS (SELECT 1 FROM dbo.SalesReservationBalanceMatches(header.WarehouseId, line.ProductId))
                ) THROW 51116, 'Sales reservation totals do not match the affected stock reservation balance.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_SalesOrderLine_Frozen ON dbo.SalesOrderLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM (SELECT SalesOrderId FROM inserted UNION SELECT SalesOrderId FROM deleted) AS changed
                    JOIN dbo.SalesOrder AS header WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesOrder (Id))) ON header.Id = changed.SalesOrderId
                    WHERE header.State <> 1
                ) THROW 51111, 'Sales order lines are frozen after confirmation or cancellation.', 1;
            END;
            """);

        AddDeliveryGuards();
        AddReservationGuards();
    }

    private void AddDeliveryGuards()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_SalesDelivery_Immutable ON dbo.SalesDelivery AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS delivery
                    JOIN dbo.SalesOrder AS header WITH (UPDLOCK, HOLDLOCK, FORCESEEK (PK_SalesOrder (Id))) ON header.Id = delivery.SalesOrderId
                    JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = delivery.DocumentId
                    WHERE header.State <> 2 OR document.State <> 1 OR document.DocumentType <> 'Delivery' OR document.DependsOnDocumentId IS NOT NULL
                        OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id)
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK)
                            LEFT JOIN dbo.SalesOrderLine AS source WITH (READCOMMITTEDLOCK)
                                ON source.SalesOrderId = header.Id AND source.LineId = line.ReservationLineId
                            WHERE line.DocumentId = document.Id AND (line.ReservationOrderId IS NULL OR line.ReservationOrderId <> header.ReservationOrderId
                                OR source.LineId IS NULL OR line.WarehouseId <> header.WarehouseId OR line.ProductId <> source.ProductId))
                        OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id
                            GROUP BY ReservationLineId HAVING COUNT_BIG(*) > 1)
                ) THROW 51112, 'A delivery requires an open sales order and matching source lines. The order link is immutable.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_SalesDelivery_Lifecycle ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.SalesDelivery AS delivery WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesDelivery (DocumentId)))
                        ON delivery.DocumentId = document.Id
                    JOIN dbo.SalesOrder AS header WITH (UPDLOCK, HOLDLOCK, FORCESEEK (PK_SalesOrder (Id))) ON header.Id = delivery.SalesOrderId
                    WHERE header.State <> 2 OR document.DocumentType <> 'Delivery' OR document.DependsOnDocumentId IS NOT NULL
                        OR (document.State <> 1 AND (
                            NOT EXISTS (SELECT 1 FROM dbo.InventoryReservationOrder AS reservation WITH (READCOMMITTEDLOCK)
                                WHERE reservation.OrderId = header.ReservationOrderId AND reservation.ReleaseAction IS NULL)
                            OR (document.State IN (2, 3, 5) AND document.ConfirmedCurrency <> header.ConfirmedCurrency)
                            OR NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id)
                            OR EXISTS (
                                SELECT 1 FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK)
                                LEFT JOIN dbo.SalesOrderLine AS source WITH (READCOMMITTEDLOCK)
                                    ON source.SalesOrderId = header.Id AND source.LineId = line.ReservationLineId
                                WHERE line.DocumentId = document.Id AND (line.ReservationOrderId IS NULL OR line.ReservationOrderId <> header.ReservationOrderId
                                    OR source.LineId IS NULL OR line.WarehouseId <> header.WarehouseId OR line.ProductId <> source.ProductId
                                    OR (document.State IN (2, 3, 5) AND line.SnapshotBaseUnitMeasureId <> source.SnapshotBaseUnitMeasureId)))
                            OR EXISTS (SELECT 1 FROM dbo.InventoryDocumentLine WHERE DocumentId = document.Id
                                GROUP BY ReservationLineId HAVING COUNT_BIG(*) > 1)
                        ))
                ) THROW 51113, 'A delivery transition requires its open sales order and original reservation lines.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.SalesDelivery AS delivery WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesDelivery (DocumentId))) ON delivery.DocumentId = document.Id
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK) ON line.DocumentId = document.Id
                    JOIN dbo.InventoryReservation AS allocation WITH (READCOMMITTEDLOCK)
                        ON allocation.OrderId = line.ReservationOrderId AND allocation.LineId = line.ReservationLineId
                    OUTER APPLY (
                        SELECT SUM(previousLine.SnapshotBaseQuantity) AS Delivered
                        FROM dbo.InventoryDocumentLine AS previousLine WITH (READCOMMITTEDLOCK)
                        JOIN dbo.InventoryDocument AS previousDocument WITH (READCOMMITTEDLOCK) ON previousDocument.Id = previousLine.DocumentId AND previousDocument.State = 3
                        JOIN dbo.SalesDelivery AS previousDelivery WITH (READCOMMITTEDLOCK)
                            ON previousDelivery.DocumentId = previousDocument.Id AND previousDelivery.SalesOrderId = delivery.SalesOrderId
                        WHERE previousLine.ReservationOrderId = allocation.OrderId AND previousLine.ReservationLineId = allocation.LineId
                    ) AS fulfillment
                    WHERE document.State IN (3, 5) AND (allocation.ReleasedQuantity <> 0 OR
                        allocation.OriginalQuantity - allocation.RemainingQuantity <> COALESCE(fulfillment.Delivered, 0))
                ) THROW 51113, 'Delivery or reversal must change the exact originating reservation quantity.', 1;

                IF EXISTS (
                    SELECT 1 FROM inserted AS document
                    JOIN dbo.SalesDelivery AS delivery WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesDelivery (DocumentId))) ON delivery.DocumentId = document.Id
                    JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK) ON line.DocumentId = document.Id
                    WHERE document.State IN (3, 5)
                        AND NOT EXISTS (SELECT 1 FROM dbo.SalesReservationBalanceMatches(line.WarehouseId, line.ProductId))
                ) THROW 51116, 'Sales reservation totals do not match the affected stock reservation balance.', 1;
            END;
            """);
    }

    private void AddReservationGuards()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryLedger_SalesOwnership ON dbo.InventoryLedger AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM inserted AS movement
                    JOIN dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesReservationClaim (ReservationOrderId)))
                        ON claim.ReservationOrderId = movement.ReservationOrderId
                    JOIN dbo.SalesOrder AS header WITH (READCOMMITTEDLOCK) ON header.Id = claim.SalesOrderId
                    JOIN dbo.InventoryOperation AS operation ON operation.OperationId = movement.OperationId
                    LEFT JOIN dbo.SalesDelivery AS delivery WITH (READCOMMITTEDLOCK) ON delivery.DocumentId = operation.DocumentId AND delivery.SalesOrderId = header.Id
                    LEFT JOIN dbo.InventoryDocument AS document WITH (READCOMMITTEDLOCK) ON document.Id = delivery.DocumentId
                    LEFT JOIN dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK) ON line.DocumentId = document.Id AND line.LineId = movement.LineId
                    WHERE header.State <> 2 OR header.ReservationOrderId IS NULL OR header.ReservationOrderId <> claim.ReservationOrderId
                        OR operation.SourceNamespace <> 1 OR document.Id IS NULL OR document.DocumentType <> 'Delivery' OR line.LineId IS NULL
                        OR line.ReservationOrderId IS NULL OR line.ReservationOrderId <> movement.ReservationOrderId OR line.ReservationLineId <> movement.ReservationLineId
                        OR line.WarehouseId <> movement.WarehouseId OR line.ProductId <> movement.ProductId OR line.SnapshotBaseUnitMeasureId IS NULL
                        OR line.SnapshotBaseUnitMeasureId <> movement.BaseUnitMeasureId OR line.SnapshotBaseQuantity IS NULL
                        OR (movement.ReversesLedgerId IS NULL AND (operation.DocumentType <> 'Delivery' OR document.State <> 2
                            OR movement.QuantityDelta <> -line.SnapshotBaseQuantity))
                        OR (movement.ReversesLedgerId IS NOT NULL AND (operation.DocumentType <> 'InventoryReversal' OR document.State <> 3
                            OR operation.ReversesOperationId IS NULL OR operation.ReversesOperationId <> document.PostedOperationId
                            OR movement.QuantityDelta <> line.SnapshotBaseQuantity))
                ) THROW 51114, 'Sales-owned inventory reservations may only be consumed or restored by their bound delivery.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryReservation_SalesFacts ON dbo.InventoryReservation AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM deleted AS old
                    JOIN dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesReservationClaim (ReservationOrderId)))
                        ON claim.ReservationOrderId = old.OrderId
                    LEFT JOIN inserted AS next ON next.OrderId = old.OrderId AND next.LineId = old.LineId
                    WHERE next.OrderId IS NULL OR next.WarehouseId <> old.WarehouseId OR next.ProductId <> old.ProductId
                        OR next.BaseUnitMeasureId <> old.BaseUnitMeasureId OR next.OriginalQuantity <> old.OriginalQuantity
                ) OR EXISTS (
                    SELECT 1 FROM inserted AS next
                    JOIN dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesReservationClaim (ReservationOrderId)))
                        ON claim.ReservationOrderId = next.OrderId
                    JOIN dbo.SalesOrder AS header WITH (READCOMMITTEDLOCK) ON header.Id = claim.SalesOrderId
                    LEFT JOIN deleted AS old ON old.OrderId = next.OrderId AND old.LineId = next.LineId
                    WHERE old.OrderId IS NULL AND header.State <> 1
                ) THROW 51115, 'The original facts of a sales-owned inventory reservation are immutable.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve sales history.");
}
