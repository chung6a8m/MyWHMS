SET NOCOUNT ON;

IF COL_LENGTH(N'dbo.InventoryOperation', N'SourceNamespace') IS NULL
    THROW 51074, 'The operation source namespace is missing.', 1;
GO

IF NOT EXISTS (
    SELECT 1 FROM sys.columns AS col
    WHERE col.object_id = OBJECT_ID(N'dbo.InventoryOperation') AND col.name = N'SourceNamespace'
        AND TYPE_NAME(col.user_type_id) = N'tinyint' AND col.is_nullable = 0
) OR NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.InventoryOperation') AND name = N'CK_InventoryOperation_SourceNamespace'
        AND is_disabled = 0 AND is_not_trusted = 0
) OR NOT EXISTS (
    SELECT 1 FROM sys.check_constraints
    WHERE parent_object_id = OBJECT_ID(N'dbo.InventoryDocument') AND name = N'CK_InventoryDocument_LifecycleRevision'
        AND is_disabled = 0 AND is_not_trusted = 0
) OR 3 <> (
    SELECT COUNT(*) FROM sys.triggers AS trig
    JOIN sys.trigger_events AS evt ON evt.object_id = trig.object_id
    WHERE trig.parent_id = OBJECT_ID(N'dbo.InventoryDocument') AND trig.name = N'TR_InventoryDocument_Lifecycle'
        AND trig.is_disabled = 0 AND evt.type_desc IN (N'INSERT', N'UPDATE', N'DELETE')
) OR NOT EXISTS (
    SELECT 1 FROM sys.triggers AS trig
    JOIN sys.trigger_events AS evt ON evt.object_id = trig.object_id
    WHERE trig.parent_id = OBJECT_ID(N'dbo.InventoryLedger') AND trig.name = N'TR_InventoryLedger_BoundDocument'
        AND trig.is_disabled = 0 AND evt.type_desc = N'INSERT'
) OR NOT EXISTS (
    SELECT 1 FROM sys.triggers AS trig
    JOIN sys.trigger_events AS evt ON evt.object_id = trig.object_id
    WHERE trig.parent_id = OBJECT_ID(N'dbo.InventoryDocument') AND trig.name = N'TR_InventoryDocument_SealFacts'
        AND trig.is_disabled = 0 AND trig.is_instead_of_trigger = 0 AND evt.type_desc = N'UPDATE'
)
    THROW 51075, 'Inventory document lifecycle or source namespace enforcement is missing.', 1;

IF EXISTS (
    SELECT 1 FROM dbo.InventoryOperation AS op
    LEFT JOIN dbo.InventoryDocument AS posted ON posted.PostedOperationId = op.OperationId
    LEFT JOIN dbo.InventoryDocument AS reversed ON reversed.ReversalOperationId = op.OperationId
    WHERE op.SourceNamespace NOT IN (0, 1)
        OR (op.SourceNamespace = 1 AND op.ReversesOperationId IS NULL AND posted.Id IS NULL)
        OR (op.SourceNamespace = 1 AND op.ReversesOperationId IS NOT NULL AND reversed.Id IS NULL)
        OR (reversed.Id IS NOT NULL AND EXISTS (
            SELECT 1 FROM dbo.InventoryOperation AS source
            WHERE source.OperationId = reversed.PostedOperationId AND source.SourceNamespace > op.SourceNamespace
        ))
)
    THROW 51076, 'A namespaced inventory operation or reversal has no matching document.', 1;

SELECT SourceNamespace, DocumentType, COUNT_BIG(*) AS Operations
FROM dbo.InventoryOperation GROUP BY SourceNamespace, DocumentType ORDER BY SourceNamespace, DocumentType;
PRINT '02R-MIG and F02-01 managed operation identities reconcile with their bound documents.';
GO
