using System.Data;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using static InventoryFixture;

internal static class InventoryBindingContracts
{
    private const string Username = "inventory-binding-fixture";
    private const string Reason = "Correct the verified receipt";
    private static readonly Guid PostId = Guid.Parse("b95ca749-b892-4668-a380-4707f1baaf15");
    private static readonly Guid ReverseId = Guid.Parse("c6ded30f-46d4-4584-bcbf-fe88af187091");

    internal static void Run(string connectionString, bool baseline)
    {
        using var observer = OpenConnection(connectionString);
        Check("F13-01 lifecycle and ledger triggers and inventory constraints are enabled", Execute(observer, """
            SELECT CASE WHEN
                (SELECT COUNT(*) FROM sys.triggers WHERE is_disabled=0 AND name IN
                    ('TR_InventoryDocument_Lifecycle', 'TR_InventoryDocumentLine_Frozen', 'TR_InventoryLedger_Immutable',
                     'TR_InventoryLedger_BoundDocument', 'TR_InventoryOperation_Immutable'))=5
                AND NOT EXISTS (
                    SELECT 1 FROM sys.check_constraints WHERE (is_disabled=1 OR is_not_trusted=1)
                        AND OBJECT_NAME(parent_object_id) IN ('InventoryDocument', 'InventoryDocumentLine', 'InventoryOperation', 'InventoryLedger')
                )
                AND NOT EXISTS (
                    SELECT 1 FROM sys.foreign_keys WHERE (is_disabled=1 OR is_not_trusted=1)
                        AND OBJECT_NAME(parent_object_id) IN ('InventoryDocument', 'InventoryDocumentLine', 'InventoryOperation', 'InventoryLedger')
                )
            THEN 1 ELSE 0 END;
            """) is 1);
        var warehouse = CreateWarehouse(observer, "F13 binding warehouse");
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('F13 base');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('F13 binding');")!;
        var user = CreateUser(observer, Username);
        AddGrant(observer, user, warehouse);
        var documents = Documents(user);
        var target = Confirm("F13-TARGET");
        var source = Confirm("F13-ORIGINAL");
        var posted = Commit(work => documents.Post(work, source.Id, source.Revision, PostId));
        var original = (long)Execute(observer, "SELECT Id FROM dbo.InventoryLedger WHERE OperationId=@post;", ("@post", PostId))!;

        ProbePosting("receipt UnitCost 4 with acquisition cost 3", 4m, null);
        ProbePosting("non-reversal movement referencing an unrelated ledger row", 3m, original);
        ProbeReversal("null reversal document date", null);
        ProbeReversal("reversal document date different from business date", "20261206");

        var draft = Commit(work => documents.Create(work, Draft("F13-CANCEL")));
        Probe("Draft cancellation with a staged snapshot", draft, (connection, _) => Execute(connection, """
            UPDATE dbo.InventoryDocumentLine SET SnapshotBaseUnitMeasureId=UnitMeasureId, SnapshotFactor=1, SnapshotBaseQuantity=2
                WHERE DocumentId=@id;
            """, ("@id", draft.Id)), (connection, _) => Execute(connection, """
            UPDATE dbo.InventoryDocument SET State=4, Revision=Revision+1 WHERE Id=@id;
            """, ("@id", draft.Id)), (connection, _) => Execute(connection, """
            SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId=doc.Id
            WHERE doc.Id=@id AND doc.State=4 AND doc.Revision=2 AND doc.ConfirmedCurrency IS NULL AND line.SnapshotBaseQuantity=2;
            """, ("@id", draft.Id)) is 1);

        var cancelled = Commit(work => documents.Cancel(work, draft.Id, draft.Revision));
        Check("F13-01 valid Draft cancellation persists without snapshots", cancelled is
            { State: InventoryDocumentState.Cancelled, Revision: 2 } && HasNoSnapshots(draft.Id));
        var reversed = Commit(work => documents.Reverse(work, posted.Id, posted.Revision, ReverseId, Reason));
        Check("F13-01 valid reversal still binds its original movement and current business date",
            reversed is { State: InventoryDocumentState.Reversed, Revision: 4 } && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryOperation AS reversal JOIN dbo.InventoryLedger AS line ON line.OperationId=reversal.OperationId
                WHERE reversal.OperationId=@reverse AND reversal.ReversesOperationId=@post AND reversal.DocumentDate=reversal.BusinessDate
                    AND line.ReversesLedgerId=@original AND line.QuantityDelta=-2 AND line.ValueDelta=-6;
                """, ("@reverse", ReverseId), ("@post", PostId), ("@original", original)) is 1);

        InventoryDocumentDraft Draft(string product) => new("GoodsReceive", new(2026, 12, 6),
            [new(1, warehouse, CreateProduct(observer, product, unit, group), unit, 2m, AcquisitionUnitCost: 3m)]);

        InventoryDocumentResult Confirm(string product)
        {
            var draft = Commit(work => documents.Create(work, Draft(product)));
            return Commit(work => documents.Confirm(work, draft.Id, draft.Revision));
        }

        T Commit<T>(Func<IUnitOfWork, T> run)
        {
            using var connection = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(connection);
            var result = run(work);
            work.Commit();
            return result;
        }

        void ProbePosting(string name, decimal unitCost, long? reverses) => Probe(name, target,
            (connection, operation) => Execute(connection, """
                INSERT dbo.InventoryOperation (OperationId, SourceNamespace, DocumentType, DocumentId, BusinessDate, DocumentDate, BaseCurrency)
                SELECT @op, 1, DocumentType, Id, '20261207', DocumentDate, ConfirmedCurrency FROM dbo.InventoryDocument WHERE Id=@id;
                INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta,
                    AcquisitionUnitCost, UnitCost, ValueDelta, ReversesLedgerId)
                SELECT @op, LineId, WarehouseId, ProductId, SnapshotBaseUnitMeasureId, 2, 3, @cost, 6, @reverses
                FROM dbo.InventoryDocumentLine WHERE DocumentId=@id;
                """, ("@op", operation), ("@id", target.Id), ("@cost", unitCost), ("@reverses", reverses)),
            (connection, operation) => Execute(connection, """
                UPDATE dbo.InventoryDocument SET State=3, Revision=Revision+1, PostedOperationId=@op WHERE Id=@id;
                """, ("@op", operation), ("@id", target.Id)),
            (connection, operation) => Execute(connection, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryLedger AS line ON line.OperationId=doc.PostedOperationId
                WHERE doc.Id=@id AND doc.State=3 AND doc.Revision=3 AND line.OperationId=@op AND line.UnitCost=@cost
                    AND ISNULL(line.ReversesLedgerId,0)=ISNULL(@reverses,0) AND line.QuantityDelta=2 AND line.ValueDelta=6;
                """, ("@id", target.Id), ("@op", operation), ("@cost", unitCost), ("@reverses", reverses)) is 1);

        void ProbeReversal(string name, string? date) => Probe(name, posted,
            (connection, operation) => Execute(connection, """
                INSERT dbo.InventoryOperation (OperationId, SourceNamespace, DocumentType, DocumentId, BusinessDate, DocumentDate,
                    BaseCurrency, ReversesOperationId, ReversalReason)
                SELECT @op, 1, 'InventoryReversal', Id, '20261207', CONVERT(date,@date,112),
                    ConfirmedCurrency, PostedOperationId, @reason FROM dbo.InventoryDocument WHERE Id=@id;
                INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
                    QuantityDelta, UnitCost, ValueDelta, ReversesLedgerId)
                SELECT @op, LineId, WarehouseId, ProductId, BaseUnitMeasureId, -QuantityDelta, UnitCost, -ValueDelta, Id
                FROM dbo.InventoryLedger WHERE Id=@original;
                """, ("@op", operation), ("@date", date), ("@reason", Reason), ("@id", posted.Id), ("@original", original)),
            (connection, operation) => Execute(connection, """
                UPDATE dbo.InventoryDocument SET State=5, Revision=Revision+1, ReversalOperationId=@op WHERE Id=@id;
                """, ("@op", operation), ("@id", posted.Id)),
            (connection, operation) => Execute(connection, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryOperation AS reversal ON reversal.OperationId=doc.ReversalOperationId
                JOIN dbo.InventoryLedger AS line ON line.OperationId=reversal.OperationId
                WHERE doc.Id=@id AND doc.State=5 AND doc.Revision=4 AND reversal.OperationId=@op
                    AND (reversal.DocumentDate IS NULL OR reversal.DocumentDate<>reversal.BusinessDate)
                    AND line.ReversesLedgerId=@original AND line.QuantityDelta=-2 AND line.ValueDelta=-6;
                """, ("@id", posted.Id), ("@op", operation), ("@original", original)) is 1);

        void Probe(string name, InventoryDocumentResult document, Action<IDbConnection, Guid> stage,
            Action<IDbConnection, Guid> bind, Func<IDbConnection, Guid, bool> observe)
        {
            var operation = Guid.NewGuid();
            using (var connection = OpenConnection(connectionString))
            using (var work = BusinessUnitOfWork.Begin(connection))
            {
                stage(connection, operation);
                if (baseline)
                {
                    bind(connection, operation);
                    Check($"F13-01 0700 binds {name} with constraints and triggers enabled", observe(connection, operation));
                }
                else
                    RejectSql($"F13-01 rejects binding {name}", 51080, () => bind(connection, operation));
            }
            Check($"F13-01 {name} leaves original header, snapshot and ledger intact after rollback", Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId=doc.Id
                WHERE doc.Id=@id AND doc.State=@state AND doc.Revision=@revision AND doc.ReversalOperationId IS NULL
                    AND (doc.PostedOperationId=@post OR (doc.PostedOperationId IS NULL AND @post IS NULL))
                    AND ((@state=1 AND doc.ConfirmedCurrency IS NULL AND line.SnapshotBaseQuantity IS NULL)
                        OR (@state<>1 AND doc.ConfirmedCurrency IS NOT NULL AND line.SnapshotBaseQuantity=2))
                    AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId=@op)
                    AND NOT EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE OperationId=@op)
                    AND EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE Id=@original AND QuantityDelta=2 AND UnitCost=3 AND ValueDelta=6)
                    AND NOT EXISTS (SELECT 1 FROM dbo.InventoryLedger WHERE ReversesLedgerId=@original);
                """, ("@id", document.Id), ("@state", (int)document.State), ("@revision", document.Revision),
                ("@post", document.OperationId), ("@op", operation), ("@original", original)) is 1);
        }

        bool HasNoSnapshots(long id) => Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryDocumentLine AS line ON line.DocumentId=doc.Id
            WHERE doc.Id=@id AND doc.State=4 AND doc.Revision=2 AND doc.ConfirmedCurrency IS NULL
                AND line.SnapshotBaseUnitMeasureId IS NULL AND line.SnapshotFactor IS NULL AND line.SnapshotBaseQuantity IS NULL;
            """, ("@id", id)) is 1;
    }

    internal static void ReplayAfterUpgrade(string connectionString)
    {
        using var connection = OpenConnection(connectionString);
        var user = (int)Execute(connection, "SELECT UserId FROM dbo.Users WHERE Username=@name;", ("@name", Username))!;
        var document = (long)Execute(connection, "SELECT Id FROM dbo.InventoryDocument WHERE PostedOperationId=@op;", ("@op", PostId))!;
        var documents = Documents(user);
        using var work = BusinessUnitOfWork.Begin(connection);
        Check("F13-01 a valid 0700 Post receipt replays after 0800", documents.Post(work, document, 2, PostId) is
            { State: InventoryDocumentState.Posted, Revision: 3, Replayed: true });
        Check("F13-01 a valid 0700 Reverse receipt replays after 0800", documents.Reverse(work, document, 3, ReverseId, Reason) is
            { State: InventoryDocumentState.Reversed, Revision: 4, Replayed: true });
        work.Commit();
    }

    private static InventoryDocuments Documents(int user) => new(new InventoryFixtureContext(Principal(user),
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post,
        WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Reverse));
}
