using System.Data;
using System.Diagnostics;
using System.Security.Claims;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions.DependencyInjection;
using Serenity.Localization;
using Serenity.Services;
using static InventoryFixture;

internal sealed class InventoryDocumentContracts(
    string connectionString, IDbConnection observer, InventoryDocuments documents,
    InventoryFixtureContext context, int warehouse, int otherWarehouse, int unit, int alternate, int group)
{
    private const string FixtureUser = "inventory-document-fixture";
    private const string ReversalReason = "Correct the committed receipt";
    private static readonly Guid RestartPostId = Guid.Parse("0ffe9a79-cde2-493a-a82f-6103b049efa1");
    private static readonly Guid RestartReversalId = Guid.Parse("d6dc3d34-19ea-4f97-a151-74714b02ec57");
    private static readonly DateOnly SourceDate = new(2025, 2, 14);

    internal static void Run(string connectionString)
    {
        using var observer = OpenConnection(connectionString);
        var warehouse = CreateWarehouse(observer, "Document fixture warehouse");
        var otherWarehouse = CreateWarehouse(observer, "Document fixture other warehouse");
        var unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Document base');")!;
        var alternate = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES ('Document case');")!;
        var group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES ('Document fixture');")!;
        var user = CreateUser(observer, FixtureUser);
        AddGrant(observer, user, warehouse);
        AddGrant(observer, user, otherWarehouse);
        var context = FullContext(user);
        var fixture = new InventoryDocumentContracts(connectionString, observer, new InventoryDocuments(context), context,
            warehouse, otherWarehouse, unit, alternate, group);
        fixture.VerifyFrozenPostingAndReversal();
        fixture.VerifyCancellationAndScope();
        fixture.VerifyDependenciesAndStockOrder();
        fixture.VerifyDeliveryReversal();
        fixture.VerifyDeficitProtection();
    }

    internal static void ReplayAfterRestart(string connectionString)
    {
        using var connection = OpenConnection(connectionString);
        var user = (int)Execute(connection, "SELECT UserId FROM dbo.Users WHERE Username = @name;", ("@name", FixtureUser))!;
        var id = (long)Execute(connection, """
            SELECT Id FROM dbo.InventoryDocument WHERE PostedOperationId = @post AND ReversalOperationId = @reverse;
            """, ("@post", RestartPostId), ("@reverse", RestartReversalId))!;
        var revision = (long)Execute(connection, "SELECT Revision FROM dbo.InventoryDocument WHERE Id = @id;", ("@id", id))!;
        var documents = new InventoryDocuments(FullContext(user));
        using (var work = BusinessUnitOfWork.Begin(connection))
        {
            var post = documents.Post(work, id, revision - 2, RestartPostId);
            var reverse = documents.Reverse(work, id, revision - 1, RestartReversalId, ReversalReason);
            Check("02D-REC fresh process replays saved Posted result with the original revision", post.Replayed &&
                post.Id == id && post.OperationId == RestartPostId && post.State == InventoryDocumentState.Posted &&
                post.Revision == revision - 1);
            Check("02D-REC fresh process replays saved Reversed result with the original revision", reverse.Replayed &&
                reverse.Id == id && reverse.OperationId == RestartReversalId && reverse.State == InventoryDocumentState.Reversed &&
                reverse.Revision == revision);
            work.Commit();
        }
        Check("02D-REC restart leaves the document and both accounting identities intact",
            Execute(connection, """
                SELECT COUNT(*) FROM dbo.InventoryDocument AS doc JOIN dbo.InventoryOperation AS reversed
                    ON reversed.OperationId = doc.ReversalOperationId AND reversed.ReversesOperationId = doc.PostedOperationId
                WHERE doc.Id = @id AND doc.State = 5 AND doc.Revision = @revision AND reversed.ReversalReason = @reason;
                """, ("@id", id), ("@revision", revision), ("@reason", ReversalReason)) is 1);
        AssertCompensation(connection, "02D-REC restart retains one exact immutable compensation",
            RestartPostId, RestartReversalId, 1234.567890m, 2469.135780m);
    }

    private void VerifyFrozenPostingAndReversal()
    {
        var product = Product("DOC-FROZEN");
        Execute(observer, """
            INSERT dbo.ProductUnitConversion (ProductId, UnitMeasureId, Factor) VALUES (@product, @unit, 1.234567890);
            """, ("@product", product), ("@unit", alternate));
        var draft = new InventoryDocumentDraft("GoodsReceive", SourceDate,
            [new(1, warehouse, product, alternate, 999m, AcquisitionUnitCost: 2m)]);
        var created = Commit(work => documents.Create(work, draft));
        AssertState("02D-STATE create persists revision 1 Draft", created, InventoryDocumentState.Draft, 1);
        var revised = Commit(work => documents.Update(work, created.Id, created.Revision,
            draft with { Lines = [draft.Lines[0] with { Quantity = 1000m }] }));
        AssertState("02D-STATE draft update increments the revision", revised, InventoryDocumentState.Draft, 2);
        Reject("02D-STATE stale draft update", "InventoryDocumentRevisionConflict",
            () => Commit(work => documents.Update(work, created.Id, created.Revision, draft)));
        Reject("02D-STATE a Draft cannot post", "InventoryDocumentTransitionInvalid",
            () => Commit(work => documents.Post(work, revised.Id, revised.Revision, RestartPostId)));
        Check("02D-UOM draft reopens its exact source quantity without a frozen snapshot",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = @id AND LineId = 1
                    AND UnitMeasureId = @alternate AND Quantity = 1000 AND SnapshotBaseUnitMeasureId IS NULL
                    AND SnapshotFactor IS NULL AND SnapshotBaseQuantity IS NULL;
                """, ("@id", revised.Id), ("@alternate", alternate)) is 1);

        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            var staged = documents.Confirm(work, revised.Id, revised.Revision);
            Check("02D-TXN confirmation stages in the caller transaction", staged.State == InventoryDocumentState.Confirmed);
            AssertSnapshot(work.Connection, "02D-UOM confirmation stages the full conversion snapshot", revised.Id);
        }
        AssertState("02D-TXN confirmation rollback leaves original Draft revision", revised, InventoryDocumentState.Draft, 2);
        Check("02D-TXN rolled-back confirmation keeps snapshot columns null",
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = @id AND SnapshotFactor IS NULL;",
                ("@id", revised.Id)) is 1);

        var confirmed = Commit(work => documents.Confirm(work, revised.Id, revised.Revision));
        AssertState("02D-STATE confirmation increments the revision", confirmed, InventoryDocumentState.Confirmed, 3);
        AssertSnapshot(observer, "02D-UOM reopened confirmed row stores source unit, factor and exact base quantity", confirmed.Id);
        Check("02D-UOM confirm also freezes base currency", Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id = @id AND ConfirmedCurrency = 'VND';
            """, ("@id", confirmed.Id)) is 1);
        Reject("02D-STATE editing a confirmed document is denied", "InventoryDocumentTransitionInvalid",
            () => Commit(work => documents.Update(work, confirmed.Id, confirmed.Revision, draft)));
        Reject("02D-STATE stale post revision", "InventoryDocumentRevisionConflict",
            () => Commit(work => documents.Post(work, confirmed.Id, revised.Revision, RestartPostId)));

        Execute(observer, "UPDATE dbo.ProductUnitConversion SET Factor = 2.5 WHERE ProductId = @product AND UnitMeasureId = @unit;",
            ("@product", product), ("@unit", alternate));
        AssertSnapshot(observer, "02D-UOM an alternate-factor edit does not reinterpret the confirmed row", confirmed.Id);
        Execute(observer, "DELETE dbo.ProductUnitConversion WHERE ProductId = @product AND UnitMeasureId = @unit;",
            ("@product", product), ("@unit", alternate));
        VerifyConfirmedBaseUnitGuard(product);
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            var staged = documents.Post(work, confirmed.Id, confirmed.Revision, RestartPostId);
            Check("02D-TXN posting stages the document and ledger together",
                staged.State == InventoryDocumentState.Posted && CountOperation(work.Connection, RestartPostId) == 1);
        }
        AssertState("02D-TXN posting rollback preserves Confirmed state", confirmed, InventoryDocumentState.Confirmed, 3);
        AssertNoOperation("02D-TXN posting rollback removes operation and ledger", RestartPostId);
        Check("02D-TXN posting rollback leaves no stock projection", Balance(observer, warehouse, product, unit) is null);
        AssertSnapshot(observer, "02D-TXN posting rollback leaves the independently committed snapshot intact", confirmed.Id);

        var posted = Commit(work => documents.Post(work, confirmed.Id, confirmed.Revision, RestartPostId));
        AssertState("02D-STATE post commits once after rollback", posted, InventoryDocumentState.Posted, 4);
        AssertStock("02D-UOM posted quantity and value use the frozen conversion after its source is deleted",
            product, 1234.567890m, 2469.135780m);
        Check("02D-IDEMP same Post operation returns the original committed result",
            Commit(work => documents.Post(work, confirmed.Id, confirmed.Revision, RestartPostId)) == posted with { Replayed = true });
        Reject("02D-IDEMP a second Post operation cannot replace the original", "InventoryReplayConflict",
            () => Commit(work => documents.Post(work, posted.Id, posted.Revision, Guid.NewGuid())));
        Reject("02D-STATE cancel after posting is denied", "InventoryDocumentTransitionInvalid",
            () => Commit(work => documents.Cancel(work, posted.Id, posted.Revision)));

        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            var staged = documents.Reverse(work, posted.Id, posted.Revision, RestartReversalId, ReversalReason);
            Check("02D-TXN reversal stages compensation and state together", staged.State == InventoryDocumentState.Reversed &&
                CountOperation(work.Connection, RestartReversalId) == 1);
        }
        AssertState("02D-TXN reversal rollback leaves Posted state", posted, InventoryDocumentState.Posted, 4);
        AssertNoOperation("02D-TXN reversal rollback removes compensation", RestartReversalId);
        AssertStock("02D-TXN reversal rollback preserves original stock", product, 1234.567890m, 2469.135780m);

        var reversed = ReverseWithConcurrentRetry(posted);
        AssertState("02D-STATE reversal appends an event and increments revision", reversed, InventoryDocumentState.Reversed, 5);
        AssertCompensation(observer, "02D-REV exact compensation links its original and preserves immutable quantity and value",
            RestartPostId, RestartReversalId, 1234.567890m, 2469.135780m);
        AssertStock("02D-REV exact compensation clears quantity and value", product, 0m, 0m);
        RejectSql("02D-REV original ledger cannot be mutated after compensation", 51030, () =>
            Execute(observer, "UPDATE dbo.InventoryLedger SET QuantityDelta = 0 WHERE OperationId = @op;", ("@op", RestartPostId)));
        Check("02D-IDEMP same reversal operation and reason replay after commit",
            Commit(work => documents.Reverse(work, posted.Id, posted.Revision, RestartReversalId, ReversalReason)) ==
            reversed with { Replayed = true });
        Reject("02D-IDEMP different reversal operation cannot duplicate compensation", "InventoryReplayConflict",
            () => Commit(work => documents.Reverse(work, reversed.Id, reversed.Revision, Guid.NewGuid(), ReversalReason)));
        Reject("02D-IDEMP same reversal operation cannot change its reason", "InventoryReversalConflict",
            () => Commit(work => documents.Reverse(work, posted.Id, posted.Revision, RestartReversalId, "Changed reason")));
    }

    private void VerifyCancellationAndScope()
    {
        var product = Product("DOC-AUTH");
        var draft = Draft("GoodsReceive", product, 1m, acquisition: 3m);
        var viewUser = CreateUser(observer, "document-fixture-view");
        AddGrant(observer, viewUser, warehouse);
        var viewOnly = new InventoryDocuments(new InventoryFixtureContext(Principal(viewUser), WarehousePermissionKeys.View));
        Reject("02D-SEC create requires the dedicated permission", "AccessDenied",
            () => Commit(work => viewOnly.Create(work, draft)));

        var firstOnly = new InventoryDocuments(FullContext(viewUser));
        var pending = Commit(work => firstOnly.Create(work, draft));
        Reject("02D-SEC draft edit cannot move a line to an ungranted warehouse", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Update(work, pending.Id, pending.Revision,
                draft with { Lines = [draft.Lines[0] with { WarehouseId = otherWarehouse }] })));
        Reject("02D-SEC confirm requires the dedicated permission", "AccessDenied",
            () => Commit(work => viewOnly.Confirm(work, pending.Id, pending.Revision)));
        var confirmed = Commit(work => firstOnly.Confirm(work, pending.Id, pending.Revision));
        Reject("02D-SEC post requires the dedicated permission", "AccessDenied",
            () => Commit(work => viewOnly.Post(work, confirmed.Id, confirmed.Revision, Guid.NewGuid())));
        Execute(observer, "DELETE dbo.UserWarehouseGrant WHERE UserId = @user AND WarehouseId = @warehouse;",
            ("@user", viewUser), ("@warehouse", warehouse));
        Reject("02D-SEC revocation denies Post after confirmation", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Post(work, confirmed.Id, confirmed.Revision, Guid.NewGuid())));
        Reject("02D-SEC cancellation uses stored warehouse scope", "WarehouseScopeDenied",
            () => Commit(work => firstOnly.Cancel(work, confirmed.Id, confirmed.Revision)));
        var cancelled = Commit(work => documents.Cancel(work, confirmed.Id, confirmed.Revision));
        AssertState("02D-STATE unposted confirmed document can cancel", cancelled, InventoryDocumentState.Cancelled, 3);
        Reject("02D-STATE cancelled documents cannot post", "InventoryDocumentTransitionInvalid",
            () => Commit(work => documents.Post(work, cancelled.Id, cancelled.Revision, Guid.NewGuid())));
        Reject("02D-STATE cancelled documents cannot be reversed", "InventoryDocumentTransitionInvalid",
            () => Commit(work => documents.Reverse(work, cancelled.Id, cancelled.Revision, Guid.NewGuid(), "Invalid reversal")));
        Check("02D-STATE draft and cancelled paths create no movement",
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE ProductId = @product;", ("@product", product)) is 0);
    }

    private void VerifyDependenciesAndStockOrder()
    {
        var product = Product("DOC-DEPENDENTS");
        var parent = Confirm(Draft("GoodsReceive", product, 10m, acquisition: 2m));
        var childDraft = Draft("Issue", product, 4m, dependency: parent.Id);
        var child = Commit(work => documents.Create(work, childDraft));
        Reject("02D-REV dependent document cannot post while its parent is only confirmed",
            "InventoryDocumentDependencyUnavailable", () =>
            {
                using var work = BusinessUnitOfWork.Begin(observer);
                var childConfirmed = documents.Confirm(work, child.Id, child.Revision);
                documents.Post(work, childConfirmed.Id, childConfirmed.Revision, Guid.NewGuid());
            });
        var parentPost = Post(parent);
        var readyChild = Commit(work => documents.Confirm(work, child.Id, child.Revision));
        var childPost = Post(readyChild);
        Reject("02D-REV posted child prevents reversing its parent", "InventoryReversalHasDependents",
            () => Reverse(parentPost));
        var newer = Post(Confirm(Draft("GoodsReceive", product, 1m, acquisition: 8m)));
        Reject("02D-REV later independent stock movement must be reversed first", "InventoryReversalNotLatest",
            () => Reverse(childPost));
        Reverse(newer);
        Reverse(childPost);
        AssertStock("02D-REV reversing child restores the parent's valued stock", product, 10m, 20m);
        Reverse(parentPost);
        AssertStock("02D-REV reversed dependents allow parent reversal", product, 0m, 0m);
    }

    private void VerifyDeliveryReversal()
    {
        var product = Product("DOC-DELIVERY");
        Post(Confirm(Draft("GoodsReceive", product, 5m, acquisition: 4m)));
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            new InventoryReservations(context).Confirm(work, 43001, [new(1, warehouse, product, unit, 3m)]);
            work.Commit();
        }
        var unrelated = Product("DOC-DELIVERY-OTHER");
        Reject("02D-SEC a draft cannot reference another stock key's reservation", "InvalidInventoryDocument",
            () => Commit(work => documents.Create(work, Draft("Delivery", unrelated, 1m, reservation: new(43001, 1)))));
        var delivery = Post(Confirm(Draft("Delivery", product, 2m, reservation: new(43001, 1))));
        AssertStock("02D-REV delivery consumes only the posted portion of the open reservation", product, 3m, 12m, 1m);
        var noReverse = new InventoryDocuments(new InventoryFixtureContext(context.User!, WarehousePermissionKeys.Post));
        Reject("02D-SEC reversing requires the dedicated permission", "AccessDenied",
            () => Commit(work => noReverse.Reverse(work, delivery.Id, delivery.Revision, Guid.NewGuid(), ReversalReason)));
        var reversed = Reverse(delivery);
        AssertCompensation(observer, "02D-REV delivery reversal compensates the original issue",
            delivery.OperationId!.Value, reversed.OperationId!.Value, -2m, -8m);
        AssertStock("02D-REV delivery reversal restores allocated stock and exact value", product, 5m, 20m, 3m);
        Check("02D-REV delivery reversal restores the originating reservation line",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryReservation WHERE OrderId = 43001 AND LineId = 1
                    AND OriginalQuantity = 3 AND RemainingQuantity = 3 AND ReleasedQuantity = 0;
                """) is 1);

        var laterDelivery = Post(Confirm(Draft("Delivery", product, 1m, reservation: new(43001, 1))));
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            new InventoryReservations(context).Release(work, 43001, ReservationRelease.Close);
            work.Commit();
        }
        Reject("02D-REV reversing delivery cannot restore stock to a closed reservation", "InventoryReversalReservationClosed",
            () => Reverse(laterDelivery));
        AssertStock("02D-REV rejected restoration preserves shipment and released balance", product, 4m, 16m);
    }

    private void VerifyDeficitProtection()
    {
        var product = Product("DOC-DEFICIT");
        Post(Confirm(Draft("GoodsReceive", product, 2m, acquisition: 3m)));
        using (var work = BusinessUnitOfWork.Begin(observer))
        {
            new NegativeStockPolicy(context).Set(work, warehouse, product, true, "Fixture negative-count permission");
            work.Commit();
        }
        Post(Confirm(Draft("NegativeAdjustment", product, 3m, reason: "Physical count confirmed a deficit")));
        var covering = Post(Confirm(Draft("GoodsReceive", product, 1m, acquisition: 5m)));
        AssertStock("02D-REV receipt settles the entire provisional deficit", product, 0m, 0m);
        var attempt = Guid.NewGuid();
        Reject("02D-REV reversal must not recreate the settled deficit", "InventoryReversalWouldCreateDeficit",
            () => Commit(work => documents.Reverse(work, covering.Id, covering.Revision, attempt, ReversalReason)));
        AssertNoOperation("02D-REV rejected deficit recreation leaves no compensation", attempt);
        AssertStock("02D-REV rejected recreation leaves reconciled stock at zero", product, 0m, 0m);
    }

    private InventoryDocumentResult ReverseWithConcurrentRetry(InventoryDocumentResult posted)
    {
        using var writer = OpenConnection(connectionString);
        using var waiter = OpenConnection(connectionString);
        var writerId = (int)Execute(writer, "SELECT CAST(@@SPID AS int);")!;
        var waiterId = (int)Execute(waiter, "SELECT CAST(@@SPID AS int);")!;
        using var leading = BusinessUnitOfWork.Begin(writer);
        var original = documents.Reverse(leading, posted.Id, posted.Revision, RestartReversalId, ReversalReason);
        var pending = Task.Run(() =>
        {
            using var retry = BusinessUnitOfWork.Begin(waiter);
            var result = documents.Reverse(retry, posted.Id, posted.Revision, RestartReversalId, ReversalReason);
            retry.Commit();
            return result;
        });
        try
        {
            var elapsed = Stopwatch.StartNew();
            var waiting = false;
            while (!pending.IsCompleted && elapsed.Elapsed < TimeSpan.FromSeconds(5))
            {
                waiting = Execute(observer, """
                    SELECT 1 FROM sys.dm_exec_requests WHERE session_id = @waiter AND blocking_session_id = @writer
                        AND LEFT(wait_type, 6) = 'LCK_M_';
                    """, ("@waiter", waiterId), ("@writer", writerId)) is 1;
                if (waiting)
                    break;
                Thread.Sleep(20);
            }
            Check("02D-CONC SQL observes a concurrent reversal retry waiting on the first transaction", waiting);
            leading.Commit();
        }
        catch
        {
            leading.Dispose();
            pending.GetAwaiter().GetResult();
            throw;
        }
        Check("02D-CONC concurrent reversal retry returns the exact committed result without a second compensation",
            pending.GetAwaiter().GetResult() == original with { Replayed = true } &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE ReversesOperationId = @operation;",
                ("@operation", posted.OperationId)) is 1);
        return original;
    }

    private void VerifyConfirmedBaseUnitGuard(int product)
    {
        var services = new ServiceCollection();
        services.AddTypeSource([typeof(ProductRow).Assembly, typeof(SaveRequest<>).Assembly]);
        services.AddServiceHandlers();
        using var provider = services.BuildServiceProvider();
        provider.AddBaseTexts();
        var previous = RowFieldsProvider.SetLocalFrom(provider);
        try
        {
            var master = new MasterContext(provider.GetRequiredService<IBehaviorProvider>(),
                provider.GetRequiredService<ITwoLevelCache>(), provider.GetRequiredService<ITextLocalizer>(), context.User!,
                new InventoryFixtureContext(context.User!, MasterDataPermissionKeys.Manage).Permissions);
            Reject("02D-UOM active confirmed snapshot protects base unit before first posting",
                "InventoryBaseUnitLocked", () => Commit(work => new ProductSaveHandler(master)
                    .UpdateAsync(work, new() { EntityId = product, Entity = new() { BaseUnitMeasureId = alternate } })
                    .GetAwaiter().GetResult()));
        }
        finally { RowFieldsProvider.SetLocal(previous); }
        Check("02D-UOM rejected edit preserves the original base unit",
            Execute(observer, "SELECT BaseUnitMeasureId FROM dbo.Product WHERE Id = @id;", ("@id", product)) is int saved &&
            saved == unit);
    }

    private InventoryDocumentDraft Draft(string type, int product, decimal quantity, decimal? acquisition = null,
        long? dependency = null, ReservationUse? reservation = null, string? reason = null) =>
        new(type, SourceDate, [new(1, warehouse, product, unit, quantity, acquisition, reservation)], dependency, reason);

    private InventoryDocumentResult Confirm(InventoryDocumentDraft draft)
    {
        var document = Commit(work => documents.Create(work, draft));
        return Commit(work => documents.Confirm(work, document.Id, document.Revision));
    }

    private InventoryDocumentResult Post(InventoryDocumentResult document) =>
        Commit(work => documents.Post(work, document.Id, document.Revision, Guid.NewGuid()));

    private InventoryDocumentResult Reverse(InventoryDocumentResult document) =>
        Commit(work => documents.Reverse(work, document.Id, document.Revision, Guid.NewGuid(), ReversalReason));

    private T Commit<T>(Func<IUnitOfWork, T> run)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = run(work);
        work.Commit();
        return result;
    }

    private int Product(string number) => CreateProduct(observer, number, unit, group);

    private void AssertState(string assertion, InventoryDocumentResult document, InventoryDocumentState state, long revision) =>
        Check(assertion, document.State == state && document.Revision == revision &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id = @id AND State = @state AND Revision = @revision;",
                ("@id", document.Id), ("@state", (int)state), ("@revision", revision)) is 1);

    private void AssertSnapshot(IDbConnection connection, string assertion, long document) =>
        Check(assertion, Execute(connection, """
            SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId = @id AND LineId = 1
                AND UnitMeasureId = @alternate AND Quantity = 1000 AND SnapshotBaseUnitMeasureId = @unit
                AND SnapshotFactor = 1.234567890 AND SnapshotBaseQuantity = 1234.567890;
            """, ("@id", document), ("@alternate", alternate), ("@unit", unit)) is 1);

    private void AssertStock(string assertion, int product, decimal quantity, decimal value, decimal reserved = 0m) =>
        Check(assertion, Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryBalance WHERE WarehouseId = @warehouse AND ProductId = @product
                AND BaseUnitMeasureId = @unit AND OnHandQuantity = @quantity AND InventoryValue = @value
                AND ReservedQuantity = @reserved;
            """, ("@warehouse", warehouse), ("@product", product), ("@unit", unit),
            ("@quantity", quantity), ("@value", value), ("@reserved", reserved)) is 1);

    private void AssertNoOperation(string assertion, Guid operation) =>
        Check(assertion, CountOperation(observer, operation) == 0 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @operation;",
                ("@operation", operation)) is 0);

    private static int CountOperation(IDbConnection connection, Guid operation) =>
        (int)Execute(connection, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @operation;",
            ("@operation", operation))!;

    private static void AssertCompensation(IDbConnection connection, string assertion, Guid operation,
        Guid reversal, decimal quantity, decimal value) =>
        Check(assertion, Execute(connection, """
            SELECT COUNT(*) FROM dbo.InventoryLedger AS original JOIN dbo.InventoryLedger AS reverseLine
                ON reverseLine.ReversesLedgerId = original.Id
            JOIN dbo.InventoryOperation AS reverseOp ON reverseOp.OperationId = reverseLine.OperationId
                AND reverseOp.ReversesOperationId = original.OperationId
            WHERE original.OperationId = @operation AND reverseOp.OperationId = @reversal
                AND original.QuantityDelta = @quantity AND original.ValueDelta = @value
                AND reverseLine.QuantityDelta = -@quantity AND reverseLine.ValueDelta = -@value
                AND reverseLine.UnitCost = original.UnitCost AND reverseLine.BaseUnitMeasureId = original.BaseUnitMeasureId;
            """, ("@operation", operation), ("@reversal", reversal), ("@quantity", quantity), ("@value", value)) is 1);

    private static InventoryFixtureContext FullContext(int user) =>
        new(Principal(user), WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm,
            WarehousePermissionKeys.Post, WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Close, WarehousePermissionKeys.Reverse,
            NegativeStockPolicy.ManagePermission, NegativeStockPolicy.DepletePermission);

    private sealed record MasterContext(IBehaviorProvider Behaviors, ITwoLevelCache Cache, ITextLocalizer Localizer,
        ClaimsPrincipal User, IPermissionService Permissions) : IRequestContext;
}
