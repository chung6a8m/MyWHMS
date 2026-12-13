using System.Data;
using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Administration;
using MyWHMS.Administration.Endpoints;
using MyWHMS.Administration.Repositories;
using MyWHMS.Common;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;

namespace PostgresFixture;

internal static class PermissionLifecycleCases
{
    private const string OriginalKey = "Administration:Security";
    private const string ReplacementKey = "Administration:Translation";
    private const string OwnershipError = "This operation requires the active transaction of a business unit of work.";
    private sealed record Owner(bool Role, int Id, string Name, int UserId, string Username);
    private sealed record PermissionRow(long Id, string Key, bool Granted);
    private sealed record Generation(string Group, string? Local, string? Distributed);
    private sealed record Permissions(bool Security, bool Translation, bool? RoleSecurity, bool? RoleTranslation);
    private sealed record CachedPermissions(Permissions Values, Generation[] Generations, object? UserItem, object? RoleItem);

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        var connections = services.GetRequiredService<ISqlConnections>();
        var cache = services.GetRequiredService<ITwoLevelCache>();
        var accessor = services.GetRequiredService<IHttpContextAccessor>();
        await using var observer = await database.Open(token);

        async Task<Owner> CreateOwner(bool role, string suffix)
        {
            var username = "pglifecycle_" + (role ? "role_" : "user_") + suffix;
            var user = await PostgresDatabase.Row(observer, """
                INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                SELECT @name,'PG lifecycle fixture','site',"PasswordHash","PasswordSalt",TIMESTAMP '2020-01-02',"UserId",1,upper(@name)
                FROM dbo."Users" WHERE "Username"='admin' RETURNING "UserId"
                """, token, PostgresDatabase.P("name", username));
            var userId = (int)user[0]!;
            var owner = new Owner(false, userId, username, userId, username);
            if (role)
            {
                var name = "PG lifecycle " + suffix;
                var created = await PostgresDatabase.Row(observer, "INSERT INTO dbo.\"Roles\" (\"RoleName\") VALUES (@name) RETURNING \"RoleId\"", token, PostgresDatabase.P("name", name));
                owner = new(true, (int)created[0]!, name, userId, username);
                await PostgresDatabase.Execute(observer, "INSERT INTO dbo.\"UserRoles\" (\"UserId\",\"RoleId\") VALUES (@user,@role)", token,
                    PostgresDatabase.P("user", userId), PostgresDatabase.P("role", owner.Id));
            }
            var table = role ? "RolePermissions" : "UserPermissions";
            var field = role ? "RoleId" : "UserId";
            await PostgresDatabase.Execute(observer, $"INSERT INTO dbo.\"{table}\" (\"{field}\",\"PermissionKey\") VALUES (@owner,@key)", token,
                PostgresDatabase.P("owner", owner.Id), PostgresDatabase.P("key", OriginalKey));
            return owner;
        }

        Generation[] Generations(Owner owner) => (owner.Role ? new[] { RolePermissionRow.Fields.GenerationKey, UserPermissionRow.Fields.GenerationKey } :
            [UserPermissionRow.Fields.GenerationKey]).Select(group =>
            {
                var local = cache.Memory.Get<object>(group);
                var distributed = cache.Distributed.Get(group);
                return new Generation(group, local is ulong generation ? Convert.ToHexString(BitConverter.GetBytes(generation)) : null,
                    distributed is null ? null : Convert.ToHexString(distributed));
            }).ToArray();

        CachedPermissions ReadPermissions(Owner owner)
        {
            var previous = accessor.HttpContext;
            try
            {
                using var scope = services.CreateScope();
                // Each observation is a fresh request, so native request-local permission memoization cannot hide invalidation.
                accessor.HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, User = new ClaimsPrincipal(new ClaimsIdentity([
                    new Claim(ClaimTypes.Name, owner.Username), new Claim(ClaimTypes.NameIdentifier, owner.UserId.ToString(CultureInfo.InvariantCulture))], "Fixture")) };
                var permissions = scope.ServiceProvider.GetRequiredService<IPermissionService>();
                var roles = scope.ServiceProvider.GetRequiredService<IRolePermissionService>();
                var values = new Permissions(permissions.HasPermission(OriginalKey), permissions.HasPermission(ReplacementKey),
                    owner.Role ? roles.HasPermission(owner.Name, OriginalKey) : null, owner.Role ? roles.HasPermission(owner.Name, ReplacementKey) : null);
                return new(values, Generations(owner), cache.Memory.Get<object>("UserPermissions:" + owner.UserId),
                    owner.Role ? cache.Memory.Get<object>("RolePermissions:" + owner.Name) : null);
            }
            finally { accessor.HttpContext = previous; }
        }

        static bool ExpectedPermissions(CachedPermissions actual, Owner owner, bool replacement) =>
            actual.Values == new Permissions(!replacement, replacement, owner.Role ? !replacement : null, owner.Role ? replacement : null) &&
            actual.UserItem != null && (!owner.Role || actual.RoleItem != null) &&
            actual.Generations.All(x => x.Local != null && x.Local == x.Distributed);

        static bool SameCache(CachedPermissions before, CachedPermissions after) => before.Values == after.Values &&
            before.Generations.SequenceEqual(after.Generations) && ReferenceEquals(before.UserItem, after.UserItem) && ReferenceEquals(before.RoleItem, after.RoleItem);

        static bool CompletedCache(CachedPermissions before, Generation[] completion, CachedPermissions after, Owner owner, bool commit) =>
            ExpectedPermissions(after, owner, commit) && (commit ?
                completion.All(x => x.Local == null && x.Distributed == null) && !ReferenceEquals(before.UserItem, after.UserItem) &&
                (!owner.Role || !ReferenceEquals(before.RoleItem, after.RoleItem)) &&
                before.Generations.Zip(after.Generations).All(x => x.First.Distributed != x.Second.Distributed) :
                before.Generations.SequenceEqual(completion) && SameCache(before, after));

        foreach (var role in new[] { false, true })
        {
            var kind = role ? "role" : "user";
            foreach (var bound in new[] { false, true })
                foreach (var completion in new[] { "commit", "dispose" })
                    foreach (var shape in new[] { "empty", "replacement" })
                    {
                        var binding = bound ? "bound" : "native";
                        var scenario = binding + "/" + completion + "/" + shape;
                        var owner = await CreateOwner(role, scenario.Replace('/', '_'));
                        using var scope = services.CreateScope();
                        using var connection = connections.NewByKey("Default");
                        connection.SetCommandTimeout(10);
                        IUnitOfWork predecessor = bound ? BusinessUnitOfWork.Begin(connection) : new UnitOfWork(connection);
                        using var predecessorLifetime = (IDisposable)predecessor;
                        var previousTransaction = connection.GetCurrentActualTransaction();
                        var predecessorCommits = 0; var predecessorRollbacks = 0;
                        predecessor.OnCommit += () => predecessorCommits++;
                        predecessor.OnRollback += () => predecessorRollbacks++;
                        // Deliberately finish it before its first-ever permission repository call.
                        if (completion == "commit")
                        {
                            if (predecessor is BusinessUnitOfWork business) business.Commit();
                            else ((UnitOfWork)predecessor).Commit();
                        }
                        else predecessorLifetime.Dispose();
                        // Record completion before Begin can recycle a provider transaction object.
                        // Transaction object allocation is not a unit-of-work lifetime contract.
                        var completedBeforeSuccessor = connection.GetCurrentActualTransaction() == null &&
                            predecessorCommits == (completion == "commit" ? 1 : 0) && predecessorRollbacks == (completion == "dispose" ? 1 : 0);

                        using var successor = BusinessUnitOfWork.Begin(connection);
                        var successorTransaction = connection.GetCurrentActualTransaction();
                        var providerTransactionReused = ReferenceEquals(previousTransaction, successorTransaction);
                        var successorCommits = 0; var successorRollbacks = 0;
                        successor.OnCommit += () => successorCommits++;
                        successor.OnRollback += () => successorRollbacks++;
                        var before = Rows(connection, owner);
                        var cached = ReadPermissions(owner);
                        Receipt.Failure? error = null;
                        try { Update(scope.ServiceProvider, predecessor, owner, shape == "empty" ? [] : [ReplacementKey]); }
                        catch (InvalidOperationException ex) when (ex.Message == OwnershipError) { error = Receipt.Failure.From(ex); }
                        var afterRejected = Rows(connection, owner);
                        var visibleAfterRejected = Rows(observer, owner);
                        var active = ReferenceEquals(successorTransaction, connection.GetCurrentActualTransaction()) && successorTransaction?.Connection != null;
                        var predecessorEvents = predecessorCommits == (completion == "commit" ? 1 : 0) && predecessorRollbacks == (completion == "dispose" ? 1 : 0);
                        receipt.Check("PG01-07", "permission-lifecycle/" + kind + "/" + scenario + "/rejected",
                            error != null && before.Length == 1 && before[0].Key == OriginalKey && before[0].Granted &&
                            before.SequenceEqual(afterRejected) && before.SequenceEqual(visibleAfterRejected) && active && predecessorEvents &&
                            predecessor.HasStartedTransaction && completedBeforeSuccessor && !ReferenceEquals(predecessor, successor) &&
                            ReferenceEquals(predecessor.Connection, successor.Connection) && ExpectedPermissions(cached, owner, false),
                            "Completed predecessor's first permission use rejects; same wrapped connection has a different live successor owner; rows and native owner remain intact",
                            new { binding, completion, shape, firstPermissionUse = true, error, predecessor.HasStartedTransaction, active,
                                completedBeforeSuccessor, providerTransactionReused, cachedUserPresent = cached.UserItem != null, cachedRolePresent = cached.RoleItem != null,
                                sameConnection = ReferenceEquals(predecessor.Connection, successor.Connection), predecessorCommits, predecessorRollbacks,
                                before, afterRejected, visibleAfterRejected, cache = cached.Values, cached.Generations });

                        Update(scope.ServiceProvider, successor, owner, [ReplacementKey]);
                        var pending = Rows(connection, owner);
                        var visiblePending = Rows(observer, owner);
                        var pendingCache = ReadPermissions(owner);
                        var noEarlyEvents = successorCommits == 0 && successorRollbacks == 0;
                        var commit = shape == "empty";
                        if (commit) successor.Commit(); else successor.Dispose();
                        var completionGenerations = Generations(owner);
                        var finalCache = ReadPermissions(owner);
                        var persisted = Rows(observer, owner);
                        receipt.Check("PG01-07", "permission-lifecycle/" + kind + "/" + scenario + "/successor-" + (commit ? "commit" : "rollback"),
                            pending.Length == 1 && pending[0].Key == ReplacementKey && pending[0].Granted && before.SequenceEqual(visiblePending) &&
                            SameCache(cached, pendingCache) && noEarlyEvents && successorCommits == (commit ? 1 : 0) && successorRollbacks == (commit ? 0 : 1) &&
                            predecessorCommits == (completion == "commit" ? 1 : 0) && predecessorRollbacks == (completion == "dispose" ? 1 : 0) &&
                            persisted.SequenceEqual(commit ? pending : before) && CompletedCache(cached, completionGenerations, finalCache, owner, commit),
                            commit ? "Successor commits its rows and exactly its native completion; real permission caches reload after all relevant generations expire" :
                                "Successor rollback restores rows, fires only its native rollback and leaves real permission caches/generations unchanged",
                            new { pending, visiblePending, persisted, noEarlyEvents, successorCommits, successorRollbacks, predecessorCommits, predecessorRollbacks,
                                beforeCache = cached.Values, pendingCache = pendingCache.Values, finalCache = finalCache.Values,
                                beforeGenerations = cached.Generations, completionGenerations, afterGenerations = finalCache.Generations });
                    }

            foreach (var shape in new[] { "empty", "replacement" })
            {
                var owner = await CreateOwner(role, "unbound_" + shape);
                using var scope = services.CreateScope(); using var connection = connections.NewByKey("Default");
                using var native = new UnitOfWork(connection);
                var transaction = connection.GetCurrentActualTransaction();
                var before = Rows(connection, owner);
                Receipt.Failure? error = null;
                try { Update(scope.ServiceProvider, native, owner, shape == "empty" ? [] : [ReplacementKey]); }
                catch (InvalidOperationException ex) when (ex.Message == OwnershipError) { error = Receipt.Failure.From(ex); }
                var after = Rows(connection, owner);
                var active = ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                native.Commit();
                receipt.Check("PG01-07", "permission-lifecycle/" + kind + "/unbound/" + shape,
                    error != null && active && before.SequenceEqual(after) && before.SequenceEqual(Rows(observer, owner)),
                    "A fresh unbound native caller cannot invent creation-bound ownership on first use; rejection preserves its usable transaction", new { error, active, before, after });
            }

            foreach (var commit in new[] { true, false })
            {
                var completion = commit ? "commit" : "rollback";
                var owner = await CreateOwner(role, "endpoint_" + completion);
                var before = Rows(observer, owner);
                var cached = ReadPermissions(owner);
                using var scope = services.CreateScope();
                var type = role ? typeof(RolePermissionEndpoint) : typeof(UserPermissionEndpoint);
                var descriptor = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                    .OfType<ControllerActionDescriptor>().Single(x => x.ControllerTypeInfo.AsType() == type && x.ActionName == "Update");
                var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
                var action = new ActionContext(http, new RouteData(), descriptor);
                await using ServiceEndpoint endpoint = role ? new RolePermissionEndpoint() : new UserPermissionEndpoint();
                endpoint.ControllerContext = new ControllerContext(action);
                var executing = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), endpoint);
                var commits = 0; var rollbacks = 0; var bound = false; var noEarlyEvents = false;
                PermissionRow[] pending = []; PermissionRow[] visiblePending = [];
                CachedPermissions? pendingCache = null;
                var callbackRan = false; var callbackSuccessorUsable = false; var callbackSameConnection = false;
                var callbackSuccessorRollbacks = 0; var callbackTransactionReused = false;
                PermissionRow[] callbackBefore = []; PermissionRow[] callbackAfterRejected = []; PermissionRow[] callbackPending = []; PermissionRow[] callbackAfterRollback = [];
                Receipt.Failure? callbackError = null;
                var failure = commit ? null : new InvalidOperationException("Fixture action failed after its permission update.");
                ActionExecutedContext? executed = null;
                await endpoint.OnActionExecutionAsync(executing, () =>
                {
                    var supplied = (IUnitOfWork)executing.ActionArguments["uow"]!;
                    bound = supplied is BusinessUnitOfWork;
                    supplied.OnCommit += () => commits++;
                    supplied.OnRollback += () => rollbacks++;
                    var originalTransaction = supplied.Connection.GetCurrentActualTransaction();
                    void DuringNativeCompletion()
                    {
                        // The native endpoint owns completion and has not yet closed its connection.
                        // A wrapper-only Commit/Dispose flag cannot satisfy this callback's rejection.
                        callbackRan = true;
                        using var successor = BusinessUnitOfWork.Begin(supplied.Connection);
                        successor.OnRollback += () => callbackSuccessorRollbacks++;
                        callbackSameConnection = ReferenceEquals(supplied.Connection, successor.Connection);
                        callbackTransactionReused = ReferenceEquals(originalTransaction, successor.Connection.GetCurrentActualTransaction());
                        callbackBefore = Rows(successor.Connection, owner);
                        try { Update(scope.ServiceProvider, supplied, owner, []); }
                        catch (InvalidOperationException ex) when (ex.Message == OwnershipError) { callbackError = Receipt.Failure.From(ex); }
                        callbackAfterRejected = Rows(successor.Connection, owner);
                        var next = commit ? OriginalKey : ReplacementKey;
                        Update(scope.ServiceProvider, successor, owner, [next]);
                        callbackPending = Rows(successor.Connection, owner);
                        successor.Dispose();
                        callbackAfterRollback = Rows(supplied.Connection, owner);
                        callbackSuccessorUsable = callbackPending.Length == 1 && callbackPending[0].Key == next && callbackPending[0].Granted &&
                            callbackBefore.SequenceEqual(callbackAfterRollback) && callbackSuccessorRollbacks == 1;
                    }
                    if (commit) supplied.OnCommit += DuringNativeCompletion;
                    else supplied.OnRollback += DuringNativeCompletion;
                    SaveResponse response = role ? ((RolePermissionEndpoint)endpoint).Update(supplied, new() { RoleID = owner.Id, Permissions = [ReplacementKey] }) :
                        ((UserPermissionEndpoint)endpoint).Update(supplied, new() { UserID = owner.Id, Permissions = [new() { PermissionKey = ReplacementKey, Granted = true }] });
                    pending = Rows(supplied.Connection, owner);
                    visiblePending = Rows(observer, owner);
                    pendingCache = ReadPermissions(owner);
                    noEarlyEvents = commits == 0 && rollbacks == 0;
                    executed = new ActionExecutedContext(action, [], endpoint) { Result = new ObjectResult(response), Exception = failure };
                    return Task.FromResult(executed);
                });
                var completionGenerations = Generations(owner);
                var finalCache = ReadPermissions(owner);
                var persisted = Rows(observer, owner);
                receipt.Check("PG01-07", "permission-lifecycle/" + kind + "/endpoint/" + completion,
                    bound && ExpectedPermissions(cached, owner, false) && pending.Length == 1 && pending[0].Key == ReplacementKey && pending[0].Granted &&
                    before.SequenceEqual(visiblePending) && pendingCache != null && SameCache(cached, pendingCache) && noEarlyEvents &&
                    commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1) && ReferenceEquals(executed?.Exception, failure) &&
                    persisted.SequenceEqual(commit ? pending : before) && CompletedCache(cached, completionGenerations, finalCache, owner, commit),
                    "Actual permission endpoint/filter supplies a creation-bound adapter and its native async completion owns rows, callbacks and real cache generations",
                    new { bound, completion, commits, rollbacks, noEarlyEvents, before, pending, visiblePending, persisted,
                        beforeCache = cached.Values, finalCache = finalCache.Values, beforeGenerations = cached.Generations, completionGenerations, afterGenerations = finalCache.Generations });
                receipt.Check("PG01-07", "permission-lifecycle/" + kind + "/endpoint/" + completion + "-callback",
                    callbackRan && callbackSameConnection && callbackError != null && callbackBefore.Length == 1 &&
                    callbackBefore[0].Key == (commit ? ReplacementKey : OriginalKey) && callbackBefore[0].Granted &&
                    callbackBefore.SequenceEqual(callbackAfterRejected) && callbackSuccessorUsable,
                    "Native completion marks the adapter before consumer callbacks: completed supplied owner rejects, rows remain unchanged, and a same-connection successor mutates/rolls back normally",
                    new { callbackRan, callbackSameConnection, callbackTransactionReused, callbackError, callbackBefore, callbackAfterRejected,
                        callbackPending, callbackAfterRollback, callbackSuccessorUsable, callbackSuccessorRollbacks });
            }
        }
    }

    private static void Update(IServiceProvider services, IUnitOfWork uow, Owner owner, string[] keys)
    {
        var context = services.GetRequiredService<IRequestContext>();
        if (owner.Role) new RolePermissionRepository(context).Update(uow, new() { RoleID = owner.Id, Permissions = [.. keys] });
        else new UserPermissionRepository(context).Update(uow, new() { UserID = owner.Id,
            Permissions = keys.Select(key => new UserPermissionRow { PermissionKey = key, Granted = true }).ToList() });
    }

    private static PermissionRow[] Rows(IDbConnection connection, Owner owner)
    {
        using var command = connection.CreateCommand();
        command.Transaction = connection.GetCurrentActualTransaction();
        command.CommandText = owner.Role ? "SELECT \"RolePermissionId\",\"PermissionKey\",true FROM dbo.\"RolePermissions\" WHERE \"RoleId\"=@owner ORDER BY \"RolePermissionId\"" :
            "SELECT \"UserPermissionId\",\"PermissionKey\",\"Granted\" FROM dbo.\"UserPermissions\" WHERE \"UserId\"=@owner ORDER BY \"UserPermissionId\"";
        var parameter = command.CreateParameter(); parameter.ParameterName = "owner"; parameter.DbType = DbType.Int32; parameter.Value = owner.Id;
        command.Parameters.Add(parameter);
        using var reader = command.ExecuteReader();
        List<PermissionRow> rows = [];
        while (reader.Read()) rows.Add(new(reader.GetInt64(0), reader.GetString(1), reader.GetBoolean(2)));
        return rows.ToArray();
    }
}
