using FluentMigrator;

namespace MyWHMS.Migrations.DefaultDB;

[DefaultDB, MigrationKey(20261207_1800)]
public sealed class DefaultDB_20261207_1800_StockCounts : Migration
{
    public override void Up()
    {
        Execute.Sql("""
            CREATE TABLE dbo.StockCount (
                Id bigint IDENTITY NOT NULL CONSTRAINT PK_StockCount PRIMARY KEY,
                Number nvarchar(50) NOT NULL CONSTRAINT AK_StockCount_Number UNIQUE,
                WarehouseId int NOT NULL CONSTRAINT FK_StockCount_Warehouse REFERENCES dbo.Warehouse(Id),
                DocumentDate date NOT NULL,
                State tinyint NOT NULL,
                Revision bigint NOT NULL,
                ConfirmedCurrency char(3) NULL,
                VarianceDocumentId bigint NULL CONSTRAINT FK_StockCount_Variance REFERENCES dbo.InventoryDocument(Id),
                CONSTRAINT CK_StockCount_Revision CHECK (Revision > 0),
                CONSTRAINT CK_StockCount_State CHECK (
                    (State = 1 AND ConfirmedCurrency IS NULL AND VarianceDocumentId IS NULL)
                    OR (State = 2 AND ConfirmedCurrency IS NOT NULL AND VarianceDocumentId IS NULL)
                    OR (State = 3 AND ConfirmedCurrency IS NOT NULL)
                    OR (State = 4 AND VarianceDocumentId IS NULL)
                    OR (State = 5 AND ConfirmedCurrency IS NOT NULL AND VarianceDocumentId IS NOT NULL))
            );
            CREATE INDEX IX_StockCount_Warehouse ON dbo.StockCount(WarehouseId, Id);
            CREATE UNIQUE INDEX UX_StockCount_Variance ON dbo.StockCount(VarianceDocumentId) WHERE VarianceDocumentId IS NOT NULL;

            CREATE TABLE dbo.StockCountLine (
                CountId bigint NOT NULL CONSTRAINT FK_StockCountLine_Count REFERENCES dbo.StockCount(Id),
                LineId bigint NOT NULL,
                ProductId int NOT NULL CONSTRAINT FK_StockCountLine_Product REFERENCES dbo.Product(Id),
                UnitMeasureId int NOT NULL CONSTRAINT FK_StockCountLine_Unit REFERENCES dbo.UnitMeasure(Id),
                CountedQuantity decimal(19,6) NOT NULL,
                BaseUnitCost decimal(19,6) NULL,
                SnapshotBaseUnitMeasureId int NULL CONSTRAINT FK_StockCountLine_BaseUnit REFERENCES dbo.UnitMeasure(Id),
                SnapshotFactor decimal(19,9) NULL,
                SnapshotBaseQuantity decimal(19,6) NULL,
                SnapshotOnHandQuantity decimal(19,6) NULL,
                SnapshotInventoryValue decimal(28,6) NULL,
                SnapshotLedgerId bigint NULL,
                SnapshotAcquisitionAmount decimal(28,6) NULL,
                CONSTRAINT PK_StockCountLine PRIMARY KEY (CountId, LineId),
                CONSTRAINT AK_StockCountLine_Product UNIQUE (CountId, ProductId),
                CONSTRAINT CK_StockCountLine_Inputs CHECK (LineId > 0 AND CountedQuantity >= 0 AND (BaseUnitCost IS NULL OR BaseUnitCost >= 0)),
                CONSTRAINT CK_StockCountLine_Snapshot CHECK (
                    (SnapshotBaseUnitMeasureId IS NULL AND SnapshotFactor IS NULL AND SnapshotBaseQuantity IS NULL
                        AND SnapshotOnHandQuantity IS NULL AND SnapshotInventoryValue IS NULL AND SnapshotLedgerId IS NULL
                        AND SnapshotAcquisitionAmount IS NULL)
                    OR (SnapshotBaseUnitMeasureId IS NOT NULL AND SnapshotFactor IS NOT NULL AND SnapshotFactor > 0
                        AND SnapshotBaseQuantity IS NOT NULL AND SnapshotBaseQuantity >= 0
                        AND SnapshotOnHandQuantity IS NOT NULL AND SnapshotOnHandQuantity >= 0
                        AND SnapshotInventoryValue IS NOT NULL AND SnapshotInventoryValue >= 0
                        AND SnapshotLedgerId IS NOT NULL AND SnapshotLedgerId >= 0
                        AND (SnapshotOnHandQuantity > 0 OR SnapshotInventoryValue = 0)
                        AND ((SnapshotBaseQuantity <= SnapshotOnHandQuantity AND SnapshotAcquisitionAmount IS NULL)
                            OR (SnapshotBaseQuantity > SnapshotOnHandQuantity AND SnapshotAcquisitionAmount IS NOT NULL
                                AND SnapshotAcquisitionAmount >= 0 AND (SnapshotOnHandQuantity > 0 OR BaseUnitCost IS NOT NULL)))))
            );
            CREATE INDEX IX_StockCountLine_Product ON dbo.StockCountLine(ProductId, CountId);

            CREATE TABLE dbo.StockCountAudit (
                CountId bigint NOT NULL CONSTRAINT FK_StockCountAudit_Count REFERENCES dbo.StockCount(Id),
                Revision bigint NOT NULL,
                InputRevision bigint NULL,
                Action varchar(10) COLLATE Latin1_General_100_BIN2 NOT NULL,
                ResultingState tinyint NOT NULL,
                ActorUserId int NOT NULL,
                OccurredAtUtc datetime2(7) NOT NULL,
                OperationId uniqueidentifier NULL,
                ReversalReason nvarchar(250) NULL,
                BusinessDate date NULL,
                VarianceDocumentId bigint NULL CONSTRAINT FK_StockCountAudit_Variance REFERENCES dbo.InventoryDocument(Id),
                CONSTRAINT PK_StockCountAudit PRIMARY KEY (CountId, Revision),
                CONSTRAINT CK_StockCountAudit_Actor CHECK (ActorUserId > 0),
                CONSTRAINT CK_StockCountAudit_Revision CHECK ((Action = 'Create' AND Revision = 1 AND InputRevision IS NULL)
                    OR (Action <> 'Create' AND InputRevision IS NOT NULL AND InputRevision > 0 AND Revision - InputRevision = 1)),
                CONSTRAINT CK_StockCountAudit_Facts CHECK (
                    (Action IN ('Create', 'Update', 'Confirm', 'Cancel')
                        AND ResultingState = CASE Action WHEN 'Confirm' THEN 2 WHEN 'Cancel' THEN 4 ELSE 1 END
                        AND OperationId IS NULL AND BusinessDate IS NULL AND VarianceDocumentId IS NULL AND ReversalReason IS NULL)
                    OR (Action = 'Post' AND ResultingState = 3 AND OperationId IS NOT NULL AND BusinessDate IS NOT NULL
                        AND ReversalReason IS NULL)
                    OR (Action = 'Reverse' AND ResultingState = 5 AND OperationId IS NOT NULL AND BusinessDate IS NOT NULL
                        AND VarianceDocumentId IS NOT NULL AND ReversalReason IS NOT NULL AND LEN(ReversalReason) > 0)),
                CONSTRAINT CK_StockCountAudit_Operation CHECK (OperationId IS NULL OR OperationId <> '00000000-0000-0000-0000-000000000000')
            );
            CREATE UNIQUE INDEX UX_StockCountAudit_Operation ON dbo.StockCountAudit(OperationId) WHERE OperationId IS NOT NULL;

            INSERT dbo.NumberSequence (SequenceKey, Prefix, LastValue) VALUES ('StockCount', 'CNT', 0);
            """);

        CreateLifecycleGuard();
        CreateLineGuard();
        CreateAuditGuard();
        CreateVarianceGuards();
    }

    private void CreateLifecycleGuard()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockCount_Lifecycle ON dbo.StockCount AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted AS prior LEFT JOIN inserted AS counted ON counted.Id = prior.Id WHERE counted.Id IS NULL)
                    OR EXISTS (
                        SELECT 1 FROM inserted AS counted LEFT JOIN deleted AS prior ON prior.Id = counted.Id
                        WHERE (prior.Id IS NULL AND (counted.State <> 1 OR counted.Revision <> 1))
                            OR (prior.Id IS NOT NULL AND (
                                ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockCount:', counted.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                                OR counted.Revision - prior.Revision <> 1
                                OR CONVERT(varbinary(100), counted.Number) <> CONVERT(varbinary(100), prior.Number)
                                OR NOT ((prior.State = 1 AND counted.State IN (1, 2, 4))
                                    OR (prior.State = 2 AND counted.State IN (3, 4))
                                    OR (prior.State = 3 AND counted.State = 5 AND prior.VarianceDocumentId IS NOT NULL))
                                OR (counted.State <> 1 AND (counted.WarehouseId <> prior.WarehouseId OR counted.DocumentDate <> prior.DocumentDate))
                                OR (counted.State <> 2 AND EXISTS (SELECT counted.ConfirmedCurrency EXCEPT SELECT prior.ConfirmedCurrency))
                                OR (counted.State = 5 AND EXISTS (SELECT counted.VarianceDocumentId EXCEPT SELECT prior.VarianceDocumentId))
                                OR NOT EXISTS (
                                    SELECT 1 FROM dbo.StockCountAudit AS audit WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountAudit (CountId, Revision)))
                                    WHERE audit.CountId = counted.Id AND audit.Revision = counted.Revision AND audit.InputRevision = prior.Revision
                                        AND audit.ResultingState = counted.State
                                        AND NOT EXISTS (SELECT audit.VarianceDocumentId EXCEPT SELECT counted.VarianceDocumentId))
                                OR NOT EXISTS (SELECT 1 FROM dbo.StockCountLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                                    WHERE CountId = counted.Id)
                                OR (prior.State = 1 AND counted.State IN (1, 4) AND EXISTS (
                                    SELECT 1 FROM dbo.StockCountLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                                    WHERE CountId = counted.Id AND SnapshotBaseUnitMeasureId IS NOT NULL))
                            ))
                    ) THROW 51800, 'Invalid stock count lifecycle, immutable facts, or lifecycle audit.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 2)
                    AND EXISTS (
                        SELECT 1 FROM inserted AS counted
                        JOIN dbo.StockCountLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                            ON line.CountId = counted.Id
                        JOIN dbo.Product AS product WITH (READCOMMITTEDLOCK) ON product.Id = line.ProductId
                        LEFT JOIN dbo.ProductUnitConversion AS conversion WITH (READCOMMITTEDLOCK,
                            FORCESEEK (UX_ProductUnitConversion_ProductId_UnitMeasureId (ProductId, UnitMeasureId)))
                            ON conversion.ProductId = line.ProductId AND conversion.UnitMeasureId = line.UnitMeasureId
                        LEFT JOIN dbo.InventoryBalance AS balance WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryBalance (WarehouseId, ProductId)))
                            ON balance.WarehouseId = counted.WarehouseId AND balance.ProductId = line.ProductId
                        OUTER APPLY (
                            SELECT TOP (1) Id FROM dbo.InventoryLedger WITH (READCOMMITTEDLOCK, FORCESEEK (IX_InventoryLedger_StockKey (WarehouseId, ProductId)))
                            WHERE WarehouseId = counted.WarehouseId AND ProductId = line.ProductId ORDER BY Id DESC
                        ) AS latest
                        WHERE counted.State = 2 AND (
                            NOT EXISTS (SELECT 1 FROM dbo.CompanySettings WITH (READCOMMITTEDLOCK)
                                WHERE Id = 1 AND BaseCurrency = counted.ConfirmedCurrency)
                            OR product.Physical <> 1 OR line.SnapshotBaseUnitMeasureId IS NULL
                            OR line.SnapshotBaseUnitMeasureId <> product.BaseUnitMeasureId
                            OR (line.UnitMeasureId = product.BaseUnitMeasureId AND line.SnapshotFactor <> 1)
                            OR (line.UnitMeasureId <> product.BaseUnitMeasureId AND (conversion.Factor IS NULL OR line.SnapshotFactor <> conversion.Factor))
                            OR CONVERT(decimal(19,0), line.CountedQuantity * 1000000) *
                                CONVERT(decimal(19,0), line.SnapshotFactor * 1000000000)
                                <> CONVERT(decimal(19,0), line.SnapshotBaseQuantity * 1000000) * 1000000000
                            OR line.SnapshotOnHandQuantity <> COALESCE(balance.OnHandQuantity, 0)
                            OR (balance.OnHandQuantity <> 0 AND balance.InventoryValue IS NULL)
                            OR line.SnapshotInventoryValue <> COALESCE(balance.InventoryValue, 0)
                            OR line.SnapshotLedgerId <> COALESCE(latest.Id, 0)
                        )
                    ) THROW 51800, 'Confirmation requires exact frozen count conversion and current valued stock without a deficit.', 1;

                IF EXISTS (SELECT 1 FROM inserted WHERE State = 3)
                    AND EXISTS (
                        SELECT 1 FROM inserted AS counted
                        WHERE counted.State = 3 AND (
                            (counted.VarianceDocumentId IS NULL AND EXISTS (
                                SELECT 1 FROM dbo.StockCountLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                                WHERE CountId = counted.Id AND SnapshotBaseQuantity <> SnapshotOnHandQuantity))
                            OR (counted.VarianceDocumentId IS NOT NULL AND (
                                EXISTS (
                                    SELECT line.LineId, counted.WarehouseId, line.ProductId, line.SnapshotBaseUnitMeasureId,
                                        line.SnapshotBaseQuantity - line.SnapshotOnHandQuantity, line.SnapshotAcquisitionAmount
                                    FROM dbo.StockCountLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                                    WHERE line.CountId = counted.Id AND line.SnapshotBaseQuantity <> line.SnapshotOnHandQuantity
                                    EXCEPT
                                    SELECT line.LineId, line.WarehouseId, line.ProductId, line.SnapshotBaseUnitMeasureId,
                                        effect.QuantityDelta, effect.AcquisitionAmount
                                    FROM dbo.InventoryDocumentLine AS line WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocumentLine (DocumentId)))
                                    JOIN dbo.InventoryDocumentCountVariance AS effect WITH (READCOMMITTEDLOCK,
                                        FORCESEEK (PK_InventoryDocumentCountVariance (DocumentId, LineId)))
                                        ON effect.DocumentId = line.DocumentId AND effect.LineId = line.LineId
                                    WHERE line.DocumentId = counted.VarianceDocumentId)
                                OR (SELECT COUNT_BIG(*) FROM dbo.StockCountLine WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountLine (CountId)))
                                        WHERE CountId = counted.Id AND SnapshotBaseQuantity <> SnapshotOnHandQuantity)
                                    <> (SELECT COUNT_BIG(*) FROM dbo.InventoryDocumentCountVariance WITH (READCOMMITTEDLOCK,
                                            FORCESEEK (PK_InventoryDocumentCountVariance (DocumentId)))
                                        WHERE DocumentId = counted.VarianceDocumentId)
                            ))
                        )
                    ) THROW 51800, 'Posting must bind exactly the frozen nonzero count variances.', 1;
            END;
            """);
    }

    private void CreateLineGuard()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockCountLine_Frozen ON dbo.StockCountLine AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM (SELECT CountId FROM inserted UNION SELECT CountId FROM deleted) AS changed
                    JOIN dbo.StockCount AS counted WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCount (Id))) ON counted.Id = changed.CountId
                    WHERE counted.State <> 1
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockCount:', counted.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                ) THROW 51801, 'Only the stock count workflow may change draft count lines or seal count snapshots.', 1;
            END;
            """);
    }

    private void CreateAuditGuard()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockCountAudit_Binding ON dbo.StockCountAudit AFTER INSERT, UPDATE, DELETE AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (SELECT 1 FROM deleted) OR EXISTS (
                    SELECT 1 FROM inserted AS entry
                    JOIN dbo.StockCount AS counted WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCount (Id))) ON counted.Id = entry.CountId
                    WHERE ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockCount:', counted.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                        OR NOT EXISTS (
                            SELECT 1 WHERE (entry.Action = 'Create' AND counted.State = 1 AND counted.Revision = 1)
                                OR (entry.InputRevision = counted.Revision AND EXISTS (
                                        SELECT 1 FROM dbo.StockCountAudit WITH (READCOMMITTEDLOCK, FORCESEEK (PK_StockCountAudit (CountId, Revision)))
                                        WHERE CountId = counted.Id AND Revision = counted.Revision)
                                    AND ((entry.Action IN ('Update', 'Confirm') AND counted.State = 1)
                                        OR (entry.Action = 'Cancel' AND counted.State IN (1, 2))
                                        OR (entry.Action = 'Post' AND counted.State = 2)
                                        OR (entry.Action = 'Reverse' AND counted.State = 3 AND counted.VarianceDocumentId = entry.VarianceDocumentId))))
                        OR (entry.OperationId IS NOT NULL AND ISNULL(APPLOCK_MODE('public',
                            CONCAT('Inventory:Operation:', LOWER(CONVERT(varchar(36), entry.OperationId))), 'Transaction'), 'NoLock') <> 'Exclusive')
                        OR (entry.OperationId IS NOT NULL AND entry.VarianceDocumentId IS NULL AND EXISTS (
                            SELECT 1 FROM dbo.InventoryOperation WITH (READCOMMITTEDLOCK) WHERE OperationId = entry.OperationId))
                        OR (entry.VarianceDocumentId IS NOT NULL AND NOT EXISTS (
                            SELECT 1 FROM dbo.InventoryDocument AS variance WITH (READCOMMITTEDLOCK, FORCESEEK (PK_InventoryDocument (Id)))
                            JOIN dbo.InventoryOperation AS operation WITH (READCOMMITTEDLOCK) ON operation.OperationId = entry.OperationId
                            WHERE variance.Id = entry.VarianceDocumentId AND variance.DocumentType = 'StockCountVariance'
                                AND variance.DocumentDate = counted.DocumentDate AND variance.ConfirmedCurrency = counted.ConfirmedCurrency
                                AND operation.DocumentId = variance.Id AND operation.SourceNamespace = 1 AND operation.BusinessDate = entry.BusinessDate
                                AND ((entry.Action = 'Post' AND variance.State = 3 AND variance.PostedOperationId = operation.OperationId
                                        AND operation.ReversesOperationId IS NULL)
                                    OR (entry.Action = 'Reverse' AND variance.State = 5 AND variance.ReversalOperationId = operation.OperationId
                                        AND operation.ReversesOperationId = variance.PostedOperationId
                                        AND CONVERT(varbinary(500), operation.ReversalReason) = CONVERT(varbinary(500), entry.ReversalReason)))))
                ) THROW 51802, 'A count audit must immutably bind its count transition and any stock operation.', 1;
            END;
            """);
    }

    private void CreateVarianceGuards()
    {
        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockCount_VarianceDocument ON dbo.InventoryDocument AFTER UPDATE AS
            BEGIN
                SET NOCOUNT ON;

                IF NOT EXISTS (SELECT 1 FROM inserted WHERE DocumentType = 'StockCountVariance')
                    AND NOT EXISTS (SELECT 1 FROM deleted WHERE DocumentType = 'StockCountVariance')
                    RETURN;

                IF EXISTS (
                    SELECT 1 FROM inserted AS variance
                    JOIN dbo.StockCount AS counted WITH (READCOMMITTEDLOCK, FORCESEEK (UX_StockCount_Variance (VarianceDocumentId)))
                        ON counted.VarianceDocumentId = variance.Id AND counted.VarianceDocumentId IS NOT NULL
                    WHERE counted.State <> 3 OR variance.State <> 5 OR variance.DocumentType <> 'StockCountVariance'
                        OR ISNULL(APPLOCK_MODE('public', CONCAT('Inventory:StockCount:', counted.Id), 'Transaction'), 'NoLock') <> 'Exclusive'
                ) THROW 51803, 'Only the stock count workflow may reverse a linked count variance.', 1;
            END;
            """);

        Execute.Sql("""
            CREATE TRIGGER dbo.TR_StockCount_OperationId ON dbo.InventoryOperation AFTER INSERT AS
            BEGIN
                SET NOCOUNT ON;

                IF EXISTS (
                    SELECT 1 FROM inserted AS operation
                    JOIN dbo.StockCountAudit AS audit WITH (READCOMMITTEDLOCK, FORCESEEK (UX_StockCountAudit_Operation (OperationId)))
                        ON audit.OperationId = operation.OperationId AND audit.OperationId IS NOT NULL
                    WHERE audit.VarianceDocumentId IS NULL
                ) THROW 51804, 'A stock operation cannot reuse an audit-only stock count operation ID.', 1;
            END;
            """);
    }

    public override void Down() => throw new NotSupportedException("Use a forward migration to preserve stock count history.");
}
