using System.Data;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Administration;
using MyWHMS.Administration.Repositories;
using MyWHMS.Common;
using Serenity.Data;
using Serenity.Services;

namespace PostgresFixture;

internal static class PermissionConcurrencyCases
{
    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        var connections = services.GetRequiredService<ISqlConnections>();
        await using var observer = await database.Open(token);
        async Task<int> Owner(bool role, string suffix)
        {
            var row = role ? await PostgresDatabase.Row(observer, "INSERT INTO dbo.\"Roles\" (\"RoleName\") VALUES (@name) RETURNING \"RoleId\"", token, PostgresDatabase.P("name", "PG concurrency " + suffix)) :
                await PostgresDatabase.Row(observer, """
                    INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                    SELECT @name,'PG concurrency fixture','site',"PasswordHash","PasswordSalt",TIMESTAMP '2020-01-02',"UserId",1,upper(@name) FROM dbo."Users" WHERE "Username"='admin' RETURNING "UserId"
                    """, token, PostgresDatabase.P("name", "pgconcurrency_" + suffix));
            return (int)row[0]!;
        }
        void Update(IServiceProvider context, IUnitOfWork uow, bool role, int owner, string[] keys, bool granted = true)
        {
            var request = context.GetRequiredService<IRequestContext>();
            if (role) new RolePermissionRepository(request).Update(uow, new() { RoleID = owner, Permissions = [.. keys] });
            else new UserPermissionRepository(request).Update(uow, new() { UserID = owner,
                Permissions = keys.Select(key => new UserPermissionRow { PermissionKey = key, Granted = granted }).ToList() });
        }
        static int Backend(IDbConnection connection)
        {
            using var command = connection.CreateCommand(); command.CommandText = "SELECT pg_backend_pid()";
            return Convert.ToInt32(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
        }
        async Task<string[]> Rows(bool role, int owner)
        {
            var table = role ? "RolePermissions" : "UserPermissions"; var field = role ? "RoleId" : "UserId";
            var grant = role ? "'true'" : "\"Granted\"::text";
            var row = await PostgresDatabase.Row(observer, $"SELECT ARRAY(SELECT \"PermissionKey\"||'|'||{grant} FROM dbo.\"{table}\" WHERE \"{field}\"=@owner ORDER BY \"PermissionKey\" COLLATE \"C\")", token, PostgresDatabase.P("owner", owner));
            return (string[])row[0]!;
        }
        async Task<bool> Blocked(int waiter, int holder, Task task)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token); deadline.CancelAfter(TimeSpan.FromSeconds(5));
            while (!task.IsCompleted)
            {
                var row = await PostgresDatabase.Row(observer, "SELECT @holder = ANY(pg_blocking_pids(@waiter))", deadline.Token,
                    PostgresDatabase.P("holder", holder), PostgresDatabase.P("waiter", waiter));
                if ((bool)row[0]!) return true;
                await Task.Delay(25, deadline.Token);
            }
            return false;
        }
        foreach (var role in new[] { false, true })
        {
            var kind = role ? "role" : "user";
            var other = await Owner(role, kind + "_other");
            foreach (var scenario in new[] { "addition", "replacement", "empty-no-op", "case-no-op", "rollback" })
            {
                var owner = await Owner(role, kind + "_" + scenario.Replace('-', '_'));
                using var scopeA = services.CreateScope(); using var connectionA = connections.NewByKey("Default");
                connectionA.SetCommandTimeout(10);
                using var first = BusinessUnitOfWork.Begin(connectionA);
                var actualIsolation = connectionA.GetCurrentActualTransaction()?.IsolationLevel;
                if (scenario is "replacement" or "case-no-op")
                {
                    Update(scopeA.ServiceProvider, first, role, owner, [scenario == "replacement" ? "Administration:Security" : "Administration:Translation"]); first.Commit();
                }
                using var replacement = scenario is "replacement" or "case-no-op" ? BusinessUnitOfWork.Begin(connectionA) : null;
                var active = replacement ?? first;
                Update(scopeA.ServiceProvider, active, role, owner, scenario == "empty-no-op" ? [] : [scenario == "case-no-op" ? "administration:translation" : "Administration:Translation"]);
                var holder = Backend(connectionA);
                var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                var second = Task.Run(() =>
                {
                    try
                    {
                        using var scope = services.CreateScope(); using var connection = connections.NewByKey("Default"); connection.SetCommandTimeout(10);
                        using var uow = BusinessUnitOfWork.Begin(connection);
                        started.SetResult(Backend(connection));
                        Update(scope.ServiceProvider, uow, role, owner, ["administration:translation"], granted: false);
                        uow.Commit();
                    }
                    catch (Exception ex) { started.TrySetException(ex); throw; }
                }, token);
                bool blocked = false, unrelated = false;
                try
                {
                    var waiter = await started.Task.WaitAsync(token);
                    blocked = await Blocked(waiter, holder, second);
                    // The same-owner request is waiting while another owner completes normally.
                    using var scopeOther = services.CreateScope(); using var connectionOther = connections.NewByKey("Default"); connectionOther.SetCommandTimeout(3);
                    using var otherUow = BusinessUnitOfWork.Begin(connectionOther);
                    Update(scopeOther.ServiceProvider, otherUow, role, other, ["Administration:Security"]); otherUow.Commit();
                    unrelated = (await Rows(role, other)).SequenceEqual(["Administration:Security|true"]) && connectionA.GetCurrentActualTransaction()?.Connection != null;
                }
                finally
                {
                    if (scenario == "rollback") active.Dispose(); else active.Commit();
                    await second.WaitAsync(token);
                }
                var observed = await Rows(role, owner);
                var expectedKey = scenario is "rollback" or "empty-no-op" ? "administration:translation" : "Administration:Translation";
                var expected = new[] { expectedKey + (role ? "|true" : "|false") };
                receipt.Check("PG01-07", "permission-concurrency/" + kind + "/" + scenario,
                    actualIsolation == IsolationLevel.ReadCommitted && blocked && unrelated && observed.SequenceEqual(expected),
                    new { isolation = "ReadCommitted", blocked = true, unrelatedOwnerCommits = true, rows = expected },
                    new { isolation = actualIsolation?.ToString(), blocked, unrelatedOwnerCommits = unrelated, rows = observed });
            }
            var isolatedOwner = await Owner(role, kind + "_rejections");
            List<object> rejections = []; bool rejectedAll = true;
            foreach (var isolation in new[] { IsolationLevel.RepeatableRead, IsolationLevel.Serializable })
            {
                using var scope = services.CreateScope(); using var connection = connections.NewByKey("Default");
                using var uow = BusinessUnitOfWork.Begin(connection, isolation);
                var actual = connection.GetCurrentActualTransaction()?.IsolationLevel;
                bool rejected = false;
                try { Update(scope.ServiceProvider, uow, role, isolatedOwner, []); }
                catch (NotSupportedException ex) when (ex.Message == "PostgreSQL permission replacement requires ReadCommitted isolation.")
                { rejected = true; rejections.Add(new { requested = isolation.ToString(), actual = actual?.ToString(), error = Receipt.Failure.From(ex) }); }
                rejectedAll &= rejected;
            }
            foreach (var completed in new[] { "commit", "dispose", "transactionless" })
            {
                using var scope = services.CreateScope(); using var connection = connections.NewByKey("Default"); connection.Open();
                using var native = completed == "transactionless" ? null : new UnitOfWork(connection);
                using var none = completed == "transactionless" ? new TransactionlessUnitOfWork(connection) : null;
                IUnitOfWork uow = (IUnitOfWork?)native ?? none!;
                if (completed == "commit") native!.Commit();
                if (completed == "dispose") native!.Dispose();
                bool rejected = false;
                try { Update(scope.ServiceProvider, uow, role, isolatedOwner, []); }
                catch (InvalidOperationException ex) when (ex.Message == "This operation requires the active transaction of a business unit of work.")
                { rejected = true; rejections.Add(new { completed, uow.HasStartedTransaction, active = connection.GetCurrentActualTransaction()?.Connection != null, error = Receipt.Failure.From(ex) }); }
                rejectedAll &= rejected;
            }
            using (var scope = services.CreateScope())
            using (var connection = connections.NewByKey("Default"))
            using (var uow = BusinessUnitOfWork.Begin(connection))
            {
                // Missing parent + empty replacement retains the preexisting no-op contract.
                Update(scope.ServiceProvider, uow, role, int.MaxValue, []); uow.Commit();
            }
            receipt.Check("PG01-07", "permission-concurrency/" + kind + "/rejections", rejectedAll && rejections.Count == 5 && (await Rows(role, isolatedOwner)).Length == 0,
                "Unsupported isolation and completed/transactionless UOW reject empty/no-op before mutation; missing parent empty stays native", rejections);
        }
    }
}
