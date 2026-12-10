using System.Data;
using System.Diagnostics;
using Microsoft.Data.SqlClient;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;
using Serenity.Data;
using Serenity.Services;
using static InventoryFixture;

internal sealed class InventoryHardeningContracts
{
    private const string RevisionConflict = "InventoryDocumentRevisionConflict";
    private const string ReplayConflict = "InventoryReplayConflict";
    private const string ScopeDenied = "WarehouseScopeDenied";
    private const string Reason = "Correct this receipt";
    private static readonly DateOnly SourceDate = new(2026, 12, 6);
    private static readonly Guid UpgradePost = Guid.Parse("31ecf172-2c64-4d40-8ba8-e46ecb04e04f");
    private static readonly Guid LegacyPost = Guid.Parse("16695128-c8f6-40d6-88bc-aeb21d0852bc");
    private static readonly Guid LegacyReverse = Guid.Parse("0aa14118-663d-4ef8-ba18-53cad5158e57");

    private readonly string connectionString;
    private readonly IDbConnection observer;
    private readonly InventoryFixtureContext adminContext;
    private readonly InventoryDocuments admin;
    private readonly InventoryDocuments limited;
    private readonly int limitedUser;
    private readonly int warehouse;
    private readonly int restrictedWarehouse;
    private readonly int unit;
    private readonly int group;

    private InventoryHardeningContracts(string connectionString, IDbConnection observer, string suffix)
    {
        this.connectionString = connectionString;
        this.observer = observer;
        warehouse = CreateWarehouse(observer, $"02R warehouse {suffix}");
        restrictedWarehouse = CreateWarehouse(observer, $"02R restricted {suffix}");
        unit = (int)Execute(observer, "INSERT dbo.UnitMeasure (Name) OUTPUT inserted.Id VALUES (@name);",
            ("@name", $"02R unit {suffix}"))!;
        group = (int)Execute(observer, "INSERT dbo.ProductGroup (Name) OUTPUT inserted.Id VALUES (@name);",
            ("@name", $"02R group {suffix}"))!;
        var user = CreateUser(observer, $"02r-admin-{suffix}");
        limitedUser = CreateUser(observer, $"02r-limited-{suffix}");
        AddGrant(observer, user, warehouse);
        AddGrant(observer, user, restrictedWarehouse);
        AddGrant(observer, limitedUser, warehouse);
        adminContext = Context(user);
        admin = new(adminContext);
        limited = new(Context(limitedUser));
    }

    internal static void Run(string connectionString, string mode)
    {
        using var observer = OpenConnection(connectionString);
        if (mode == "upgrade")
        {
            VerifyUpgrade(connectionString, observer);
            return;
        }
        var fixture = new InventoryHardeningContracts(connectionString, observer, mode);
        if (mode == "direct-upgrade")
        {
            var confirmed = fixture.Confirm(fixture.Draft("02R-NEW-AFTER-UPGRADE"));
            Check("F02-01 new receipt created and confirmed after direct 02C upgrade has the colliding source ID",
                confirmed.Id == 1 && fixture.Persisted(confirmed.Id, 2, 2));
            var posted = fixture.Commit(work => fixture.admin.Post(work, confirmed.Id, confirmed.Revision, UpgradePost));
            Check("F02-01 new receipt after direct 02C upgrade posts once and exact command retry returns its receipt",
                posted is { Replayed: false, State: InventoryDocumentState.Posted, Revision: 3 } &&
                fixture.Commit(work => fixture.admin.Post(work, confirmed.Id, confirmed.Revision, UpgradePost)) ==
                    posted with { Replayed = true });
            AssertCollisionStock(observer);
        }
        else if (mode == "baseline")
        {
            fixture.SeedUpgrade();
            fixture.VerifyRevision(baseline: true);
            fixture.VerifyHeader(baseline: true);
            fixture.VerifyParentRace(update: false, rollback: false, baseline: true);
            fixture.VerifyParentRace(update: true, rollback: false, baseline: true);
            fixture.VerifyReplacement(baseline: true);
        }
        else
        {
            fixture.VerifyRevision(baseline: false);
            fixture.VerifyHeader(baseline: false);
            fixture.VerifyParentRace(update: false, rollback: false);
            fixture.VerifyParentRace(update: true, rollback: false);
            fixture.VerifyParentRace(update: false, rollback: true);
            fixture.VerifyParentRace(update: true, rollback: true);
            fixture.VerifyReplacement();
            fixture.VerifyRevocation(rollback: false);
            fixture.VerifyRevocation(rollback: true);
            fixture.VerifyChildPosting(rollback: false);
            fixture.VerifyChildPosting(rollback: true);
            fixture.VerifyConcurrentCreationAndPost();
        }
    }

    private void SeedUpgrade()
    {
        var sentinelWarehouse = (int)Execute(observer, "SELECT Id FROM dbo.Warehouse WHERE Name = 'WHMS-02R upgrade sentinel';")!;
        AddGrant(observer, (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = '02r-admin-baseline';")!, sentinelWarehouse);
        var collision = Confirm(Draft("02R-upgrade-collision"));
        Check("F02-01 baseline confirmed receipt has the same GoodsReceive source ID as the 02C sentinel", collision.Id == 1);
        Reject("F02-01 baseline Post collides with the historical GoodsReceive", ReplayConflict,
            () => Commit(work => admin.Post(work, collision.Id, collision.Revision, UpgradePost)));
        Check("F02-01 baseline failure leaves the new receipt Confirmed and no operation under the requested ID",
            Persisted(collision.Id, 2, 2) && OperationCount(UpgradePost) == 0);
        var legacy = Confirm(Draft("02R-legacy-reversed"));
        var posted = Commit(work => admin.Post(work, legacy.Id, legacy.Revision, LegacyPost));
        Commit(work => admin.Reverse(work, posted.Id, posted.Revision, LegacyReverse, Reason));
        var legacyPosted = Confirm(Draft("02R-legacy-posted"));
        Commit(work => admin.Post(work, legacyPosted.Id, legacyPosted.Revision, Guid.NewGuid()));
    }

    private static void VerifyUpgrade(string connectionString, IDbConnection observer)
    {
        var user = (int)Execute(observer, "SELECT UserId FROM dbo.Users WHERE Username = '02r-admin-baseline';")!;
        var context = Context(user);
        var documents = new InventoryDocuments(context);
        var legacyLine = observer.Query<LegacyPostingLine>("""
            SELECT WarehouseId, ProductId, BaseUnitMeasureId
            FROM dbo.InventoryLedger WHERE OperationId = @LegacyPost;
            """, new { LegacyPost }).Single();
        using var connection = OpenConnection(connectionString);
        using (var work = BusinessUnitOfWork.Begin(connection))
        {
            var posted = documents.Post(work, 1, 2, UpgradePost);
            Check("F02-01 post of the confirmed upgrade document creates its own operation", posted is
                { State: InventoryDocumentState.Posted, Revision: 3, Replayed: false });
            Check("F02-01 upgrade exact retry returns that same historical result",
                documents.Post(work, 1, 2, UpgradePost) == posted with { Replayed = true });
            Reject("F02-01 upgrade different operation at the committed source conflicts", ReplayConflict,
                () => documents.Post(work, 1, 2, Guid.NewGuid()));
            Check("F02-02 legacy exact Post and Reverse commands survive migration",
                documents.Post(work, 2, 2, LegacyPost) is { Replayed: true, Revision: 3 } &&
                documents.Reverse(work, 2, 3, LegacyReverse, Reason) is { Replayed: true, Revision: 4 });
            Reject("F02-01 the raw quantity API cannot replay a bound legacy stock document", ReplayConflict,
                () => new QuantityPosting(context).Post(work, new(LegacyPost, "GoodsReceive", 2, SourceDate,
                    [new(1, legacyLine.WarehouseId, legacyLine.ProductId, legacyLine.BaseUnitMeasureId, 2m, AcquisitionUnitCost: 3m)])));
            var reversal = documents.Reverse(work, 3, 3, Guid.NewGuid(), Reason);
            Check("F02-01 a new namespaced reversal can link a legacy posting", reversal is
                { State: InventoryDocumentState.Reversed, Revision: 4, Replayed: false });
            work.Commit();
        }
        AssertCollisionStock(observer);
    }

    private static void AssertCollisionStock(IDbConnection observer) =>
        Check("F02-01 persisted operation identities, immutable ledger deltas and stock separate old and new receipts",
            Execute(observer, """
                SELECT COUNT(*) FROM dbo.InventoryOperation AS op
                JOIN dbo.InventoryLedger AS l ON l.OperationId = op.OperationId
                JOIN dbo.InventoryBalance AS b ON b.WarehouseId = l.WarehouseId AND b.ProductId = l.ProductId
                WHERE op.DocumentType = 'GoodsReceive' AND op.DocumentId = 1 AND
                    ((op.SourceNamespace = 0 AND l.QuantityDelta = 5.000001 AND l.ValueDelta = 10.000002
                        AND b.OnHandQuantity = 5.000001 AND b.ReservedQuantity = 1.000001 AND b.InventoryValue = 10.000002)
                    OR (op.SourceNamespace = 1 AND op.OperationId = @post AND l.QuantityDelta = 2 AND l.ValueDelta = 6
                        AND b.OnHandQuantity = 2 AND b.ReservedQuantity = 0 AND b.InventoryValue = 6));
                """, ("@post", UpgradePost)) is 2);
    private void VerifyRevision(bool baseline)
    {
        var confirmed = Confirm(Draft(baseline ? "02R-BASE-REV" : "02R-REPLAY"));
        var post = Guid.NewGuid();
        var reverse = Guid.NewGuid();
        var posted = Commit(work => admin.Post(work, confirmed.Id, confirmed.Revision, post));
        if (baseline)
            Check("F02-02 baseline Post accepts an invalid revision on a matching operation",
                Commit(work => admin.Post(work, confirmed.Id, 0, post)).Replayed);
        else
        {
            foreach (var invalid in new[] { 0L, 1, posted.Revision, long.MaxValue })
                Reject($"F02-02 committed Post rejects command revision {invalid}", RevisionConflict,
                    () => Commit(work => admin.Post(work, confirmed.Id, invalid, post)));
            Reject("F02-02 committed Post rejects another operation", ReplayConflict,
                () => Commit(work => admin.Post(work, confirmed.Id, confirmed.Revision, Guid.NewGuid())));
            var other = Confirm(Draft("02R-REUSED-GUID"));
            Reject("F02-02 same operation cannot post a different confirmed document", ReplayConflict,
                () => Commit(work => admin.Post(work, other.Id, other.Revision, post)));
            Check("F02-02 conflicting command leaves the other document unchanged", Persisted(other.Id, 2, 2));
        }
        var reversed = Commit(work => admin.Reverse(work, posted.Id, posted.Revision, reverse, Reason));
        if (baseline)
            Check("F02-02 baseline Reverse accepts an invalid revision on a matching operation",
                Commit(work => admin.Reverse(work, posted.Id, 0, reverse, Reason)).Replayed);
        else
        {
            Reject("F02-02 Reverse result revision cannot replay the command", RevisionConflict,
                () => Commit(work => admin.Reverse(work, posted.Id, reversed.Revision, reverse, Reason)));
            Reject("F02-02 same reversal ID with a changed reason conflicts", "InventoryReversalConflict",
                () => Commit(work => admin.Reverse(work, posted.Id, posted.Revision, reverse, "Changed reason")));
            Check("F02-02 exact Post after reversal returns historical Posted with its own revision",
                Commit(work => admin.Post(work, confirmed.Id, confirmed.Revision, post)) == posted with { Replayed = true });
            Check("F02-02 exact Reverse returns the committed result",
                Commit(work => admin.Reverse(work, posted.Id, posted.Revision, reverse, Reason)) == reversed with { Replayed = true });
        }
        Check("F02-02 persisted Reversed receipt keeps its final revision and exactly two operations and movements",
            Persisted(reversed.Id, 5, 4) && OperationCount(post) == 1 && OperationCount(reverse) == 1 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId IN (@post, @reverse);",
                ("@post", post), ("@reverse", reverse)) is 2);
    }

    private void VerifyHeader(bool baseline)
    {
        var confirmed = Confirm(Draft(baseline ? "02R-BASE-HEADER" : "02R-HEADER"));
        var posted = Commit(work => admin.Post(work, confirmed.Id, confirmed.Revision, Guid.NewGuid()));
        const string reset = """
            UPDATE dbo.InventoryDocument SET State=1, Revision=1, ConfirmedCurrency=NULL, PostedOperationId=NULL
            WHERE Id=@id;
            """;
        const string changeLine = "UPDATE dbo.InventoryDocumentLine SET Quantity=3, SnapshotBaseQuantity=3 WHERE DocumentId=@id;";
        if (baseline)
        {
            using var work = BusinessUnitOfWork.Begin(observer);
            Execute(observer, reset, ("@id", posted.Id));
            Execute(observer, changeLine, ("@id", posted.Id));
            Check("F02-03 baseline SQL can reset the posted header and edit its frozen quantity",
                Persisted(posted.Id, 1, 1) && Execute(observer,
                    "SELECT Quantity FROM dbo.InventoryDocumentLine WHERE DocumentId=@id;", ("@id", posted.Id)) is 3m);
            return;
        }
        Probe("reset of posted header", 51070, reset);
        Probe("historical date edit", 51070, "UPDATE dbo.InventoryDocument SET DocumentDate='20250101' WHERE Id=@id;");
        Probe("historical document type edit", 51070,
            "UPDATE dbo.InventoryDocument SET DocumentType='Issue', Revision=Revision+1 WHERE Id=@id;");
        Probe("revision bump without lifecycle transition", 51070,
            "UPDATE dbo.InventoryDocument SET Revision=Revision+1 WHERE Id=@id;");
        Probe("confirmed currency edit", 51070, "UPDATE dbo.InventoryDocument SET ConfirmedCurrency='USD' WHERE Id=@id;");
        RejectSql("F02-03 SQL rejects frozen quantity edit", 51061, () =>
        {
            // The newer line triggers can check transaction-owned locks before the frozen-line guard.
            using var work = BusinessUnitOfWork.Begin(observer);
            Execute(work.Connection, changeLine, ("@id", posted.Id));
        });
        RejectSql("F02-03 SQL rejects extending a posted document's ledger movement set", 51077, () => Execute(observer, """
            INSERT dbo.InventoryLedger (OperationId, LineId, WarehouseId, ProductId, BaseUnitMeasureId,
                QuantityDelta, AcquisitionUnitCost, UnitCost, ValueDelta)
            SELECT OperationId, LineId+1, WarehouseId, ProductId, BaseUnitMeasureId,
                QuantityDelta, AcquisitionUnitCost, UnitCost, ValueDelta
            FROM dbo.InventoryLedger WHERE OperationId=@operation;
            """, ("@operation", posted.OperationId)));
        Check("F02-03 rejected SQL preserves posted header, revision and historical movement",
            Persisted(posted.Id, 3, 3) && OperationCount(posted.OperationId!.Value) == 1 &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId=@operation;",
                ("@operation", posted.OperationId)) is 1 &&
            Execute(observer, "SELECT SnapshotBaseQuantity FROM dbo.InventoryDocumentLine WHERE DocumentId=@id;",
                ("@id", posted.Id)) is 2m);

        var unsnapped = Commit(work => admin.Create(work, Draft("02R-UNSNAPPED")));
        RejectSql("F02-03 SQL rejects confirmation without a complete snapshot", 51071, () => Execute(observer, """
            UPDATE dbo.InventoryDocument SET State=2, Revision=Revision+1, ConfirmedCurrency='VND' WHERE Id=@id;
            """, ("@id", unsnapped.Id)));
        RejectSql("F02-03 SQL rejects a forged base-unit factor even when the snapshot arithmetic agrees", 51071, () =>
        {
            using var connection = OpenConnection(connectionString);
            using var work = BusinessUnitOfWork.Begin(connection);
            Execute(connection, """
                UPDATE dbo.InventoryDocumentLine SET SnapshotBaseUnitMeasureId=UnitMeasureId, SnapshotFactor=2, SnapshotBaseQuantity=4
                WHERE DocumentId=@id;
                UPDATE dbo.InventoryDocument SET State=2, Revision=Revision+1, ConfirmedCurrency='VND' WHERE Id=@id;
                """, ("@id", unsnapped.Id));
        });
        Check("F02-03 invalid confirmation preserves Draft revision and empty snapshots", Persisted(unsnapped.Id, 1, 1) &&
            Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryDocumentLine WHERE DocumentId=@id AND SnapshotFactor IS NULL;",
                ("@id", unsnapped.Id)) is 1);

        var draft = Draft("02R-FOREIGN-OP");
        var binding = Confirm(draft);
        RejectSql("F02-03 SQL rejects changing a confirmed dependency during an otherwise legal cancellation", 51070,
            () => Execute(observer, """
                UPDATE dbo.InventoryDocument SET State=4, Revision=Revision+1, DependsOnDocumentId=@parent WHERE Id=@id;
                """, ("@id", binding.Id), ("@parent", unsnapped.Id)));
        Check("F02-03 denied cancellation preserves the confirmed dependency and revision",
            Persisted(binding.Id, 2, 2) && Dependency(binding.Id) is null);
        var external = new QuantityPost(Guid.NewGuid(), draft.DocumentType, binding.Id, SourceDate,
            [new(1, warehouse, draft.Lines[0].ProductId, unit, 2m, AcquisitionUnitCost: 3m)]);
        var quantityPosting = new QuantityPosting(adminContext);
        Commit(work => quantityPosting.Post(work, external));
        RejectSql("F02-03 SQL rejects binding a matching external source to a managed document", 51072, () => Execute(observer, """
            UPDATE dbo.InventoryDocument SET State=3, Revision=Revision+1, PostedOperationId=@operation WHERE Id=@id;
            """, ("@id", binding.Id), ("@operation", external.OperationId)));
        RejectSql("F02-03 SQL rejects unrelated reversal binding", 51073, () => Execute(observer, """
            UPDATE dbo.InventoryDocument SET State=5, Revision=Revision+1, ReversalOperationId=@operation WHERE Id=@id;
            """, ("@id", posted.Id), ("@operation", external.OperationId)));
        var managed = Commit(work => admin.Post(work, binding.Id, binding.Revision, Guid.NewGuid()));
        Reject("F02-01 external posting cannot claim the managed operation GUID", ReplayConflict,
            () => Commit(work => quantityPosting.Post(work, external with { OperationId = managed.OperationId!.Value })));
        Check("F02-03 invalid bindings preserve original receipts and both source namespaces are usable",
            Persisted(posted.Id, 3, 3) && Persisted(managed.Id, 3, 3) && OperationCount(external.OperationId) == 1 &&
            OperationCount(managed.OperationId!.Value) == 1 && Balance(observer, warehouse, draft.Lines[0].ProductId, unit) == 4m);

        void Probe(string name, int error, string sql) =>
            RejectSql($"F02-03 SQL rejects {name}", error, () => Execute(observer, sql, ("@id", posted.Id)));
    }

    private void VerifyParentRace(bool update, bool rollback, bool baseline = false)
    {
        var tag = $"{(update ? "update" : "create")}-{(rollback ? "rollback" : "commit")}";
        var parentDraft = Draft($"02R-P-{tag}");
        var parent = Commit(work => admin.Create(work, parentDraft));
        var childDraft = Draft($"02R-C-{tag}") with { DependsOnDocumentId = parent.Id };
        var existing = update ? Commit(work => limited.Create(work, childDraft with { DependsOnDocumentId = null })) : null;
        var changedParent = parentDraft with { Lines = [parentDraft.Lines[0] with { WarehouseId = restrictedWarehouse }] };
        InventoryDocumentResult Mutate(IUnitOfWork work) => existing is null
            ? limited.Create(work, childDraft)
            : limited.Update(work, existing.Id, existing.Revision, childDraft);

        var result = Race($"F02-04 parent warehouse change vs child {tag}", work =>
        {
            Execute(work.Connection, """
                DECLARE @rc int;
                EXEC @rc = sys.sp_getapplock @Resource=@resource, @LockMode='Exclusive', @LockOwner='Transaction', @LockTimeout=5000;
                IF @rc < 0 THROW 51099, 'Could not acquire fixture lifecycle lock.', 1;
                """, ("@resource", $"Inventory:Lifecycle:{parent.Id}"));
        }, Mutate, rollback, baseline, beforeRelease: work => admin.Update(work, parent.Id, parent.Revision, changedParent));
        var child = Execute(observer, """
            SELECT COUNT(*) FROM dbo.InventoryDocument AS d JOIN dbo.InventoryDocumentLine AS l ON l.DocumentId=d.Id
            WHERE l.ProductId=@product AND d.DependsOnDocumentId=@parent AND d.State=1 AND d.Revision=@revision;
            """, ("@product", childDraft.Lines[0].ProductId), ("@parent", parent.Id), ("@revision", update ? 2 : 1));
        Check($"F02-04 {tag} persists expected dependency and parent revision",
            result.Code == (rollback || baseline ? null : ScopeDenied) && child is int rows && rows == (rollback || baseline ? 1 : 0) &&
            Persisted(parent.Id, 1, rollback ? 1 : 2) &&
            (existing is null || rollback || baseline || Persisted(existing.Id, 1, 1)));
    }

    private void VerifyReplacement(bool baseline = false)
    {
        var localParent = Commit(work => admin.Create(work, Draft("02R-LOCAL-P")));
        var remoteParent = Commit(work => admin.Create(work, Draft("02R-REMOTE-P", restrictedWarehouse)));
        var draft = Draft("02R-REPLACE");
        var attached = Commit(work => admin.Create(work, draft with { DependsOnDocumentId = remoteParent.Id }));
        if (baseline)
        {
            var detached = Commit(work => limited.Update(work, attached.Id, attached.Revision,
                draft with { DependsOnDocumentId = localParent.Id }));
            Check("F02-04 baseline allows detaching an unauthorized old dependency",
                detached.Revision == 2 && Dependency(attached.Id) == localParent.Id);
            return;
        }
        Reject("F02-04 replacement requires the old dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Update(work, attached.Id, attached.Revision, draft with { DependsOnDocumentId = localParent.Id })));
        Reject("F02-04 Confirm requires the current dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Confirm(work, attached.Id, attached.Revision)));
        Reject("F02-04 Cancel requires the current dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Cancel(work, attached.Id, attached.Revision)));
        var changed = Commit(work => admin.Update(work, attached.Id, attached.Revision, draft with { DependsOnDocumentId = localParent.Id }));
        Reject("F02-04 replacement requires the new dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Update(work, attached.Id, changed.Revision, draft with { DependsOnDocumentId = remoteParent.Id })));
        Check("F02-04 authorized replacement commits exactly once", Persisted(attached.Id, 1, 2) && Dependency(attached.Id) == localParent.Id);

        var remoteReceipt = Confirm(Draft("02R-REMOTE-P-POST", restrictedWarehouse));
        var parent = Commit(work => admin.Post(work, remoteReceipt.Id, remoteReceipt.Revision, Guid.NewGuid()));
        var child = Confirm(Draft("02R-SCOPE-POST") with { DependsOnDocumentId = parent.Id });
        var operation = Guid.NewGuid();
        Reject("F02-04 Post requires the current dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Post(work, child.Id, child.Revision, operation)));
        Check("F02-04 denied Post preserves confirmed state and writes no operation",
            Persisted(child.Id, 2, 2) && OperationCount(operation) == 0);
        var posted = Commit(work => admin.Post(work, child.Id, child.Revision, operation));
        Reject("F02-04 historical Post replay still authorizes the current dependency", ScopeDenied,
            () => Commit(work => limited.Post(work, child.Id, child.Revision, operation)));
        var reversal = Guid.NewGuid();
        Reject("F02-04 Reverse requires the current dependency's warehouse", ScopeDenied,
            () => Commit(work => limited.Reverse(work, posted.Id, posted.Revision, reversal, Reason)));
        Check("F02-04 denied Reverse preserves Posted state and writes no compensation",
            Persisted(posted.Id, 3, 3) && OperationCount(reversal) == 0);
    }

    private void VerifyRevocation(bool rollback)
    {
        var tag = rollback ? "rollback" : "commit";
        var parent = Commit(work => admin.Create(work, Draft($"02R-GRANT-P-{tag}")));
        var draft = Draft($"02R-GRANT-C-{tag}") with { DependsOnDocumentId = parent.Id };
        InventoryDocumentResult? created = null;
        var result = Race($"F02-04 revocation waits for authorized Create {tag}",
            work => created = limited.Create(work, draft), work =>
            {
                Execute(work.Connection, "DELETE dbo.UserWarehouseGrant WHERE UserId=@user AND WarehouseId=@warehouse;",
                    ("@user", limitedUser), ("@warehouse", warehouse));
                return null;
            }, rollback);
        Check($"F02-04 after revocation and Create {tag} the grant is gone and only committed child writes persist",
            result.Code is null && Execute(observer,
                "SELECT COUNT(*) FROM dbo.UserWarehouseGrant WHERE UserId=@user;", ("@user", limitedUser)) is 0 &&
            Persisted(created!.Id, 1, 1) == !rollback);
        Reject("F02-04 committed revocation denies the next related mutation", ScopeDenied,
            () => Commit(work => limited.Create(work, draft)));
        AddGrant(observer, limitedUser, warehouse);
    }

    private void VerifyChildPosting(bool rollback)
    {
        var tag = rollback ? "rollback" : "commit";
        var confirmed = Confirm(Draft($"02R-POST-P-{tag}"));
        var parent = Commit(work => admin.Post(work, confirmed.Id, confirmed.Revision, Guid.NewGuid()));
        var child = Confirm(Draft($"02R-POST-C-{tag}") with { DependsOnDocumentId = parent.Id });
        var post = Guid.NewGuid();
        var reverse = Guid.NewGuid();
        var result = Race($"F02-04 child posting vs parent reversal {tag}",
            work => admin.Post(work, child.Id, child.Revision, post),
            work => admin.Reverse(work, parent.Id, parent.Revision, reverse, Reason), rollback);
        Check($"F02-04 child posting {tag} serializes parent reversal with exact persisted states and operations",
            result.Code == (rollback ? null : "InventoryReversalHasDependents") &&
            Persisted(child.Id, rollback ? 2 : 3, rollback ? 2 : 3) && OperationCount(post) == (rollback ? 0 : 1) &&
            Persisted(parent.Id, rollback ? 5 : 3, rollback ? 4 : 3) && OperationCount(reverse) == (rollback ? 1 : 0));
    }

    private void VerifyConcurrentCreationAndPost()
    {
        var draft = Draft("02R-CONCURRENT");
        using var start = new Barrier(2);
        Task<InventoryDocumentResult> Create() => Task.Run(() =>
        {
            if (!start.SignalAndWait(TimeSpan.FromSeconds(10)))
                throw new TimeoutException("Concurrent Create did not start both sessions.");
            return Commit(work => admin.Create(work, draft));
        });
        var created = Task.WhenAll(Create(), Create()).GetAwaiter().GetResult();
        Check("F02-01 concurrent creates commit separate document IDs",
            created[0].Id != created[1].Id && created.All(item => Persisted(item.Id, 1, 1)));
        var first = Commit(work => admin.Confirm(work, created[0].Id, 1));
        var second = Commit(work => admin.Confirm(work, created[1].Id, 1));
        var post = Guid.NewGuid();
        var retry = Race("F02-02 concurrent identical Post waits for the first commit",
            work => admin.Post(work, first.Id, first.Revision, post),
            work => admin.Post(work, first.Id, first.Revision, post), rollback: false);
        var other = Commit(work => admin.Post(work, second.Id, second.Revision, Guid.NewGuid()));
        Check("F02-01/02 concurrent retry returns historical result and both distinct receipts each affect stock once",
            retry.Result is { Replayed: true, Revision: 3 } && OperationCount(post) == 1 &&
            OperationCount(other.OperationId!.Value) == 1 &&
            Balance(observer, warehouse, draft.Lines[0].ProductId, unit) == 4m);
    }

    private (InventoryDocumentResult? Result, string? Code) Race(string name, Action<IUnitOfWork> stage,
        Func<IUnitOfWork, InventoryDocumentResult?> run, bool rollback, bool baseline = false,
        Action<IUnitOfWork>? beforeRelease = null)
    {
        using var writer = OpenConnection(connectionString);
        using var waiter = OpenConnection(connectionString);
        var leader = (int)Execute(writer, "SELECT CAST(@@SPID AS int);")!;
        var follower = (int)Execute(waiter, "SELECT CAST(@@SPID AS int);")!;
        using var leading = BusinessUnitOfWork.Begin(writer);
        stage(leading);
        var pending = Task.Run(() =>
        {
            try
            {
                using var work = BusinessUnitOfWork.Begin(waiter);
                var result = run(work);
                work.Commit();
                return (result, (string?)null);
            }
            catch (ValidationError error)
            {
                return (null, error.ErrorCode);
            }
        });
        try
        {
            var elapsed = Stopwatch.StartNew();
            var blocked = false;
            while (!pending.IsCompleted && elapsed.Elapsed < TimeSpan.FromSeconds(5))
            {
                blocked = Execute(observer, """
                    SELECT 1 FROM sys.dm_exec_requests WHERE session_id=@waiter AND blocking_session_id=@writer
                        AND LEFT(wait_type,6)='LCK_M_';
                    """, ("@waiter", follower), ("@writer", leader)) is 1;
                if (blocked)
                    break;
                Thread.Sleep(20);
            }
            Check(name + (baseline ? " baseline bypasses the parent lock and commits first" : " blocks in SQL"),
                baseline ? !blocked && pending.IsCompletedSuccessfully : blocked);
            beforeRelease?.Invoke(leading);
            if (!rollback)
                leading.Commit();
        }
        finally
        {
            leading.Dispose();
            pending.GetAwaiter().GetResult();
        }
        return pending.GetAwaiter().GetResult();
    }

    private InventoryDocumentDraft Draft(string product, int? target = null) =>
        new("GoodsReceive", SourceDate, [new(1, target ?? warehouse,
            CreateProduct(observer, product, unit, group), unit, 2m, AcquisitionUnitCost: 3m)]);

    private InventoryDocumentResult Confirm(InventoryDocumentDraft draft)
    {
        var created = Commit(work => admin.Create(work, draft));
        return Commit(work => admin.Confirm(work, created.Id, created.Revision));
    }

    private T Commit<T>(Func<IUnitOfWork, T> run)
    {
        using var connection = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(connection);
        var result = run(work);
        work.Commit();
        return result;
    }

    private bool Persisted(long id, int state, long revision) =>
        Execute(observer, "SELECT COUNT(*) FROM dbo.InventoryDocument WHERE Id=@id AND State=@state AND Revision=@revision;",
            ("@id", id), ("@state", state), ("@revision", revision)) is 1;

    private int OperationCount(Guid operation) => (int)Execute(observer,
        "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId=@operation;", ("@operation", operation))!;

    private long? Dependency(long id) => Execute(observer, "SELECT DependsOnDocumentId FROM dbo.InventoryDocument WHERE Id=@id;",
        ("@id", id)) as long?;

    private static InventoryFixtureContext Context(int user) => new(Principal(user), WarehousePermissionKeys.Create,
        WarehousePermissionKeys.Update, WarehousePermissionKeys.Confirm, WarehousePermissionKeys.Cancel, WarehousePermissionKeys.Post,
        WarehousePermissionKeys.Reverse);

    private sealed record LegacyPostingLine(int WarehouseId, int ProductId, int BaseUnitMeasureId);
}
