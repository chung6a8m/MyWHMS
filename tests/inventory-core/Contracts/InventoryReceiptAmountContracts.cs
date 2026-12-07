using System.Data;
using System.Reflection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using static InventoryFixture;

internal static class InventoryReceiptAmountContracts
{
    private const string Username = "inventory-amount-fixture";
    private const string Reason = "Correct the amount-bearing receipt";
    private static readonly Guid Original = Guid.Parse("0997432d-60ab-4a85-8643-800c55532ca0");
    private static readonly Guid Reversal = Guid.Parse("2d5daf87-12ac-4ac7-a0e8-1d0991bbaad2");

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "Amount-bearing receipt warehouse");
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Amount receipt each');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Amount receipt group');")!;
        var user = CreateUser(observer, Username);
        AddGrant(observer, user, warehouse);
        var documents = Documents(user);
        var create = AmountMethod<Func<IUnitOfWork, InventoryDocumentDraft, InventoryDocumentResult>>(documents, "CreateAmountReceipt");
        var post = PostAmountMethod(documents);
        var receipt = Confirm("AMOUNT-EXACT", 12m);
        var calls = 0;

        Func<IReadOnlyDictionary<long, decimal>> allocate = () =>
        {
            calls++;
            return new Dictionary<long, decimal> { [1] = 20m };
        };

        Reject("03A-ALLOC-02 generic document Post cannot submit an amount-mode receipt", "InvalidInventoryDocument",
            () => Commit(work => documents.Post(work, receipt.Id, receipt.Revision, Original)));
        Reject("03A-IDEMP-01 amount allocation does not run for stale input", "InventoryDocumentRevisionConflict",
            () => Commit(work => post(work, receipt.Id, receipt.Revision - 1, Original, allocate)));
        Check("03A-IDEMP-01 stale input left the allocation callback untouched", calls == 0);

        ProbeBinding("missing acquisition allocation", 1.666667m, 20m, amount: null);
        ProbeBinding("wrong gross value with a matching descriptive cost", 1.666667m, 20.000004m, amount: 20m);
        ProbeBinding("wrong descriptive unit cost with a matching gross amount", 1.666666m, 20m, amount: 20m);

        var posted = Commit(work => post(work, receipt.Id, receipt.Revision, Original, allocate));
        Check("03A-ALLOC-02 authoritative amount 20 with 12 base units, descriptive cost 1.666667 and balance value 20",
            posted.State == InventoryDocumentState.Posted && calls == 1 && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocumentReceiptAmount AS amount
                JOIN dbo.InventoryLedger AS movement ON movement.OperationId=@op AND movement.LineId=amount.LineId
                JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId=movement.WarehouseId AND balance.ProductId=movement.ProductId
                WHERE amount.DocumentId=@id AND amount.Amount=20 AND movement.QuantityDelta=12
                    AND movement.AcquisitionUnitCost IS NULL AND movement.UnitCost=1.666667 AND movement.ValueDelta=20
                    AND balance.OnHandQuantity=12 AND balance.InventoryValue=20;
                """, ("@id", receipt.Id), ("@op", Original)) is 1);

        RejectSql("03A-ALLOC-02 sealed acquisition amount rejects mutation", 51081, () => Execute(observer, """
            UPDATE dbo.InventoryDocumentReceiptAmount SET Amount=21 WHERE DocumentId=@id;
            """, ("@id", receipt.Id)));
        var replay = Commit(work => post(work, receipt.Id, receipt.Revision, Original, UnexpectedAllocation));
        Check("03A-IDEMP-01 committed amount posting replay retains the original result", replay == posted with { Replayed = true });
        Reject("03A-IDEMP-01 changing the operation ID conflicts", "InventoryReplayConflict",
            () => Commit(work => post(work, receipt.Id, receipt.Revision, Guid.NewGuid(), UnexpectedAllocation)));

        var reversed = Commit(work => documents.Reverse(work, posted.Id, posted.Revision, Reversal, Reason));
        Check("03A-REV-01 reversal compensates the original gross amount and quantity exactly",
            reversed.State == InventoryDocumentState.Reversed && Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger AS original
                JOIN dbo.InventoryLedger AS compensation ON compensation.ReversesLedgerId=original.Id
                JOIN dbo.InventoryDocumentReceiptAmount AS amount ON amount.DocumentId=@id AND amount.LineId=original.LineId
                JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId=original.WarehouseId AND balance.ProductId=original.ProductId
                WHERE original.OperationId=@op AND original.ValueDelta=20 AND amount.Amount=20
                    AND compensation.OperationId=@reverse AND compensation.QuantityDelta=-12 AND compensation.ValueDelta=-20
                    AND compensation.UnitCost=1.666667 AND balance.InventoryValue=0 AND balance.OnHandQuantity=0;
                """, ("@id", receipt.Id), ("@op", Original), ("@reverse", Reversal)) is 1);
        Check("03A-IDEMP-01 replay after reversal returns the original Posted result",
            Commit(work => post(work, receipt.Id, receipt.Revision, Original, UnexpectedAllocation)) == replay);

        AssertCost("zero", 1m, 0m, 0m);
        AssertCost("tie to lower even", 2m, 0.000001m, 0m);
        AssertCost("tie to upper even", 2m, 0.000003m, 0.000002m);

        var rejected = Confirm("AMOUNT-BOUNDS", 0.000001m);
        var rejectedOperation = Guid.NewGuid();
        Reject("03A-ALLOC-03 amount beyond decimal(28,6) rejects", "InvalidQuantityPost",
            () => Commit(work => post(work, rejected.Id, rejected.Revision, rejectedOperation,
                () => new Dictionary<long, decimal> { [1] = 10000000000000000000000m })));
        Reject("03A-ALLOC-03 excess amount scale rejects without SQL rounding", "InvalidQuantityPost",
            () => Commit(work => post(work, rejected.Id, rejected.Revision, rejectedOperation,
                () => new Dictionary<long, decimal> { [1] = 0.0000001m })));
        Reject("03A-ALLOC-03 descriptive unit cost overflow rolls back the allocation", "InventoryValuationOverflow",
            () => Commit(work => post(work, rejected.Id, rejected.Revision, rejectedOperation,
                () => new Dictionary<long, decimal> { [1] = 10000000m })));
        AssertUnchanged(rejected.Id, rejectedOperation, "failed amount-bearing post");
        VerifyDeficitSettlement();
        VerifyFailureAtSeal();

        InventoryDocumentResult Confirm(string number, decimal quantity)
        {
            var product = CreateProduct(observer, number, unit, group);
            var draft = Commit(work => create(work, new("GoodsReceive", new(2026, 12, 6), [new(1, warehouse, product, unit, quantity)])));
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

        void ProbeBinding(string description, decimal unitCost, decimal value, decimal? amount)
        {
            var operationId = Guid.NewGuid();
            using (var connection = OpenConnection(connectionString))
            using (BusinessUnitOfWork.Begin(connection))
            {
                Execute(connection, """
                    IF @amount IS NOT NULL INSERT dbo.InventoryDocumentReceiptAmount (DocumentId, LineId, Amount) VALUES (@id, 1, @amount);
                    INSERT dbo.InventoryOperation (OperationId, SourceNamespace, DocumentType, DocumentId, BusinessDate, DocumentDate, BaseCurrency)
                    SELECT @op, 1, DocumentType, Id, '20261207', DocumentDate, ConfirmedCurrency FROM dbo.InventoryDocument WHERE Id=@id;
                    INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId, QuantityDelta, UnitCost, ValueDelta)
                    SELECT @op, LineId, WarehouseId, ProductId, SnapshotBaseUnitMeasureId, SnapshotBaseQuantity, @cost, @value
                    FROM dbo.InventoryDocumentLine WHERE DocumentId=@id;
                    """, ("@id", receipt.Id), ("@op", operationId), ("@cost", unitCost), ("@value", value), ("@amount", amount));
                RejectSql("03A-ORACLE-01 SQL seal rejects " + description, 51080, () => Execute(connection, """
                    UPDATE dbo.InventoryDocument SET State=3, Revision=Revision+1, PostedOperationId=@op WHERE Id=@id;
                    """, ("@id", receipt.Id), ("@op", operationId)));
            }
            AssertUnchanged(receipt.Id, operationId, description);
        }

        void AssertCost(string name, decimal quantity, decimal amount, decimal expected)
        {
            var target = Confirm("AMOUNT-" + name, quantity);
            var operationId = Guid.NewGuid();
            Commit(work => post(work, target.Id, target.Revision, operationId, () => new Dictionary<long, decimal> { [1] = amount }));
            Check("03A-ALLOC-03 exact descriptive cost at " + name, Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId=@op AND UnitCost=@cost AND ValueDelta=@amount;
                """, ("@op", operationId), ("@cost", expected), ("@amount", amount)) is 1);
        }

        void VerifyDeficitSettlement()
        {
            var target = Confirm("AMOUNT-DEFICIT", 6m);
            var product = (int)Execute(observer, "SELECT ProductId FROM dbo.InventoryDocumentLine WHERE DocumentId=@id;", ("@id", target.Id))!;
            var policyContext = new InventoryFixtureContext(Principal(user), WarehousePermissionKeys.Post,
                WarehousePermissionKeys.ManageNegativeStock, WarehousePermissionKeys.PostNegativeStock);
            var posting = new QuantityPosting(policyContext);
            Commit(work => posting.Post(work, new(Guid.NewGuid(), "GoodsReceive", target.Id, new(2026, 12, 6),
                [new(1, warehouse, product, unit, 8m, AcquisitionUnitCost: 2m)])));
            var adjusted = Guid.NewGuid();
            Commit(work =>
            {
                new NegativeStockPolicy(policyContext).Set(work, warehouse, product, true, "Enable fixture deficit");
                return posting.Post(work, new(adjusted, "NegativeAdjustment", target.Id, new(2026, 12, 6),
                    [new(1, warehouse, product, unit, -12m)], "Exercise gross acquisition settlement"));
            });
            var received = Guid.NewGuid();
            var postedReceipt = Commit(work => post(work, target.Id, target.Revision, received,
                () => new Dictionary<long, decimal> { [1] = 10m }));
            Check("03A-REV-02 gross amount 10, provisional settlement 1.333333 and resulting value 3.333333 reconcile",
                Execute(observer, """
                    SELECT COUNT(*) FROM dbo.InventoryLedger AS receipt
                    JOIN dbo.InventoryValueAdjustment AS settlement ON settlement.ReceiptLedgerId=receipt.Id
                    JOIN dbo.InventoryLedger AS issue ON issue.Id=settlement.IssueLedgerId
                    JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId=receipt.WarehouseId AND balance.ProductId=receipt.ProductId
                    WHERE receipt.OperationId=@receipt AND issue.OperationId=@issue AND receipt.ValueDelta=10
                        AND receipt.UnitCost=1.666667 AND settlement.CoveredQuantity=4 AND settlement.ProvisionalValue=8
                        AND settlement.ReceiptValue=6.666667 AND settlement.ValueDelta=1.333333
                        AND balance.OnHandQuantity=2 AND balance.InventoryValue=3.333333;
                    """, ("@receipt", received), ("@issue", adjusted)) is 1);
            Reject("03A-REV-02 amount-bearing receipt cannot reverse a deficit settlement", "InventoryReversalWouldCreateDeficit",
                () => Commit(work => documents.Reverse(work, target.Id, postedReceipt.Revision, Guid.NewGuid(), Reason)));
        }

        void VerifyFailureAtSeal()
        {
            var target = Confirm("AMOUNT-FAULT", 2m);
            var operationId = Guid.NewGuid();
            IReadOnlyDictionary<long, decimal> Allocation() => new Dictionary<long, decimal> { [1] = 4m };
            using (var connection = OpenConnection(connectionString))
            using (var work = BusinessUnitOfWork.Begin(connection))
            {
                Execute(connection, """
                    CREATE TRIGGER dbo.TR_Test_RejectAmountSeal ON dbo.InventoryDocument AFTER UPDATE AS
                    BEGIN
                        IF EXISTS (
                            SELECT 1 FROM inserted AS doc
                            JOIN dbo.InventoryDocumentReceiptAmount AS acquisition ON acquisition.DocumentId=doc.Id
                            JOIN dbo.InventoryLedger AS movement ON movement.OperationId=doc.PostedOperationId AND movement.LineId=acquisition.LineId
                            JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId=movement.WarehouseId AND balance.ProductId=movement.ProductId
                            WHERE doc.State=3 AND acquisition.Amount=4 AND movement.ValueDelta=4 AND balance.InventoryValue=4
                        ) THROW 51089, 'Amount and inventory are staged before the receipt transaction fails.', 1;
                    END;
                    """);
                RejectSql("03A-TXN-01 inject failure after acquisition, ledger and balance are staged", 51089,
                    () => post(work, target.Id, target.Revision, operationId, Allocation));
            }
            AssertUnchanged(target.Id, operationId, "receipt seal failure");
            Check("03A-TXN-01 an independent connection sees no leaked stock balance after the failure",
                Execute(observer, """
                    SELECT COUNT(*) FROM dbo.InventoryDocumentLine AS line
                    JOIN dbo.InventoryBalance AS balance ON balance.WarehouseId=line.WarehouseId AND balance.ProductId=line.ProductId
                    WHERE line.DocumentId=@id;
                    """, ("@id", target.Id)) is 0);
            Check("03A-TXN-01 the same post identity succeeds after rollback",
                Commit(work => post(work, target.Id, target.Revision, operationId, Allocation)) is { Revision: 3, Replayed: false });
        }

        void AssertUnchanged(long id, Guid operation, string label) => Check("03A-TXN-01 rollback preserves Confirmed facts after " + label,
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS doc WHERE doc.Id=@id AND doc.State=2 AND doc.Revision=2
                    AND NOT EXISTS (SELECT 1 FROM dbo.InventoryOperation WHERE OperationId=@op)
                    AND NOT EXISTS (SELECT 1 FROM dbo.InventoryDocumentReceiptAmount WHERE DocumentId=doc.Id);
                """, ("@id", id), ("@op", operation)) is 1);
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var connection = OpenConnection(connectionString);
        var user = (int)Execute(connection, "SELECT UserId FROM dbo.Users WHERE Username=@name;", ("@name", Username))!;
        var id = (long)Execute(connection, "SELECT Id FROM dbo.InventoryDocument WHERE PostedOperationId=@op;", ("@op", Original))!;
        var documents = Documents(user);
        using var work = BusinessUnitOfWork.Begin(connection);
        var post = PostAmountMethod(documents)(work, id, 2, Original, UnexpectedAllocation);
        var reverse = documents.Reverse(work, id, 3, Reversal, Reason);
        Check("03A-REC-01 fresh process replays the original amount and both committed revisions",
            post is { Replayed: true, Revision: 3 } && reverse is { Replayed: true, Revision: 4 } && Execute(connection, """
                SELECT COUNT(*) FROM dbo.InventoryDocumentReceiptAmount AS amount JOIN dbo.InventoryLedger AS movement
                    ON movement.OperationId=@op AND movement.LineId=amount.LineId
                WHERE amount.DocumentId=@id AND amount.Amount=20 AND movement.ValueDelta=20;
                """, ("@op", Original), ("@id", id)) is 1);
        work.Commit();
    }

    private static InventoryDocuments Documents(int user) => new(new InventoryFixtureContext(Principal(user),
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Post, WarehousePermissionKeys.Reverse));

    private static IReadOnlyDictionary<long, decimal> UnexpectedAllocation() => throw new InvalidOperationException("Replay recalculated the allocation.");

    private static Func<IUnitOfWork, long, long, Guid, Func<IReadOnlyDictionary<long, decimal>>, InventoryDocumentResult> PostAmountMethod(
        InventoryDocuments documents) => AmountMethod<
            Func<IUnitOfWork, long, long, Guid, Func<IReadOnlyDictionary<long, decimal>>, InventoryDocumentResult>>(documents, "PostAmountReceipt");

    private static T AmountMethod<T>(InventoryDocuments documents, string name) where T : Delegate =>
        (typeof(InventoryDocuments).GetMethod(name, BindingFlags.NonPublic | BindingFlags.Instance)
            ?? throw new InvalidOperationException($"Missing amount-bearing document command {name}.")).CreateDelegate<T>(documents);
}
