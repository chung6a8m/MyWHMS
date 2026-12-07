using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0500)]
public sealed class DefaultDB_20261207_0500_InventoryValuation : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.InventoryOperation ADD DocumentDate date NULL;
            ALTER TABLE dbo.InventoryBalance ADD InventoryValue decimal(28,6) NULL,
                BasisQuantity decimal(19,6) NULL, BasisValue decimal(28,6) NULL;
            ALTER TABLE dbo.InventoryLedger ADD AcquisitionUnitCost decimal(19,6) NULL, OriginalLedgerId bigint NULL,
                UnitCost decimal(19,6) NULL, ValueDelta decimal(28,6) NULL,
                PriorBasisQuantity decimal(19,6) NULL, PriorBasisValue decimal(28,6) NULL;

            CREATE TABLE dbo.InventoryDeficit (
                IssueLedgerId bigint NOT NULL CONSTRAINT PK_InventoryDeficit PRIMARY KEY,
                InitialQuantity decimal(19,6) NOT NULL,
                InitialValue decimal(28,6) NOT NULL,
                RemainingQuantity decimal(19,6) NOT NULL,
                RemainingValue decimal(28,6) NOT NULL,
                CONSTRAINT FK_InventoryDeficit_Issue FOREIGN KEY (IssueLedgerId) REFERENCES dbo.InventoryLedger(Id),
                CONSTRAINT CK_InventoryDeficit_Remaining CHECK (InitialQuantity > 0 AND InitialValue >= 0
                    AND RemainingQuantity BETWEEN 0 AND InitialQuantity AND RemainingValue BETWEEN 0 AND InitialValue
                    AND (RemainingQuantity <> 0 OR RemainingValue = 0))
            );

            CREATE TABLE dbo.InventoryValueAdjustment (
                ReceiptLedgerId bigint NOT NULL,
                IssueLedgerId bigint NOT NULL,
                CoveredQuantity decimal(19,6) NOT NULL,
                ProvisionalValue decimal(28,6) NOT NULL,
                ReceiptValue decimal(28,6) NOT NULL,
                ValueDelta decimal(28,6) NOT NULL,
                CONSTRAINT PK_InventoryValueAdjustment PRIMARY KEY (ReceiptLedgerId, IssueLedgerId),
                CONSTRAINT FK_InventoryValueAdjustment_Receipt FOREIGN KEY (ReceiptLedgerId) REFERENCES dbo.InventoryLedger(Id),
                CONSTRAINT FK_InventoryValueAdjustment_Deficit FOREIGN KEY (IssueLedgerId) REFERENCES dbo.InventoryDeficit(IssueLedgerId),
                CONSTRAINT CK_InventoryValueAdjustment_Allocation CHECK (CoveredQuantity > 0 AND ProvisionalValue >= 0
                    AND ReceiptValue >= 0 AND ValueDelta = ProvisionalValue - ReceiptValue)
            );
            """);

        Execute.Sql("""
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT FK_InventoryLedger_Original FOREIGN KEY (OriginalLedgerId)
                REFERENCES dbo.InventoryLedger(Id);
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT CK_InventoryLedger_Value CHECK (
                (ValueDelta IS NULL AND UnitCost IS NULL AND AcquisitionUnitCost IS NULL AND OriginalLedgerId IS NULL) OR
                (ValueDelta IS NOT NULL AND UnitCost IS NOT NULL AND UnitCost >= 0
                    AND (ValueDelta = 0 OR SIGN(ValueDelta) = SIGN(QuantityDelta))
                    AND (AcquisitionUnitCost IS NULL OR (QuantityDelta > 0 AND AcquisitionUnitCost >= 0 AND OriginalLedgerId IS NULL))));
            ALTER TABLE dbo.InventoryLedger ADD CONSTRAINT CK_InventoryLedger_PriorBasis CHECK (
                (PriorBasisQuantity IS NULL AND PriorBasisValue IS NULL) OR
                (PriorBasisQuantity IS NOT NULL AND PriorBasisValue IS NOT NULL AND PriorBasisQuantity > 0 AND PriorBasisValue >= 0));
            ALTER TABLE dbo.InventoryBalance ADD CONSTRAINT CK_InventoryBalance_Value CHECK (
                InventoryValue IS NULL OR (OnHandQuantity = 0 AND InventoryValue = 0)
                OR (OnHandQuantity > 0 AND InventoryValue >= 0) OR (OnHandQuantity < 0 AND InventoryValue <= 0));
            ALTER TABLE dbo.InventoryBalance ADD CONSTRAINT CK_InventoryBalance_Basis CHECK (
                (BasisQuantity IS NULL AND BasisValue IS NULL) OR
                (InventoryValue IS NOT NULL AND BasisQuantity IS NOT NULL AND BasisValue IS NOT NULL AND BasisQuantity > 0 AND BasisValue >= 0));
            CREATE INDEX IX_InventoryLedger_StockKey ON dbo.InventoryLedger(WarehouseId, ProductId, Id);
            CREATE INDEX IX_InventoryLedger_Original ON dbo.InventoryLedger(OriginalLedgerId) WHERE OriginalLedgerId IS NOT NULL;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryValueAdjustment_Immutable ON dbo.InventoryValueAdjustment
            INSTEAD OF UPDATE, DELETE AS
                THROW 51030, 'Inventory value adjustments are immutable.', 1;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_CompanySettings_InventoryTimeZone ON dbo.CompanySettings AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;
                IF UPDATE(BusinessTimeZone) AND EXISTS (
                    SELECT 1 FROM inserted JOIN deleted ON deleted.Id = inserted.Id
                    WHERE DATALENGTH(inserted.BusinessTimeZone) <> DATALENGTH(deleted.BusinessTimeZone)
                       OR inserted.BusinessTimeZone COLLATE Latin1_General_100_BIN2 <>
                        deleted.BusinessTimeZone COLLATE Latin1_General_100_BIN2
                ) AND EXISTS (SELECT 1 FROM dbo.InventoryOperation)
                    THROW 51051, 'Inventory history fixes the company business time zone.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory valuation.");
}
