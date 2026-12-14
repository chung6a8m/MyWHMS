using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.MasterData.Endpoints;
using MyWHMS.WarehouseSecurity;
using Npgsql;
using NpgsqlTypes;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;
using Serenity.Web;

namespace PostgresFixture;

// Scope47 observes native services and real transactions. HTTP capability admission,
// browser/session transport and the seven ScopeHttpChecks belong to later owners.
internal static class WarehouseScopeCases
{
    private const string OwnershipError = "This operation requires the active transaction of a business unit of work.";
    private const string IsolationError = "PostgreSQL warehouse authorization requires ReadCommitted isolation.";
    private const string Original = "Scope fixture original";
    private static readonly string[] FunctionalPermissions = [WarehousePermissionKeys.View, WarehousePermissionKeys.Create,
        WarehousePermissionKeys.Update, WarehousePermissionKeys.Delete];

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        RowFieldsProvider.SetDefaultFrom(services);
        receipt.Facts["scopeCases"] = new[] { "scope-none-specific-all-both", "scope-existing-targets", "scope-mixed-intent",
            "grant-revoke-before-after", "account-deactivation-held", "warehouse-delete-held", "scope-owner-and-isolation" };
        receipt.Facts["scopeComposition"] = new
        {
            entry = "Native Warehouse List/Retrieve/Summary/Save/Delete and grant handlers; registered administrative scripts",
            behaviors = services.GetRequiredService<IBehaviorProvider>().GetType().FullName,
            permissions = "Explicit service-fixture permissions; production capability and HTTP filters are not exercised here"
        };
        await using var observer = await database.Open(token);
        var fixture = new ScopeFixture(services, database, receipt, observer, token);
        await fixture.Seed();
        await fixture.Reads();
        await fixture.Writes();
        await fixture.IsolationAndOwners();
        await fixture.Races();
        await fixture.DeniedRollback();
    }

    private sealed record Actor(int Id, string Name, string[] Permissions, bool Authenticated = true);
    private sealed record WarehouseValue(bool Exists, string? Name, string? Description);
    private sealed record BlockObservation(string Scenario, int Observer, int Holder, int Waiter, bool Blocked);
    private sealed record RivalResult(int Affected, string? DeletedDescription);
    private sealed record Observation(bool Passed, object Evidence);

    private sealed class ScopeFixture(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        NpgsqlConnection observer, CancellationToken token)
    {
        private readonly ISqlConnections connections = services.GetRequiredService<ISqlConnections>();
        private readonly List<BlockObservation> raceBlocks = [];
        private int observerPid;
        private int first;
        private int second;
        private int bothSpecificGrant;
        private int bothAllGrant;
        private Actor admin = null!;
        private Actor ordinary = null!;
        private Actor specific = null!;
        private Actor all = null!;
        private Actor both = null!;
        private Actor manager = null!;

        // Setup is intentionally assertion-free: the PG01 Seed/BeforeDatabase
        // methods emit a different closed ledger and must not run in Scope47.
        public async Task Seed()
        {
            observerPid = (int)(await Row("SELECT pg_backend_pid()"))[0]!;
            var seeded = await Row("SELECT \"UserId\" FROM dbo.\"Users\" WHERE \"Username\"='admin'");
            admin = new((int)seeded[0]!, "admin", FunctionalPermissions);
            if (await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\"") != 0)
                throw new InvalidOperationException("The fresh fixture must start without seeded warehouse grants.");
            first = await Warehouse("Scope A");
            second = await Warehouse("Scope B");
            ordinary = await User("ordinary");
            specific = await User("specific");
            all = await User("all");
            both = await User("both");
            manager = ordinary with { Permissions = [WarehousePermissionKeys.ManageScope] };
            await Grant(specific.Id, first);
            await Grant(all.Id, null);
            bothSpecificGrant = await Grant(both.Id, second);
            bothAllGrant = await Grant(both.Id, null);
            if (first <= 0 || second <= first || bothAllGrant <= bothSpecificGrant)
                throw new InvalidOperationException("Fixture identity order is not the independently required setup.");
        }

        public async Task Reads()
        {
            // The first native query is also the intended RED against the preceding
            // application: SQL Server-only scope SQL must not be mistaken for no rows.
            receipt.Facts["activeScopeCase"] = "PG02-07/admin-no-grant";
            receipt.Save();
            var adminRows = await List(admin);
            receipt.Check("PG02-07", "admin-no-grant", Ids(adminRows).Length == 0 &&
                await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@id", P("id", admin.Id)) == 0,
                "The real seeded admin has functional permissions but no grant and sees no warehouses", Ids(adminRows));

            var ordinaryRows = await List(ordinary);
            var anonymousRows = await List(specific with { Authenticated = false });
            receipt.Check("PG02-07", "ordinary-no-grant", Ids(ordinaryRows).Length == 0 && Ids(anonymousRows).Length == 0,
                "No grant and an unauthenticated claim each yield no rows", new { ordinary = Ids(ordinaryRows), anonymous = Ids(anonymousRows) });

            var specificRows = await List(specific);
            receipt.Check("PG02-07", "specific-grant", Ids(specificRows).SequenceEqual(new[] { first }) && specificRows.Entities[0].Name == "Scope A",
                new { ids = new[] { first }, name = "Scope A" }, new { ids = Ids(specificRows), name = specificRows.Entities.SingleOrDefault()?.Name });
            var allRows = await List(all);
            receipt.Check("PG02-07", "all-grant", Ids(allRows).SequenceEqual(new[] { first, second }), new[] { first, second }, Ids(allRows));
            var bothRows = await List(both);
            var deterministic = await DeterministicGrant();
            receipt.Check("PG02-07", "specific-and-all", Ids(bothRows).SequenceEqual(new[] { first, second }) && deterministic.Passed,
                "Coexisting grants return distinct warehouses; the lowest qualifying grant is held and the other is independent",
                new { ids = Ids(bothRows), deterministic });

            var noFunctions = all with { Permissions = [] };
            var deniedList = await Validation(() => List(noFunctions), "AccessDenied");
            var deniedUpdate = await RejectNativeUpdate(noFunctions, first, "AccessDenied");
            var deniedCreate = await RejectNativeCreate(noFunctions, "Scope denied function", "AccessDenied");
            var deniedWithoutGrant = await RejectNativeUpdate(ordinary, first, "EntityNotFound");
            receipt.Check("PG02-07", "functional-permission-independent", deniedList != null && deniedUpdate != null &&
                deniedCreate != null && deniedWithoutGrant != null && (await Value(first)).Description == Original,
                "Stored all scope cannot replace a native functional permission; functional permissions cannot replace scope",
                new { deniedList, deniedUpdate, deniedCreate, deniedWithoutGrant });

            var unauthorized = await Validation(() => Retrieve(specific, second), "EntityNotFound");
            var missing = await Validation(() => Retrieve(specific, int.MaxValue), "EntityNotFound");
            var unpermittedMissing = await Validation(() => Retrieve(noFunctions, int.MaxValue), "AccessDenied");
            receipt.Check("PG02-07", "unauthorized-versus-missing", unauthorized != null && missing != null && unpermittedMissing != null,
                "Scoped unauthorized/missing IDs both use EntityNotFound; missing functional permission uses AccessDenied",
                new { unauthorized, missing, unpermittedMissing });

            var page = await List(all, new ListRequest { Skip = 1, Take = 1, Sort = [new SortBy("Id")], ExcludeTotalCount = false });
            var restrictedPage = await List(specific, new ListRequest { Take = 1, Sort = [new SortBy("Id")], ExcludeTotalCount = false });
            receipt.Check("PG02-07", "list", Ids(page).SequenceEqual(new[] { second }) && page.TotalCount == 2 &&
                Ids(restrictedPage).SequenceEqual(new[] { first }) && restrictedPage.TotalCount == 1,
                "Native pagination/counting applies the warehouse scope before skip/take",
                new { allIds = Ids(page), allTotal = page.TotalCount, specificIds = Ids(restrictedPage), specificTotal = restrictedPage.TotalCount });
            var retrieved = await Retrieve(specific, first);
            receipt.Check("PG02-07", "retrieve", retrieved.Entity is { } retrievedRow &&
                retrievedRow.Id == first && retrievedRow.Name == "Scope A" && retrievedRow.Description == Original,
                new { id = first, name = "Scope A", description = Original }, retrieved.Entity);

            var summary = await Summary(specific);
            var noSummary = await Summary(ordinary);
            var allSummary = await Summary(all);
            receipt.Check("PG02-07", "summary", summary.TotalCount == 1 && noSummary.TotalCount == 0 && allSummary.TotalCount == 2,
                new[] { 1, 0, 2 }, new[] { summary.TotalCount, noSummary.TotalCount, allSummary.TotalCount });
            var selection = await List(specific with { Permissions = [WarehousePermissionKeys.View] },
                new ListRequest { ColumnSelection = ColumnSelection.Lookup, Sort = [new SortBy("Id")] });
            var noSelection = await List(ordinary, new ListRequest { ColumnSelection = ColumnSelection.Lookup });
            receipt.Check("PG02-07", "service-selection", Ids(selection).SequenceEqual(new[] { first }) &&
                selection.Entities.Single().Name == "Scope A" && Ids(noSelection).Length == 0,
                "Operational ColumnSelection.Lookup uses the scoped native List path", new { ids = Ids(selection), names = selection.Entities.Select(x => x.Name), none = Ids(noSelection) });
            await AdministrativeLookups();

            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var scope = Scope(admin);
                var reference = Validation(() => scope.RequireForWrite(work, WarehousePermissionKeys.Update, first), "WarehouseScopeDenied");
                var create = Validation(() => scope.RequireAllForWrite(work, WarehousePermissionKeys.Create), "WarehouseScopeDenied");
                receipt.Check("PG02-07", "no-superadmin-bypass", reference != null && create != null &&
                    await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@id", P("id", admin.Id)) == 0,
                    "The authenticated admin identity cannot authorize an existing target or creation without an explicit grant", new { reference, create });
            }
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var absent = Validation(() => Scope(all).RequireForWrite(work, WarehousePermissionKeys.Update, int.MaxValue), "WarehouseScopeDenied");
                var nativeAbsent = await Validation(() => Update(all, work, int.MaxValue, "Must not exist"), "EntityNotFound");
                receipt.Check("PG02-07", "all-grant-absent-warehouse-denied", absent != null && nativeAbsent != null && !(await Value(int.MaxValue)).Exists,
                    "An all grant never authorizes a nonexistent warehouse", new { absent, nativeAbsent });
            }
        }

        private async Task AdministrativeLookups()
        {
            var permissions = new ExplicitPermissions([WarehousePermissionKeys.ManageScope]);
            var scripts = new DynamicScriptManager(services.GetRequiredService<ITwoLevelCache>(), permissions, services.GetRequiredService<ITextLocalizer>());
            LookupScriptRegistration.RegisterLookupScripts(scripts, new ScopeLookupTypes(), services);
            const string warehouseScript = "Lookup.WarehouseSecurity.ScopeWarehouse";
            const string userScript = "Lookup.WarehouseSecurity.ScopeUser";
            using var warehouses = JsonDocument.Parse(scripts.ReadScriptContent(warehouseScript, json: true)!.Content);
            using var users = JsonDocument.Parse(scripts.ReadScriptContent(userScript, json: true)!.Content);
            var warehouseIds = Property(warehouses.RootElement, "items").EnumerateArray().Select(x => Property(x, "Id").GetInt32()).Order().ToArray();
            var userIds = Property(users.RootElement, "items").EnumerateArray().Select(x => Property(x, "UserId").GetInt32()).Order().ToArray();
            var expectedUsers = new[] { admin.Id, ordinary.Id, specific.Id, all.Id, both.Id }.Order().ToArray();
            permissions.Keys.Clear();
            permissions.Keys.Add(WarehousePermissionKeys.View);
            var warehouseDenied = Validation(() => scripts.ReadScriptContent(warehouseScript, json: true), "AccessDenied");
            var userDenied = Validation(() => scripts.ReadScriptContent(userScript, json: true), "AccessDenied");
            var operationalDenied = await Validation(() => List(manager), "AccessDenied");
            receipt.Check("PG02-07", "administrative-lookups", warehouseIds.SequenceEqual(new[] { first, second }) && userIds.SequenceEqual(expectedUsers) &&
                warehouseDenied != null && userDenied != null && operationalDenied != null,
                "Native registration applies ManageScope; that permission alone reads both unscoped admin catalogs, while View alone cannot read warmed scripts",
                new { warehouseIds, userIds, warehouseDenied, userDenied, operationalDenied });
        }

        public async Task Writes()
        {
            var created = await NativeCreate(all, "Scope native lifecycle");
            var before = await Value(created);
            string? pending;
            WarehouseValue visiblePending;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await Update(all, work, created, "Native committed update");
                pending = Description(connection, created);
                visiblePending = await Value(created);
                work.Commit();
            }
            var committed = await Value(created);
            await NativeDelete(all, created);
            var deleted = await Value(created);
            receipt.Check("PG02-08", "native-save", before.Exists && before.Name == "Scope native lifecycle" && before.Description == Original &&
                pending == "Native committed update" && visiblePending == before && committed.Description == pending && !deleted.Exists,
                "Actual native create/update/delete use the caller's transaction; independent reads see only committed changes",
                new { created, before, pending, visiblePending, committed, deleted });

            var countBefore = await Count("SELECT count(*) FROM dbo.\"Warehouse\"");
            List<Receipt.Failure> deniedCreates = [];
            foreach (var actor in new[] { ordinary, specific, admin })
                deniedCreates.Add(await RejectNativeCreate(actor, "Scope forbidden create " + actor.Name, "WarehouseScopeDenied"));
            var countAfterDenials = await Count("SELECT count(*) FROM dbo.\"Warehouse\"");
            var allowedCreate = await NativeCreate(all, "Scope explicit all creation");
            var countAfterCreate = await Count("SELECT count(*) FROM dbo.\"Warehouse\"");
            await NativeDelete(all, allowedCreate);
            receipt.Check("PG02-08", "create-requires-all-grant", deniedCreates.Count == 3 && countAfterDenials == countBefore && countAfterCreate == countBefore + 1,
                "Only an explicit all grant authorizes native creation", new { deniedCreates, countBefore, countAfterDenials, countAfterCreate });
            await GrantPatch();
            await GrantConstraints();
            await SortedDistinctTargets();

            var firstBefore = await Value(first);
            var secondBefore = await Value(second);
            Receipt.Failure mixed;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                mixed = Validation(() => Scope(specific).RequireForWrite(work, WarehousePermissionKeys.Update, second, first, first), "WarehouseScopeDenied");
            var firstAfter = await Value(first);
            var secondAfter = await Value(second);
            receipt.Check("PG02-08", "mixed-target-denied-unchanged", mixed != null && firstBefore == firstAfter && secondBefore == secondAfter,
                "An intent containing an unauthorized warehouse rejects as a whole and caller rollback preserves both targets",
                new { mixed, firstBefore, secondBefore, firstAfter, secondAfter });

            var inactive = await User("inactive");
            await Grant(inactive.Id, null);
            await Sql("UPDATE dbo.\"Users\" SET \"IsActive\"=0 WHERE \"UserId\"=@id", P("id", inactive.Id));
            var inactiveRows = await List(inactive);
            var inactiveUpdate = await RejectNativeUpdate(inactive, first, "EntityNotFound");
            var inactiveCreate = await RejectNativeCreate(inactive, "Scope inactive creation", "WarehouseScopeDenied");
            Receipt.Failure inactiveReference;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                inactiveReference = Validation(() => Scope(inactive).RequireForWrite(work, WarehousePermissionKeys.Update, first), "WarehouseScopeDenied");
            receipt.Check("PG02-08", "inactive-account", Ids(inactiveRows).Length == 0 && inactiveUpdate != null && inactiveCreate != null &&
                inactiveReference != null && (await Value(first)) == firstBefore,
                "IsActive=0 suppresses current reads, existing-target writes and all-grant creation",
                new { ids = Ids(inactiveRows), inactiveUpdate, inactiveCreate, inactiveReference });

            List<object> invalid = [];
            foreach (var ids in new int[]?[] { null, [], [0], [-1], [first, 0], [int.MaxValue] })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var error = Validation(() => Scope(all).RequireForWrite(work, WarehousePermissionKeys.Update, ids!), "WarehouseScopeDenied");
                var usable = Scalar(connection, "SELECT 1") is 1;
                invalid.Add(new { ids, error, usable });
                if (!usable) throw new InvalidOperationException("A denied scope intent damaged its caller transaction.");
            }
            receipt.Check("PG02-08", "invalid-targets", invalid.Count == 6 && (await Value(first)) == firstBefore && (await Value(second)) == secondBefore,
                "Null, empty, nonpositive, mixed-invalid and absent intents reject without mutation or a failed caller transaction", invalid);
        }

        private async Task GrantPatch()
        {
            var from = await User("patch_from");
            var to = await User("patch_to");
            var specificId = await NativeGrant(from.Id, first, false);
            await PatchGrant(specificId, new UserWarehouseGrantRow { UserId = to.Id });
            var specificState = await GrantValue(specificId);
            var allId = await NativeGrant(from.Id, null, true);
            await PatchGrant(allId, new UserWarehouseGrantRow { UserId = to.Id });
            var allState = await GrantValue(allId);
            List<Receipt.Failure> invalid = [];
            foreach (var (id, patch) in new[]
            {
                (specificId, new UserWarehouseGrantRow { AllWarehouses = true }),
                (specificId, new UserWarehouseGrantRow { WarehouseId = null }),
                (allId, new UserWarehouseGrantRow { WarehouseId = second })
            })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                invalid.Add(await Validation(() => new UserWarehouseGrantSaveHandler(Context(manager)).UpdateAsync(work,
                    new SaveRequest<UserWarehouseGrantRow> { EntityId = id, Entity = patch }, token), "InvalidWarehouseGrantScope"));
            }
            var unchangedSpecific = await GrantValue(specificId);
            var unchangedAll = await GrantValue(allId);
            await DeleteGrant(allId);
            await PatchGrant(specificId, new UserWarehouseGrantRow { WarehouseId = null, AllWarehouses = true });
            var transitioned = await GrantValue(specificId);
            await DeleteGrant(specificId);
            receipt.Check("PG02-08", "grant-patch-merge", specificState.SequenceEqual(new object?[] { to.Id, first, false }) &&
                allState.SequenceEqual(new object?[] { to.Id, null, true }) && specificState.SequenceEqual(unchangedSpecific) &&
                allState.SequenceEqual(unchangedAll) && invalid.Count == 3 && transitioned.SequenceEqual(new object?[] { to.Id, null, true }) &&
                await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\" IN (@specific,@all)", P("specific", specificId), P("all", allId)) == 0,
                "Native patches merge unassigned fields, reject incomplete shape changes, permit an explicit transition and delete natively",
                new { specificState, allState, unchangedSpecific, unchangedAll, invalid, transitioned });
        }

        private async Task GrantConstraints()
        {
            var cascading = await User("cascade");
            var grant = await NativeGrant(cascading.Id, first, false);
            var removed = await Sql("DELETE FROM dbo.\"Users\" WHERE \"UserId\"=@id", P("id", cascading.Id));
            var grantsLeft = await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id", P("id", grant));
            receipt.Check("PG02-08", "grant-user-cascade", removed == 1 && grantsLeft == 0,
                "The real user FK cascades an existing natively created warehouse grant", new { removed, grantsLeft });

            var warehouse = await Warehouse("Scope restrict deletion");
            var restrictive = await User("restrict");
            var restrictiveGrant = await NativeGrant(restrictive.Id, warehouse, false);
            Receipt.Failure error;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                error = await Validation(() => new WarehouseDeleteHandler(Context(all), Scope(all)).DeleteAsync(work,
                    new DeleteRequest { EntityId = warehouse }, token), "RelatedRecordExist");
            var stillThere = await Value(warehouse);
            var grantCount = await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id", P("id", restrictiveGrant));
            receipt.Check("PG02-08", "warehouse-delete-restrict", error.Inner is { SqlState: "23503", Constraint: "FK_UserWarehouseGrant_WarehouseId" } &&
                stillThere.Exists && grantCount == 1,
                "Native warehouse deletion exposes the real restricting FK and caller rollback keeps both records", new { error, stillThere, grantCount });
            await DeleteGrant(restrictiveGrant);
            await NativeDelete(all, warehouse);
        }

        private async Task<Observation> DeterministicGrant()
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            Scope(both).RequireForWrite(work, WarehousePermissionKeys.Update, second);
            var holder = Backend(connection);
            var rival = StartRival("grant-revocation", both.Id, second, bothSpecificGrant);
            var waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
            bool blocked = false;
            int unselectedRemoved = 0;
            RivalResult result;
            try
            {
                blocked = await Blocked(waiter, holder, rival.Completion);
                await using var independent = await database.Open(token);
                await using var command = new NpgsqlCommand("DELETE FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id", independent) { CommandTimeout = 3 };
                command.Parameters.Add(P("id", bothAllGrant));
                unselectedRemoved = await command.ExecuteNonQueryAsync(token);
            }
            finally
            {
                work.Dispose();
                result = await rival.Completion.WaitAsync(TimeSpan.FromSeconds(20), token);
            }
            var remaining = await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@id", P("id", both.Id));
            return new(blocked && unselectedRemoved == 1 && result.Affected == 1 && remaining == 0 &&
                new[] { observerPid, holder, waiter }.Distinct().Count() == 3,
                new { firstQualifying = bothSpecificGrant, otherQualifying = bothAllGrant, observerPid, holder, waiter, blocked, unselectedRemoved, result, remaining });
        }

        private async Task SortedDistinctTargets()
        {
            using var blocker = Connection();
            using var blockerWork = BusinessUnitOfWork.Begin(blocker, IsolationLevel.ReadCommitted);
            Scalar(blocker, "SELECT \"Id\" FROM dbo.\"Warehouse\" WHERE \"Id\"=@id FOR UPDATE", ("@id", first));
            var holder = Backend(blocker);
            var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var authorized = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            var authorizer = Task.Run(async () =>
            {
                try
                {
                    using var connection = Connection();
                    using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    started.TrySetResult(Backend(connection));
                    Scope(all).RequireForWrite(work, WarehousePermissionKeys.Update, second, first, first);
                    authorized.TrySetResult(true);
                    await release.Task.WaitAsync(token);
                    work.Commit();
                }
                catch (Exception error)
                {
                    started.TrySetException(error);
                    authorized.TrySetException(error);
                    throw;
                }
            }, token);
            bool blocked = false, higherAvailable = false, lowerHeld = false, higherHeld = false;
            int waiter = 0;
            try
            {
                waiter = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
                blocked = await Blocked(waiter, holder, authorizer);
                // Reverse input must not acquire the higher ID before waiting on
                // the lower ID. NOWAIT uses a third actual transaction as oracle.
                higherAvailable = await CanLockWarehouse(second);
                blockerWork.Dispose();
                await authorized.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
                lowerHeld = !await CanLockWarehouse(first);
                higherHeld = !await CanLockWarehouse(second);
            }
            finally
            {
                blockerWork.Dispose();
                release.TrySetResult(true);
                await authorizer.WaitAsync(TimeSpan.FromSeconds(20), token);
            }
            var released = await CanLockWarehouse(first) && await CanLockWarehouse(second);
            receipt.Check("PG02-08", "sorted-distinct-targets", blocked && higherAvailable && lowerHeld && higherHeld && released &&
                new[] { observerPid, holder, waiter }.Distinct().Count() == 3,
                "Reverse-ordered duplicate intent waits on the lowest ID before taking the higher ID; both references stay locked until completion",
                new { supplied = new[] { second, first, first }, observerPid, holder, waiter, blocked, higherAvailable, lowerHeld, higherHeld, released });
        }

        private async Task<bool> CanLockWarehouse(int warehouse)
        {
            await using var connection = await database.Open(token);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            try
            {
                await PostgresDatabase.Row(connection, "SELECT \"Id\" FROM dbo.\"Warehouse\" WHERE \"Id\"=@id FOR UPDATE NOWAIT", token, P("id", warehouse));
                return true;
            }
            catch (PostgresException error) when (error.SqlState == "55P03") { return false; }
        }

        private async Task<bool> Blocked(int waiter, int holder, Task task)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                while (!task.IsCompleted)
                {
                    var row = await PostgresDatabase.Row(observer, "SELECT @holder = ANY(pg_blocking_pids(@waiter))", deadline.Token,
                        P("holder", holder), P("waiter", waiter));
                    if ((bool)row[0]!) return true;
                    await Task.Delay(25, deadline.Token);
                }
                await task;
                return false;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { return false; }
        }

        private (Task<int> Started, Task<RivalResult> Completion) StartRival(string kind, int user, int warehouse, int grant)
        {
            var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var completion = Task.Run(async () =>
            {
                try
                {
                    await using var connection = await database.Open(token);
                    await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
                    started.TrySetResult((int)(await PostgresDatabase.Row(connection, "SELECT pg_backend_pid()", token))[0]!);
                    var result = await Mutate(connection, kind, user, warehouse, grant);
                    await transaction.CommitAsync(token);
                    return result;
                }
                catch (Exception error) { started.TrySetException(error); throw; }
            }, token);
            return (started.Task, completion);
        }

        private async Task<RivalResult> Mutate(NpgsqlConnection connection, string kind, int user, int warehouse, int grant)
        {
            var (sql, id) = kind switch
            {
                "grant-revocation" => ("DELETE FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id RETURNING \"Id\"", grant),
                "account-deactivation" => ("UPDATE dbo.\"Users\" SET \"IsActive\"=0 WHERE \"UserId\"=@id RETURNING \"IsActive\"", user),
                "warehouse-deletion" => ("DELETE FROM dbo.\"Warehouse\" WHERE \"Id\"=@id RETURNING \"Description\"", warehouse),
                _ => throw new InvalidOperationException("Unknown closed scope race.")
            };
            await using var command = new NpgsqlCommand(sql, connection) { CommandTimeout = 12 };
            command.Parameters.Add(P("id", id));
            await using var reader = await command.ExecuteReaderAsync(token);
            var affected = 0;
            string? deletedDescription = null;
            while (await reader.ReadAsync(token))
            {
                affected++;
                if (kind == "warehouse-deletion") deletedDescription = reader.GetString(0);
            }
            return new(affected, deletedDescription);
        }

        public async Task IsolationAndOwners()
        {
            var before = await Value(first);
            List<object> supported = [];
            var supportedPass = true;
            foreach (var requested in new[] { IsolationLevel.Unspecified, IsolationLevel.ReadCommitted })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, requested);
                var transaction = connection.GetCurrentActualTransaction();
                var cached = transaction?.IsolationLevel;
                var actual = Scalar(connection, "SHOW transaction_isolation") as string;
                var commits = 0;
                var rollbacks = 0;
                work.OnCommit += () => commits++;
                work.OnRollback += () => rollbacks++;
                Scope(all).RequireForWrite(work, WarehousePermissionKeys.Update, first);
                Scope(all).RequireAllForWrite(work, WarehousePermissionKeys.Create);
                await Update(all, work, first, "ReadCommitted pending");
                var pending = Description(connection, first);
                var external = await Value(first);
                var sameTransaction = ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                var noCompletion = commits == 0 && rollbacks == 0;
                work.Dispose();
                var durable = await Value(first);
                var passed = cached == IsolationLevel.ReadCommitted && actual == "read committed" && sameTransaction && noCompletion &&
                    pending == "ReadCommitted pending" && external == before && durable == before && commits == 0 && rollbacks == 1;
                supportedPass &= passed;
                supported.Add(new { requested = requested.ToString(), cached = cached?.ToString(), actual, sameTransaction, noCompletion,
                    pending, external, durable, commits, rollbacks, passed });
            }
            receipt.Check("PG02-08", "read-committed", supportedPass && supported.Count == 2,
                "Default and explicit ReadCommitted retain the actual caller transaction through authorization and native mutation until caller rollback", supported);

            foreach (var requested in new[] { IsolationLevel.RepeatableRead, IsolationLevel.Serializable })
            {
                var serverIsolation = requested == IsolationLevel.RepeatableRead ? "repeatable read" : "serializable";
                List<object> rejected = [];
                var passed = true;
                foreach (var alteredOnServer in new[] { false, true })
                    foreach (var entry in new[] { "reference", "all", "native-update" })
                    {
                        using var connection = Connection();
                        using var work = BusinessUnitOfWork.Begin(connection, alteredOnServer ? IsolationLevel.ReadCommitted : requested);
                        if (alteredOnServer)
                            Scalar(connection, "SET TRANSACTION ISOLATION LEVEL " + (requested == IsolationLevel.RepeatableRead ? "REPEATABLE READ" : "SERIALIZABLE"));
                        var cached = connection.GetCurrentActualTransaction()?.IsolationLevel;
                        var actual = Scalar(connection, "SHOW transaction_isolation") as string;
                        var pid = Backend(connection);
                        Receipt.Failure? error = null;
                        try
                        {
                            if (entry == "native-update") await Update(all, work, first, "Unsupported isolation mutation");
                            else if (entry == "all") Scope(all).RequireAllForWrite(work, WarehousePermissionKeys.Create);
                            else Scope(all).RequireForWrite(work, WarehousePermissionKeys.Update, first);
                        }
                        catch (NotSupportedException exception) when (exception.Message == IsolationError) { error = Receipt.Failure.From(exception); }
                        var businessLocks = await Count("""
                            SELECT count(*) FROM pg_catalog.pg_locks l
                            JOIN pg_catalog.pg_class c ON c.oid=l.relation
                            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                            WHERE l.pid=@pid AND n.nspname='dbo' AND c.relname IN ('Warehouse','Users','UserWarehouseGrant')
                                AND l.mode IN ('RowShareLock','RowExclusiveLock','ShareLock','ShareRowExclusiveLock','ExclusiveLock','AccessExclusiveLock')
                            """, P("pid", pid));
                        var pending = Description(connection, first);
                        var usable = Scalar(connection, "SELECT 1") is 1 && connection.GetCurrentActualTransaction()?.Connection != null;
                        work.Dispose();
                        var durable = await Value(first);
                        var childPassed = error != null && actual == serverIsolation &&
                            cached == (alteredOnServer ? IsolationLevel.ReadCommitted : requested) && businessLocks == 0 && usable &&
                            pending == before.Description && durable == before;
                        passed &= childPassed;
                        rejected.Add(new { entry, alteredOnServer, cached = cached?.ToString(), actual, error, businessLocks, usable, pending, durable, passed = childPassed });
                    }
                receipt.Check("PG02-08", requested == IsolationLevel.RepeatableRead ? "repeatable-read-rejected" : "serializable-rejected",
                    passed && rejected.Count == 6,
                    "Both requested and server-altered isolation reject every scope write entry before scope row locks/mutation; the caller transaction remains usable", rejected);
            }

            List<object> owners = [];
            var ownersPass = true;
            foreach (var commit in new[] { true, false })
            {
                using var connection = Connection();
                using var predecessor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var previousTransaction = connection.GetCurrentActualTransaction();
                var commits = 0;
                var rollbacks = 0;
                predecessor.OnCommit += () => commits++;
                predecessor.OnRollback += () => rollbacks++;
                if (commit) predecessor.Commit(); else predecessor.Dispose();
                var completedBeforeSuccessor = connection.GetCurrentActualTransaction() == null;
                using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var transaction = connection.GetCurrentActualTransaction();
                var errors = await RejectOwner(predecessor);
                var afterRejection = Description(connection, first);
                await Update(all, successor, first, "Live successor pending");
                var pending = Description(connection, first);
                var active = ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                successor.Dispose();
                var durable = await Value(first);
                var passed = completedBeforeSuccessor && errors.Count == 3 && afterRejection == before.Description &&
                    pending == "Live successor pending" && active && durable == before && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1);
                ownersPass &= passed;
                owners.Add(new { owner = "completed-bound", commit, completedBeforeSuccessor, errors, afterRejection, pending, active, durable,
                    providerTransactionReused = ReferenceEquals(previousTransaction, transaction), commits, rollbacks, passed });
            }
            foreach (var transactionless in new[] { false, true })
            {
                using var connection = Connection();
                connection.EnsureOpen();
                using var native = transactionless ? null : new UnitOfWork(connection, IsolationLevel.ReadCommitted);
                IUnitOfWork invalid = (IUnitOfWork?)native ?? new NoTransaction(connection);
                var errors = await RejectOwner(invalid);
                var afterRejection = Description(connection, first);
                native?.Dispose();
                using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                await Update(all, successor, first, "Valid owner after unbound rejection");
                var pending = Description(connection, first);
                successor.Dispose();
                var durable = await Value(first);
                var passed = errors.Count == 3 && afterRejection == before.Description && pending == "Valid owner after unbound rejection" && durable == before;
                ownersPass &= passed;
                owners.Add(new { owner = transactionless ? "transactionless" : "unbound-native", errors, afterRejection, pending, durable, passed });
            }
            foreach (var commit in new[] { true, false })
            {
                var nativeCompletion = await NativeOwnerCompletion(commit);
                ownersPass &= nativeCompletion.Passed;
                owners.Add(nativeCompletion.Evidence);
            }
            receipt.Check("PG02-08", "stale-uow", ownersPass && owners.Count == 6,
                "Completed/unbound owners reject all scope entries; actual native endpoint callbacks reject the completed wrapper while a same-connection successor still works", owners);
        }

        private async Task<List<Receipt.Failure>> RejectOwner(IUnitOfWork owner)
        {
            List<Receipt.Failure> errors =
            [
                Ownership(() => Scope(all).RequireForWrite(owner, WarehousePermissionKeys.Update, first)),
                Ownership(() => Scope(all).RequireAllForWrite(owner, WarehousePermissionKeys.Create))
            ];
            errors.Add(await Ownership(() => Update(all, owner, first, "Stale owner mutation")));
            return errors;
        }

        private async Task<Observation> NativeOwnerCompletion(bool commit)
        {
            var before = await Value(first);
            using var requestScope = services.CreateScope();
            var descriptor = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>().Single(x => x.ControllerTypeInfo.AsType() == typeof(WarehouseEndpoint) && x.ActionName == "Update");
            var http = new DefaultHttpContext { RequestServices = requestScope.ServiceProvider, User = new ActorAccessor(all).User };
            var action = new ActionContext(http, new RouteData(), descriptor);
            await using var endpoint = new WarehouseEndpoint { ControllerContext = new ControllerContext(action) };
            var executing = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), endpoint);
            var commits = 0;
            var rollbacks = 0;
            bool bound = false, callbackRan = false, sameConnection = false, successorUsable = false, reused = false, noEarlyCompletion = false;
            string? pending = null, callbackBefore = null, callbackAfterRejected = null, callbackPending = null, callbackRolledBack = null;
            WarehouseValue? externalPending = null;
            List<Receipt.Failure> errors = [];
            var failure = commit ? null : new InvalidOperationException("Fixture native Warehouse action failed after mutation.");
            ActionExecutedContext? executed = null;
            await endpoint.OnActionExecutionAsync(executing, async () =>
            {
                var supplied = (IUnitOfWork)executing.ActionArguments["uow"]!;
                bound = supplied is BusinessUnitOfWork;
                supplied.OnCommit += () => commits++;
                supplied.OnRollback += () => rollbacks++;
                var previousTransaction = supplied.Connection.GetCurrentActualTransaction();
                void DuringNativeCompletion()
                {
                    callbackRan = true;
                    using var successor = BusinessUnitOfWork.Begin(supplied.Connection, IsolationLevel.ReadCommitted);
                    sameConnection = ReferenceEquals(supplied.Connection, successor.Connection);
                    reused = ReferenceEquals(previousTransaction, successor.Connection.GetCurrentActualTransaction());
                    callbackBefore = Description(supplied.Connection, first);
                    errors = RejectOwner(supplied).GetAwaiter().GetResult();
                    callbackAfterRejected = Description(supplied.Connection, first);
                    Update(all, successor, first, "Native callback successor").GetAwaiter().GetResult();
                    callbackPending = Description(supplied.Connection, first);
                    successor.Dispose();
                    callbackRolledBack = Description(supplied.Connection, first);
                    successorUsable = callbackPending == "Native callback successor" && callbackRolledBack == callbackBefore;
                }
                if (commit) supplied.OnCommit += DuringNativeCompletion;
                else supplied.OnRollback += DuringNativeCompletion;
                var response = await endpoint.Update(supplied,
                    new SaveRequest<WarehouseRow> { EntityId = first, Entity = new() { Description = "Native endpoint pending" } },
                    new WarehouseSaveHandler(Context(all), Scope(all)), token);
                pending = Description(supplied.Connection, first);
                externalPending = await Value(first);
                noEarlyCompletion = commits == 0 && rollbacks == 0;
                executed = new ActionExecutedContext(action, [], endpoint) { Result = new ObjectResult(response), Exception = failure };
                return executed;
            });
            var durable = await Value(first);
            var expectedDescription = commit ? "Native endpoint pending" : before.Description;
            var passed = bound && noEarlyCompletion && pending == "Native endpoint pending" && externalPending == before &&
                callbackRan && sameConnection && errors.Count == 3 && callbackBefore == expectedDescription && callbackAfterRejected == callbackBefore && successorUsable &&
                durable.Description == expectedDescription && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1) && ReferenceEquals(executed?.Exception, failure);
            // Keep the next child independent of this endpoint's committed outcome.
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await Update(all, work, first, before.Description!);
                work.Commit();
            }
            return new(passed, new { owner = "native-endpoint-completion", commit, bound, noEarlyCompletion, pending, externalPending, callbackRan,
                sameConnection, reused, errors, callbackBefore, callbackAfterRejected, callbackPending, callbackRolledBack, successorUsable, commits, rollbacks, durable, passed });
        }

        public async Task Races()
        {
            foreach (var kind in new[] { "grant-revocation", "account-deactivation", "warehouse-deletion" })
                foreach (var outcome in new[] { "write-first-commit", "write-first-rollback", "revocation-first" })
                {
                    List<Observation> children = [];
                    // Both grant shapes matter. Warehouse deletion uses an all
                    // grant so the specific-grant FK cannot conceal lock behavior.
                    foreach (var allGrant in kind == "grant-revocation" ? new[] { false, true } : new[] { kind == "warehouse-deletion" })
                        children.Add(await Race(kind, outcome, allGrant));
                    receipt.Check("PG02-08", kind + "/" + outcome,
                        children.Count == (kind == "grant-revocation" ? 2 : 1) && children.All(x => x.Passed),
                        "Native Warehouse update, independent database mutation and durable state agree with the selected serial order and caller completion", children);
                }
            receipt.Check("PG02-08", "server-blocking-observed", raceBlocks.Count == 8 &&
                raceBlocks.All(x => x.Blocked && new[] { x.Observer, x.Holder, x.Waiter }.Distinct().Count() == 3) &&
                raceBlocks.Select(x => x.Scenario).Distinct(StringComparer.Ordinal).Count() == 8,
                "PostgreSQL pg_blocking_pids identifies the native writer for every write-first child; no sleep-only blocking claim", raceBlocks);
        }

        private async Task<Observation> Race(string kind, string outcome, bool allGrant)
        {
            var scenario = kind + "/" + outcome + "/" + (allGrant ? "all" : "specific");
            var actor = await User(scenario.Replace('-', '_').Replace('/', '_'));
            var warehouse = await Warehouse("Scope " + scenario.Replace('/', ' '));
            var grant = await Grant(actor.Id, allGrant ? null : warehouse);
            var before = await Value(warehouse);
            var sentinel = "Native writer " + scenario;
            if (outcome == "revocation-first")
            {
                var rival = StartRival(kind, actor.Id, warehouse, grant);
                var waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                var mutation = await rival.Completion.WaitAsync(TimeSpan.FromSeconds(20), token);
                var afterMutation = await Value(warehouse);
                var error = await RejectNativeUpdate(actor, warehouse, "EntityNotFound");
                Receipt.Failure referenceError;
                using (var connection = Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                    referenceError = Validation(() => Scope(actor).RequireForWrite(work, WarehousePermissionKeys.Update, warehouse), "WarehouseScopeDenied");
                var afterDenial = await Value(warehouse);
                var committedMutation = await MutationCommitted(kind, actor.Id, warehouse, grant);
                var expectedAfter = kind == "warehouse-deletion" ? !afterDenial.Exists && mutation.DeletedDescription == Original : afterDenial == before;
                return new(mutation.Affected == 1 && committedMutation && expectedAfter && afterMutation == afterDenial && error != null && referenceError != null,
                    new { scenario, observerPid, waiter, before, mutation, committedMutation, afterMutation, error, referenceError, durable = afterDenial });
            }

            using var writer = Connection();
            using var writerWork = BusinessUnitOfWork.Begin(writer, IsolationLevel.ReadCommitted);
            var transaction = writer.GetCurrentActualTransaction();
            var cachedIsolation = transaction?.IsolationLevel;
            var actualIsolation = Scalar(writer, "SHOW transaction_isolation") as string;
            var commits = 0;
            var rollbacks = 0;
            writerWork.OnCommit += () => commits++;
            writerWork.OnRollback += () => rollbacks++;
            await Update(actor, writerWork, warehouse, sentinel);
            var pending = Description(writer, warehouse);
            var externalPending = await Value(warehouse);
            var sameTransaction = ReferenceEquals(transaction, writer.GetCurrentActualTransaction()) && transaction?.Connection != null;
            var noEarlyCompletion = commits == 0 && rollbacks == 0;
            var holder = Backend(writer);
            var competing = StartRival(kind, actor.Id, warehouse, grant);
            int competingPid = 0;
            var blocked = false;
            RivalResult result;
            var commit = outcome == "write-first-commit";
            try
            {
                competingPid = await competing.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                blocked = await Blocked(competingPid, holder, competing.Completion);
            }
            finally
            {
                if (commit) writerWork.Commit(); else writerWork.Dispose();
                result = await competing.Completion.WaitAsync(TimeSpan.FromSeconds(20), token);
            }
            raceBlocks.Add(new(scenario, observerPid, holder, competingPid, blocked));
            var expectedDescription = commit ? sentinel : Original;
            var after = await Value(warehouse);
            var committed = await MutationCommitted(kind, actor.Id, warehouse, grant);
            var expectedState = kind == "warehouse-deletion" ? !after.Exists && result.DeletedDescription == expectedDescription : after.Description == expectedDescription;
            var nextRead = await List(actor);
            var nextWrite = await RejectNativeUpdate(actor, warehouse, "EntityNotFound");
            Receipt.Failure referenceDenied;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                referenceDenied = Validation(() => Scope(actor).RequireForWrite(work, WarehousePermissionKeys.Update, warehouse), "WarehouseScopeDenied");
            var durable = await Value(warehouse);
            var passed = cachedIsolation == IsolationLevel.ReadCommitted && actualIsolation == "read committed" && sameTransaction && noEarlyCompletion &&
                pending == sentinel && externalPending == before && blocked && result.Affected == 1 && committed && expectedState && after == durable &&
                !Ids(nextRead).Contains(warehouse) && nextWrite != null && referenceDenied != null && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1);
            return new(passed, new { scenario, observerPid, holder, competingPid, before, cachedIsolation = cachedIsolation?.ToString(), actualIsolation,
                sameTransaction, noEarlyCompletion, pending, externalPending, blocked, result, committed, commits, rollbacks, after, nextIds = Ids(nextRead), nextWrite, referenceDenied, durable });
        }

        private async Task<bool> MutationCommitted(string kind, int user, int warehouse, int grant) => kind switch
        {
            "grant-revocation" => await Count("SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id", P("id", grant)) == 0,
            "account-deactivation" => (short)(await Row("SELECT \"IsActive\" FROM dbo.\"Users\" WHERE \"UserId\"=@id", P("id", user)))[0]! == 0,
            "warehouse-deletion" => !(await Value(warehouse)).Exists,
            _ => throw new InvalidOperationException("Unknown closed scope race.")
        };

        public async Task DeniedRollback()
        {
            var beforeFirst = await Value(first);
            var beforeSecond = await Value(second);
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await Update(specific, work, first, "Pending before denied mixed intent");
            var pending = Description(connection, first);
            var denied = Validation(() => Scope(specific).RequireForWrite(work, WarehousePermissionKeys.Update, first, second), "WarehouseScopeDenied");
            var external = await Value(first);
            var callerStillActive = connection.GetCurrentActualTransaction()?.Connection != null && Scalar(connection, "SELECT 1") is 1;
            work.Dispose();
            var rolledBack = await Value(first);
            var secondAfter = await Value(second);
            var released = await CanLockWarehouse(first) && await CanLockWarehouse(second);
            await using (var independent = await database.Open(token))
            await using (var proof = await independent.BeginTransactionAsync(IsolationLevel.ReadCommitted, token))
            {
                await PostgresDatabase.Row(independent, "SELECT \"UserId\" FROM dbo.\"Users\" WHERE \"UserId\"=@id FOR UPDATE NOWAIT", token, P("id", specific.Id));
                await PostgresDatabase.Row(independent, "SELECT \"Id\" FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@id ORDER BY \"Id\" FOR UPDATE NOWAIT", token, P("id", specific.Id));
            }
            using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await Update(specific, successor, first, "Next caller after denial");
            var nextPending = Description(connection, first);
            successor.Dispose();
            var final = await Value(first);
            receipt.Check("PG02-08", "denied-rollback-cleanup", denied != null && pending == "Pending before denied mixed intent" && callerStillActive &&
                external == beforeFirst && rolledBack == beforeFirst && secondAfter == beforeSecond && released &&
                nextPending == "Next caller after denial" && final == beforeFirst,
                "A denied mixed intent leaves rollback to the caller; rollback removes prior pending native writes, releases Warehouse/User/grant locks and permits a new owner",
                new { denied, beforeFirst, beforeSecond, pending, callerStillActive, external, rolledBack, secondAfter, released, nextPending, final });
        }

        private IRequestContext Context(Actor actor) => new DefaultRequestContext(
            services.GetRequiredService<IBehaviorProvider>(), services.GetRequiredService<ITwoLevelCache>(),
            services.GetRequiredService<ITextLocalizer>(), new ExplicitPermissions(actor.Permissions), new ActorAccessor(actor),
            services.GetService<IOptions<RequestHandlerSettings>>(), new DefaultServiceProviderAccessor(services));
        private WarehouseScope Scope(Actor actor) => new(Context(actor));
        private IDbConnection Connection()
        {
            var connection = connections.NewByKey("Default");
            connection.SetCommandTimeout(15);
            return connection;
        }
        private async Task<ListResponse<WarehouseRow>> List(Actor actor, ListRequest? request = null)
        {
            using var connection = Connection();
            return await new WarehouseListHandler(Context(actor), Scope(actor)).ListAsync(connection,
                request ?? new ListRequest { Sort = [new SortBy("Id")], ExcludeTotalCount = false }, token);
        }
        private async Task<RetrieveResponse<WarehouseRow>> Retrieve(Actor actor, int warehouse)
        {
            using var connection = Connection();
            return await new WarehouseRetrieveHandler(Context(actor), Scope(actor)).RetrieveAsync(connection,
                new RetrieveRequest { EntityId = warehouse }, token);
        }
        private async Task<WarehouseSummaryResponse> Summary(Actor actor)
        {
            using var connection = Connection();
            await using var endpoint = new WarehouseEndpoint();
            return await endpoint.Summary(connection, new WarehouseListHandler(Context(actor), Scope(actor)), token);
        }
        private Task<SaveResponse> Update(Actor actor, IUnitOfWork work, int warehouse, string description) =>
            new WarehouseSaveHandler(Context(actor), Scope(actor)).UpdateAsync(work,
                new SaveRequest<WarehouseRow> { EntityId = warehouse, Entity = new() { Description = description } }, token);
        private async Task<int> NativeCreate(Actor actor, string name)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var response = await new WarehouseSaveHandler(Context(actor), Scope(actor)).CreateAsync(work,
                new SaveRequest<WarehouseRow> { Entity = new() { Name = name, Description = Original } }, token);
            work.Commit();
            return Convert.ToInt32(response.EntityId, CultureInfo.InvariantCulture);
        }
        private async Task NativeDelete(Actor actor, int warehouse)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await new WarehouseDeleteHandler(Context(actor), Scope(actor)).DeleteAsync(work, new DeleteRequest { EntityId = warehouse }, token);
            work.Commit();
        }
        private async Task<Receipt.Failure> RejectNativeUpdate(Actor actor, int warehouse, string code)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            return await Validation(() => Update(actor, work, warehouse, "Forbidden update"), code);
        }
        private async Task<Receipt.Failure> RejectNativeCreate(Actor actor, string name, string code)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            return await Validation(() => new WarehouseSaveHandler(Context(actor), Scope(actor)).CreateAsync(work,
                new SaveRequest<WarehouseRow> { Entity = new() { Name = name } }, token), code);
        }
        private async Task<int> NativeGrant(int user, int? warehouse, bool allWarehouses)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var response = await new UserWarehouseGrantSaveHandler(Context(manager)).CreateAsync(work,
                new SaveRequest<UserWarehouseGrantRow> { Entity = new() { UserId = user, WarehouseId = warehouse, AllWarehouses = allWarehouses } }, token);
            work.Commit();
            return Convert.ToInt32(response.EntityId, CultureInfo.InvariantCulture);
        }
        private async Task PatchGrant(int grant, UserWarehouseGrantRow patch)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await new UserWarehouseGrantSaveHandler(Context(manager)).UpdateAsync(work,
                new SaveRequest<UserWarehouseGrantRow> { EntityId = grant, Entity = patch }, token);
            work.Commit();
        }
        private async Task DeleteGrant(int grant)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await new UserWarehouseGrantDeleteHandler(Context(manager)).DeleteAsync(work, new DeleteRequest { EntityId = grant }, token);
            work.Commit();
        }
        private async Task<Actor> User(string suffix)
        {
            var name = "pgscope_" + suffix;
            var row = await Row("""
                INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                VALUES (@name,@name,'site','fixture','fixture',TIMESTAMP '2020-01-02',@admin,1,@normalized) RETURNING "UserId"
                """, P("name", name), P("admin", admin.Id), P("normalized", name.ToUpperInvariant()));
            return new((int)row[0]!, name, FunctionalPermissions);
        }
        private async Task<int> Warehouse(string name) => (int)(await Row(
            "INSERT INTO dbo.\"Warehouse\" (\"Name\",\"Description\") VALUES (@name,@description) RETURNING \"Id\"", P("name", name), P("description", Original)))[0]!;
        private async Task<int> Grant(int user, int? warehouse) => (int)(await Row(
            "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"WarehouseId\",\"AllWarehouses\") VALUES (@user,@warehouse,@all) RETURNING \"Id\"",
            P("user", user), new NpgsqlParameter("warehouse", NpgsqlDbType.Integer) { Value = (object?)warehouse ?? DBNull.Value }, P("all", warehouse == null)))[0]!;
        private async Task<object?[]> GrantValue(int grant) => (await Row(
            "SELECT \"UserId\",\"WarehouseId\",\"AllWarehouses\" FROM dbo.\"UserWarehouseGrant\" WHERE \"Id\"=@id", P("id", grant)))
            .Select(value => value is DBNull ? null : value).ToArray();
        private async Task<WarehouseValue> Value(int warehouse)
        {
            var row = await Row("""
                SELECT EXISTS(SELECT 1 FROM dbo."Warehouse" WHERE "Id"=@id),
                    (SELECT "Name" FROM dbo."Warehouse" WHERE "Id"=@id),
                    (SELECT "Description" FROM dbo."Warehouse" WHERE "Id"=@id)
                """, P("id", warehouse));
            return new((bool)row[0]!, row[1] as string, row[2] as string);
        }
        private Task<object?[]> Row(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Row(observer, sql, token, parameters);
        private Task<int> Sql(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Execute(observer, sql, token, parameters);
        private async Task<long> Count(string sql, params NpgsqlParameter[] parameters) => (long)(await Row(sql, parameters))[0]!;
    }

    private static NpgsqlParameter P(string name, object value) => PostgresDatabase.P(name, value);
    private static int[] Ids(ListResponse<WarehouseRow> response) => response.Entities.Select(x => x.Id!.Value).ToArray();
    private static object? Scalar(IDbConnection connection, string sql, params (string Name, object? Value)[] values) =>
        SqlHelper.ExecuteScalar(connection, sql, values.ToDictionary(x => x.Name, x => x.Value));
    private static string? Description(IDbConnection connection, int warehouse) => Scalar(connection,
        "SELECT \"Description\" FROM dbo.\"Warehouse\" WHERE \"Id\"=@id", ("@id", warehouse)) as string;
    private static int Backend(IDbConnection connection) => Convert.ToInt32(Scalar(connection, "SELECT pg_backend_pid()"), CultureInfo.InvariantCulture);
    private static JsonElement Property(JsonElement element, string name) => element.EnumerateObject()
        .Single(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    private static Receipt.Failure Validation(Action action, string code)
    {
        try { action(); }
        catch (ValidationError error) when (error.ErrorCode == code) { return Receipt.Failure.From(error); }
        throw new InvalidOperationException("Expected native validation error: " + code);
    }
    private static async Task<Receipt.Failure> Validation(Func<Task> action, string code)
    {
        try { await action(); }
        catch (ValidationError error) when (error.ErrorCode == code) { return Receipt.Failure.From(error); }
        throw new InvalidOperationException("Expected native validation error: " + code);
    }
    private static Receipt.Failure Ownership(Action action)
    {
        try { action(); }
        catch (InvalidOperationException error) when (error.Message == OwnershipError) { return Receipt.Failure.From(error); }
        throw new InvalidOperationException("Expected a completed/unbound business owner to be rejected.");
    }
    private static async Task<Receipt.Failure> Ownership(Func<Task> action)
    {
        try { await action(); }
        catch (InvalidOperationException error) when (error.Message == OwnershipError) { return Receipt.Failure.From(error); }
        throw new InvalidOperationException("Expected a completed/unbound business owner to be rejected.");
    }
    private sealed class ExplicitPermissions(IEnumerable<string> keys) : IPermissionService
    {
        public HashSet<string> Keys { get; } = new(keys, StringComparer.Ordinal);
        public bool HasPermission(string permission) => Keys.Contains(permission);
    }
    private sealed class ActorAccessor(Actor actor) : IUserAccessor
    {
        public ClaimsPrincipal User { get; } = new(new ClaimsIdentity(
            [new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString(CultureInfo.InvariantCulture)), new Claim(ClaimTypes.Name, actor.Name)],
            actor.Authenticated ? "PostgresScopeFixture" : null));
    }
    private sealed class ScopeLookupTypes : ITypeSource
    {
        private static readonly Type[] Types = [typeof(ScopeWarehouseLookup), typeof(ScopeUserLookup)];
        public IEnumerable<Attribute> GetAssemblyAttributes(Type attributeType) => [];
        public IEnumerable<Type> GetTypes() => Types;
        public IEnumerable<Type> GetTypesWithInterface(Type interfaceType) => Types.Where(interfaceType.IsAssignableFrom);
        public IEnumerable<Type> GetTypesWithAttribute(Type attributeType) => Types.Where(x => x.IsDefined(attributeType, inherit: true));
    }
    private sealed class NoTransaction(IDbConnection connection) : IUnitOfWork
    {
        public IDbConnection Connection => connection;
        public event Action OnCommit { add { } remove { } }
        public event Action OnRollback { add { } remove { } }
    }
}
