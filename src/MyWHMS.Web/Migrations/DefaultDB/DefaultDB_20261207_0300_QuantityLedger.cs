using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_0300)]
public sealed class DefaultDB_20261207_0300_QuantityLedger : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            ALTER TABLE dbo.Product ADD CONSTRAINT AK_Product_InventoryIdentity
                UNIQUE (Id, BaseUnitMeasureId, Physical);
            ALTER TABLE dbo.CompanySettings ADD CONSTRAINT AK_CompanySettings_Currency
                UNIQUE (Id, BaseCurrency);

            CREATE TABLE dbo.InventoryOperation (
                OperationId uniqueidentifier NOT NULL CONSTRAINT PK_InventoryOperation PRIMARY KEY,
                DocumentType varchar(40) COLLATE Latin1_General_100_BIN2 NOT NULL,
                DocumentId bigint NOT NULL,
                BusinessDate date NOT NULL,
                PostedAtUtc datetime2(7) NOT NULL CONSTRAINT DF_InventoryOperation_PostedAtUtc DEFAULT SYSUTCDATETIME(),
                CompanySettingsId int NOT NULL CONSTRAINT DF_InventoryOperation_CompanySettingsId DEFAULT 1,
                BaseCurrency char(3) NOT NULL,
                CONSTRAINT AK_InventoryOperation_Document UNIQUE (DocumentType, DocumentId),
                CONSTRAINT CK_InventoryOperation_Document CHECK (DocumentType <> '' AND DocumentId > 0),
                CONSTRAINT CK_InventoryOperation_CompanySettingsId CHECK (CompanySettingsId = 1),
                CONSTRAINT FK_InventoryOperation_CompanySettings FOREIGN KEY (CompanySettingsId, BaseCurrency)
                    REFERENCES dbo.CompanySettings (Id, BaseCurrency)
            );

            CREATE TABLE dbo.InventoryLedger (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_InventoryLedger PRIMARY KEY,
                OperationId uniqueidentifier NOT NULL,
                LineId bigint NOT NULL,
                WarehouseId int NOT NULL,
                ProductId int NOT NULL,
                BaseUnitMeasureId int NOT NULL,
                Physical bit NOT NULL CONSTRAINT DF_InventoryLedger_Physical DEFAULT 1,
                QuantityDelta decimal(19,6) NOT NULL,
                CONSTRAINT AK_InventoryLedger_OperationLine UNIQUE (OperationId, LineId),
                CONSTRAINT CK_InventoryLedger_Movement CHECK (LineId > 0 AND QuantityDelta <> 0 AND Physical = 1),
                CONSTRAINT FK_InventoryLedger_Operation FOREIGN KEY (OperationId) REFERENCES dbo.InventoryOperation (OperationId),
                CONSTRAINT FK_InventoryLedger_Warehouse FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouse (Id),
                CONSTRAINT FK_InventoryLedger_Product FOREIGN KEY (ProductId, BaseUnitMeasureId, Physical)
                    REFERENCES dbo.Product (Id, BaseUnitMeasureId, Physical)
            );
            CREATE INDEX IX_InventoryLedger_ProductId ON dbo.InventoryLedger (ProductId);

            CREATE TABLE dbo.InventoryBalance (
                WarehouseId int NOT NULL,
                ProductId int NOT NULL,
                BaseUnitMeasureId int NOT NULL,
                Physical bit NOT NULL CONSTRAINT DF_InventoryBalance_Physical DEFAULT 1,
                OnHandQuantity decimal(19,6) NOT NULL,
                CONSTRAINT PK_InventoryBalance PRIMARY KEY (WarehouseId, ProductId),
                CONSTRAINT CK_InventoryBalance_Physical CHECK (Physical = 1),
                CONSTRAINT CK_InventoryBalance_OnHand CHECK (OnHandQuantity >= 0),
                CONSTRAINT FK_InventoryBalance_Warehouse FOREIGN KEY (WarehouseId) REFERENCES dbo.Warehouse (Id),
                CONSTRAINT FK_InventoryBalance_Product FOREIGN KEY (ProductId, BaseUnitMeasureId, Physical)
                    REFERENCES dbo.Product (Id, BaseUnitMeasureId, Physical)
            );
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryOperation_Immutable ON dbo.InventoryOperation
            INSTEAD OF UPDATE, DELETE AS
                THROW 51030, 'Inventory operations are immutable.', 1;
            """);
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_InventoryLedger_Immutable ON dbo.InventoryLedger
            INSTEAD OF UPDATE, DELETE AS
                THROW 51030, 'Inventory ledger entries are immutable.', 1;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve inventory history.");
}
