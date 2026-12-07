using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0400)]
public sealed class DefaultDB_20261207_0400_Reservations : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryBalance DROP CONSTRAINT CK_InventoryBalance_OnHand;
            ALTER TABLE dbo.InventoryBalance ADD ReservedQuantity decimal(19,6) NOT NULL
                CONSTRAINT DF_InventoryBalance_ReservedQuantity DEFAULT 0;

            CREATE TABLE dbo.InventoryReservationOrder (
                OrderId bigint NOT NULL CONSTRAINT PK_InventoryReservationOrder PRIMARY KEY,
                ReleaseAction tinyint NULL,
                CONSTRAINT CK_InventoryReservationOrder_State CHECK (OrderId > 0 AND (ReleaseAction IS NULL OR ReleaseAction IN (1, 2)))
            );
            CREATE TABLE dbo.InventoryReservation (
                OrderId bigint NOT NULL,
                LineId bigint NOT NULL,
                WarehouseId int NOT NULL,
                ProductId int NOT NULL,
                BaseUnitMeasureId int NOT NULL,
                OriginalQuantity decimal(19,6) NOT NULL,
                RemainingQuantity decimal(19,6) NOT NULL,
                ReleasedQuantity decimal(19,6) NOT NULL CONSTRAINT DF_InventoryReservation_ReleasedQuantity DEFAULT 0,
                CONSTRAINT PK_InventoryReservation PRIMARY KEY (OrderId, LineId),
                CONSTRAINT FK_InventoryReservation_Order FOREIGN KEY (OrderId) REFERENCES dbo.InventoryReservationOrder(OrderId),
                CONSTRAINT FK_InventoryReservation_Balance FOREIGN KEY (WarehouseId, ProductId)
                    REFERENCES dbo.InventoryBalance(WarehouseId, ProductId),
                CONSTRAINT FK_InventoryReservation_BaseUnit FOREIGN KEY (BaseUnitMeasureId) REFERENCES dbo.UnitMeasure(Id),
                CONSTRAINT CK_InventoryReservation_Quantities CHECK (LineId > 0 AND OriginalQuantity > 0
                    AND RemainingQuantity >= 0 AND ReleasedQuantity >= 0
                    AND RemainingQuantity + ReleasedQuantity <= OriginalQuantity)
            );
            CREATE INDEX IX_InventoryReservation_Balance ON dbo.InventoryReservation(WarehouseId, ProductId);

            ALTER TABLE dbo.InventoryLedger ADD ReservationOrderId bigint NULL, ReservationLineId bigint NULL;
            ALTER TABLE dbo.InventoryOperation ADD NegativeAdjustmentReason nvarchar(250) NULL;

            CREATE TABLE dbo.InventoryNegativePolicy (
                WarehouseId int NOT NULL,
                ProductId int NULL,
                AllowNegative bit NOT NULL,
                CONSTRAINT AK_InventoryNegativePolicy_Key UNIQUE (WarehouseId, ProductId),
                CONSTRAINT FK_InventoryNegativePolicy_Warehouse FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouse(Id),
                CONSTRAINT FK_InventoryNegativePolicy_Product FOREIGN KEY (ProductId) REFERENCES dbo.Product(Id)
            );
            CREATE TABLE dbo.InventoryNegativePolicyAudit (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_InventoryNegativePolicyAudit PRIMARY KEY,
                WarehouseId int NOT NULL,
                ProductId int NULL,
                PreviousAllowNegative bit NULL,
                AllowNegative bit NULL,
                Reason nvarchar(250) NOT NULL,
                ActorUserId int NOT NULL,
                ChangedAtUtc datetime2(7) NOT NULL CONSTRAINT DF_InventoryNegativePolicyAudit_ChangedAtUtc DEFAULT SYSUTCDATETIME(),
                CONSTRAINT CK_InventoryNegativePolicyAudit_Change CHECK (ActorUserId > 0 AND LEN(Reason) > 0)
            );
            """);

        Execute.Sql("""
            ALTER TABLE dbo.InventoryBalance ADD CONSTRAINT CK_InventoryBalance_Reservations CHECK (
                ReservedQuantity >= 0 AND (ReservedQuantity = 0 OR OnHandQuantity >= ReservedQuantity));
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT FK_InventoryLedger_Reservation FOREIGN KEY
                (ReservationOrderId, ReservationLineId) REFERENCES dbo.InventoryReservation(OrderId, LineId);
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT CK_InventoryLedger_Reservation CHECK (
                (ReservationOrderId IS NULL AND ReservationLineId IS NULL) OR
                (ReservationOrderId IS NOT NULL AND ReservationLineId IS NOT NULL AND QuantityDelta < 0));
            ALTER TABLE dbo.InventoryOperation ADD CONSTRAINT CK_InventoryOperation_NegativeAdjustment CHECK (
                NegativeAdjustmentReason IS NULL OR (DocumentType = 'NegativeAdjustment' AND LEN(NegativeAdjustmentReason) > 0));
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryNegativePolicyAudit_Immutable ON dbo.InventoryNegativePolicyAudit
            INSTEAD OF UPDATE, DELETE AS
                THROW 51030, 'Inventory negative policy audit is immutable.', 1;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve reservation and policy history.");
}
