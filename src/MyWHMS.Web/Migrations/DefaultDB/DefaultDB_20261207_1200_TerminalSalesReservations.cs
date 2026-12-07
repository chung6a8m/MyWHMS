using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1200)]
public sealed class DefaultDB_20261207_1200_TerminalSalesReservations : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            IF EXISTS (
                SELECT 1 FROM dbo.SalesOrder AS sales
                LEFT JOIN dbo.InventoryReservationOrder AS reservation ON reservation.OrderId = sales.ReservationOrderId
                WHERE sales.State IN (3, 4) AND sales.ReservationOrderId IS NOT NULL
                    AND (COALESCE(reservation.ReleaseAction, 0) <> CASE WHEN sales.State = 3 THEN 2 ELSE 1 END
                        OR EXISTS (
                            SELECT 1 FROM dbo.InventoryReservation AS allocation
                            OUTER APPLY (
                                SELECT SUM(line.SnapshotBaseQuantity) AS Delivered
                                FROM dbo.InventoryDocumentLine AS line
                                JOIN dbo.InventoryDocument AS document ON document.Id = line.DocumentId AND document.State = 3
                                JOIN dbo.SalesDelivery AS delivery ON delivery.DocumentId = document.Id AND delivery.SalesOrderId = sales.Id
                                WHERE line.ReservationOrderId = allocation.OrderId AND line.ReservationLineId = allocation.LineId
                            ) AS fulfillment
                            WHERE allocation.OrderId = sales.ReservationOrderId AND (allocation.RemainingQuantity <> 0
                                OR allocation.OriginalQuantity - allocation.ReleasedQuantity <> COALESCE(fulfillment.Delivered, 0))
                        ))
            ) THROW 51118, 'Existing terminal sales reservations require reconciliation before upgrade.', 1;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryReservation_SalesRelease ON dbo.InventoryReservation AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM deleted AS old
                    JOIN inserted AS next ON next.OrderId = old.OrderId AND next.LineId = old.LineId
                    JOIN dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesReservationClaim (ReservationOrderId)))
                        ON claim.ReservationOrderId = old.OrderId
                    JOIN dbo.InventoryReservationOrder AS reservation WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryReservationOrder (OrderId)))
                        ON reservation.OrderId = old.OrderId
                    WHERE reservation.ReleaseAction IS NOT NULL AND
                        (next.RemainingQuantity <> old.RemainingQuantity OR next.ReleasedQuantity <> old.ReleasedQuantity)
                ) THROW 51118, 'A released sales reservation quantity is immutable.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryReservationOrder_SalesRelease ON dbo.InventoryReservationOrder AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;
                IF EXISTS (
                    SELECT 1 FROM deleted AS old
                    JOIN inserted AS next ON next.OrderId = old.OrderId
                    JOIN dbo.SalesReservationClaim AS claim WITH (READCOMMITTEDLOCK, FORCESEEK (PK_SalesReservationClaim (ReservationOrderId)))
                        ON claim.ReservationOrderId = old.OrderId
                    WHERE old.ReleaseAction IS NOT NULL AND (next.ReleaseAction IS NULL OR next.ReleaseAction <> old.ReleaseAction)
                ) THROW 51118, 'A sales reservation release action is immutable.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve terminal sales reservations.");
}
