using System.Collections;
using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.Caching.Distributed;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Options;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;

var configured = new SqlConnectionStringBuilder(Environment.GetEnvironmentVariable("MYWHMS_MASTERDATA_SQL") ?? "");
if (!Regex.IsMatch(configured.DataSource, @"\A\(localdb\)\\MyWhms01B_[0-9a-f]{32}\z") ||
    configured.InitialCatalog != "MasterDataFresh" || !configured.IntegratedSecurity ||
    !string.IsNullOrEmpty(configured.UserID) || !string.IsNullOrEmpty(configured.Password))
    throw new InvalidOperationException("Supply the acceptance runner's disposable LocalDB connection.");

using var connection = OpenConnection(configured.ConnectionString);
var suffix = Guid.NewGuid().ToString("N");
var name = "scope-contract-" + suffix;
var userId = (int)Execute(connection, """
    INSERT dbo.Users (Username, NormalizedUsername, DisplayName, Source, PasswordHash, PasswordSalt, InsertDate, InsertUserId)
    OUTPUT inserted.UserId
    VALUES (@Name, @NormalizedName, @Name, 'site', 'fixture', 'fixture', SYSUTCDATETIME(), 1);
    """, ("@Name", name), ("@NormalizedName", name.ToUpperInvariant()))!;
var first = CreateWarehouse(connection, name + "-A");
var second = CreateWarehouse(connection, name + "-B");
try
{
    var permissions = new FixturePermissions();
    permissions.Keys.Add(WarehousePermissionKeys.Update);
    using var memoryCache = new MemoryCache(new MemoryCacheOptions());
    var cache = new TwoLevelCache(memoryCache, new MemoryDistributedCache(Options.Create(new MemoryDistributedCacheOptions())));
    var context = new FixtureContext(Principal(userId), permissions, cache);
    var scope = new WarehouseScope(context);
    var unauthenticated = new WarehouseScope(new FixtureContext(new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture))])), permissions, cache));

    void Authorize(params int[] warehouses)
    {
        using var unitOfWork = BusinessUnitOfWork.Begin(connection);
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Update, warehouses);
    }

    void AuthorizeAll(string permission = WarehousePermissionKeys.Update)
    {
        using var unitOfWork = BusinessUnitOfWork.Begin(connection);
        scope.RequireAllForWrite(unitOfWork, permission);
    }

    Check("unassigned principal cannot list either warehouse", Visible(scope, connection, first, second).Length == 0);
    Reject("01R-SCOPE-03", "specific write with no grant", "WarehouseScopeDenied", () => Authorize(first));
    Reject("01R-SCOPE-03", "all-scope write with no grant", "WarehouseScopeDenied", () => AuthorizeAll());

    AddGrant(connection, userId, first);
    var transactionless = new TransactionlessUnitOfWork(connection);
    RejectTransactionless("specific write without a transaction", () => scope.RequireForWrite(transactionless, WarehousePermissionKeys.Update, first));
    RejectTransactionless("all-scope write without a transaction", () => scope.RequireAllForWrite(transactionless, WarehousePermissionKeys.Update));
    using (var completed = BusinessUnitOfWork.Begin(connection))
    {
        completed.Commit();
        RejectTransactionless("specific write after commit", () => scope.RequireForWrite(completed, WarehousePermissionKeys.Update, first));
    }
    var disposed = BusinessUnitOfWork.Begin(connection);
    disposed.Dispose();
    RejectTransactionless("specific write after rollback", () => scope.RequireForWrite(disposed, WarehousePermissionKeys.Update, first));
    using (var unbound = new UnitOfWork(connection))
        RejectTransactionless("F8-TXN-OWN authorization without a bound unit of work",
            () => scope.RequireForWrite(unbound, WarehousePermissionKeys.Update, first));
    var staleScopeFailures = 0;
    foreach (var commit in new[] { true, false })
    {
        var outcome = commit ? "commit" : "rollback";
        using var firstWork = BusinessUnitOfWork.Begin(connection);
        if (commit)
            firstWork.Commit();
        else
            firstWork.Dispose();

        using var successor = BusinessUnitOfWork.Begin(connection);
        try
        {
            scope.RequireForWrite(firstWork, WarehousePermissionKeys.Update, first);
            Console.WriteLine($"FAIL F8-TXN-OWN stale authorization after {outcome} with a live successor");
            staleScopeFailures++;
        }
        catch (InvalidOperationException)
        {
            Console.WriteLine($"PASS F8-TXN-OWN stale authorization after {outcome} with a live successor");
        }

        scope.RequireForWrite(successor, WarehousePermissionKeys.Update, first);
        Check($"F8-TXN-OWN successor authorizes normally after the first unit's {outcome}",
            (int)Execute(connection, "SELECT @@TRANCOUNT;")! == 1);
    }
    if (staleScopeFailures > 0)
        throw new InvalidOperationException($"F8-TXN-OWN accepted {staleScopeFailures} stale authorization handles.");
    Check("one grant returns only that warehouse", Visible(scope, connection, first, second).SequenceEqual([first]));
    Check("unauthenticated claim cannot use stored scope", Visible(unauthenticated, connection, first, second).Length == 0);
    Authorize(first, first);
    Reject("01R-SCOPE-03", "one granted warehouse does not authorize a second warehouse", "WarehouseScopeDenied", () => Authorize(first, second));
    Reject("01R-SCOPE-02", "empty warehouse intent", "WarehouseScopeDenied", () => Authorize());
    Reject("01R-SCOPE-02", "null warehouse intent", "WarehouseScopeDenied", () => Authorize(null!));
    Reject("01R-SCOPE-03", "a specific grant cannot authorize all warehouses", "WarehouseScopeDenied", () => AuthorizeAll());

    AddGrant(connection, userId, second);
    Authorize(second, first, first);
    Check("01R-SCOPE-03 both grants allow the reverse-ordered, duplicate write intent",
        Visible(scope, connection, first, second).SequenceEqual([first, second]));

    const string committedDescription = "Committed while specific grant was held";
    await CheckWriteRace(configured.ConnectionString, connection, context, scope, userId, first,
        specific: true, commit: true, committedDescription);
    Check("01R-SCOPE-04 the next read sees the committed specific-grant revocation",
        Visible(scope, connection, first, second).SequenceEqual([second]));
    Reject("01R-SCOPE-04", "committed revocation precedes the next write authorization", "WarehouseScopeDenied", () => Authorize(first, second));
    await RejectUpdate(configured.ConnectionString, connection, context, scope, first, committedDescription);

    AddGrant(connection, userId, null);
    AuthorizeAll();
    Authorize(first, second);
    Check("explicit all scope expands to both warehouses", Visible(scope, connection, first, second).SequenceEqual([first, second]));
    Reject("01R-SCOPE-02", "all grant with nonexistent warehouse", "WarehouseScopeDenied", () => Authorize(int.MaxValue));
    Reject("01R-SCOPE-02", "nonpositive warehouse intent", "WarehouseScopeDenied", () => Authorize(first, 0));
    Reject("01R-SCOPE-03", "scope without functional Post permission", "AccessDenied", () =>
    {
        using var unitOfWork = BusinessUnitOfWork.Begin(connection);
        scope.RequireForWrite(unitOfWork, WarehousePermissionKeys.Post, first, second);
    });
    Reject("01R-SCOPE-03", "all scope without functional Create permission", "AccessDenied", () => AuthorizeAll(WarehousePermissionKeys.Create));

    await CheckWarehouseExistenceLock(configured.ConnectionString, connection, scope, name + "-C");
    await CheckWriteRace(configured.ConnectionString, connection, context, scope, userId, first,
        specific: false, commit: false, committedDescription);
    Reject("01R-SCOPE-05", "next request loses the all grant", "WarehouseScopeDenied", () => AuthorizeAll());
    await RejectUpdate(configured.ConnectionString, connection, context, scope, first, committedDescription);

    AddGrant(connection, userId, null);
    Execute(connection, "UPDATE dbo.Users SET IsActive = 0 WHERE UserId = @UserId;", ("@UserId", userId));
    Check("inactive principal loses list scope immediately", Visible(scope, connection, first, second).Length == 0);
    Reject("01R-SCOPE-03", "inactive account cannot authorize a specific write", "WarehouseScopeDenied", () => Authorize(first));
    Reject("01R-SCOPE-03", "inactive account cannot authorize an all-scope write", "WarehouseScopeDenied", () => AuthorizeAll());
}
finally
{
    Execute(connection, "DELETE dbo.UserWarehouseGrant WHERE UserId = @UserId; DELETE dbo.Users WHERE UserId = @UserId;",
        ("@UserId", userId));
    Execute(connection, "DELETE dbo.Warehouse WHERE Id IN (@First, @Second);", ("@First", first), ("@Second", second));
}

static ClaimsPrincipal Principal(int userId) => new(new ClaimsIdentity(
    [new Claim(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture))], "LocalFixture"));

static WrappedConnection OpenConnection(string connectionString) =>
    new(new SqlConnection(connectionString), SqlServer2012Dialect.Instance);

static int CreateWarehouse(IDbConnection connection, string name) => (int)Execute(connection,
    "INSERT dbo.Warehouse (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

static void AddGrant(IDbConnection connection, int userId, int? warehouseId) => Execute(connection,
    "INSERT dbo.UserWarehouseGrant (UserId, WarehouseId, AllWarehouses) VALUES (@UserId, @WarehouseId, @All);",
    ("@UserId", userId), ("@WarehouseId", warehouseId), ("@All", warehouseId is null));

static async Task CheckWriteRace(string connectionString, IDbConnection observer, FixtureContext context,
    WarehouseScope scope, int userId, int warehouse, bool specific, bool commit, string committedDescription)
{
    var test = specific ? "01R-SCOPE-04" : "01R-SCOPE-05";
    var description = commit ? committedDescription : "This write must roll back";
    using var writer = OpenConnection(connectionString);
    using var work = BusinessUnitOfWork.Begin(writer);
    var handler = new WarehouseSaveHandler(context, scope);
    await handler.UpdateAsync(work, new SaveRequest<WarehouseRow>
    {
        EntityId = warehouse,
        Entity = new() { Description = description }
    });
    Check($"{test} the real Warehouse Update handler writes inside the transaction",
        WarehouseDescription(writer, warehouse) == description);

    await using var revoker = new SqlConnection(connectionString);
    await revoker.OpenAsync();
    using var revoke = new SqlCommand("""
        DELETE dbo.UserWarehouseGrant WHERE UserId = @UserId AND
            (WarehouseId = @WarehouseId OR (@WarehouseId IS NULL AND AllWarehouses = 1));
        """, revoker) { CommandTimeout = 15 };
    revoke.Parameters.Add("@UserId", SqlDbType.Int).Value = userId;
    revoke.Parameters.Add("@WarehouseId", SqlDbType.Int).Value = specific ? warehouse : DBNull.Value;

    var waiting = revoke.ExecuteNonQueryAsync();
    var grantKind = specific ? "specific grant" : "all-warehouses grant";
    await AssertBlocked(observer, writer, revoker.ServerProcessId, waiting, test, $"{grantKind} revocation");
    if (commit)
        work.Commit();
    else
        work.Dispose();
    Check($"{test} {grantKind} revocation completes after {(commit ? "commit" : "rollback")}",
        await waiting == 1);
    Check($"{test} persisted warehouse description matches the transaction outcome",
        WarehouseDescription(observer, warehouse) == committedDescription);
}

static async Task CheckWarehouseExistenceLock(string connectionString, IDbConnection observer,
    WarehouseScope scope, string name)
{
    var warehouse = CreateWarehouse(observer, name);
    try
    {
        using var writer = OpenConnection(connectionString);
        using var work = BusinessUnitOfWork.Begin(writer);
        scope.RequireForWrite(work, WarehousePermissionKeys.Update, warehouse);

        await using var remover = new SqlConnection(connectionString);
        await remover.OpenAsync();
        using var delete = new SqlCommand("DELETE dbo.Warehouse WHERE Id = @Id;", remover) { CommandTimeout = 15 };
        delete.Parameters.Add("@Id", SqlDbType.Int).Value = warehouse;
        var waiting = delete.ExecuteNonQueryAsync();
        await AssertBlocked(observer, writer, remover.ServerProcessId, waiting, "01R-SCOPE-06", "warehouse deletion under all-warehouses scope");
        work.Commit();
        Check("01R-SCOPE-06 warehouse deletion completes after authorization commits",
            await waiting == 1 && (int)Execute(observer, "SELECT COUNT(*) FROM dbo.Warehouse WHERE Id = @Id;", ("@Id", warehouse))! == 0);
    }
    finally
    {
        Execute(observer, "DELETE dbo.Warehouse WHERE Id = @Id;", ("@Id", warehouse));
    }
}

static async Task AssertBlocked(IDbConnection observer, IDbConnection writer, int waiterId, Task waiting, string test, string operation)
{
    var writerId = Execute(writer, "SELECT @@SPID;");
    var limit = Stopwatch.StartNew();
    while (!waiting.IsCompleted && limit.Elapsed < TimeSpan.FromSeconds(5))
    {
        if (Execute(observer, """
            SELECT 1 FROM sys.dm_exec_requests
            WHERE session_id = @Waiter AND blocking_session_id = @Writer AND LEFT(wait_type, 6) = 'LCK_M_';
            """, ("@Waiter", waiterId), ("@Writer", writerId)) is 1)
        {
            Check($"{test} SQL reports {operation} blocked by the write transaction", true);
            return;
        }
        await Task.Delay(20);
    }
    if (waiting.IsCompleted)
        await waiting;
    throw new InvalidOperationException($"FAIL {test} SQL did not report {operation} blocked by the writer.");
}

static async Task RejectUpdate(string connectionString, IDbConnection observer, FixtureContext context,
    WarehouseScope scope, int warehouse, string committedDescription)
{
    using var writer = OpenConnection(connectionString);
    using var work = BusinessUnitOfWork.Begin(writer);
    var handler = new WarehouseSaveHandler(context, scope);
    try
    {
        await handler.UpdateAsync(work, new SaveRequest<WarehouseRow>
        {
            EntityId = warehouse,
            Entity = new() { Description = "Unexpected denied update" }
        });
        throw new InvalidOperationException("FAIL 01R-SCOPE-07 the warehouse update succeeded after revocation.");
    }
    catch (ValidationError error) when (error.ErrorCode == "EntityNotFound")
    {
        work.Dispose();
        Check("01R-SCOPE-07 revoked Warehouse Update leaves the persisted description unchanged",
            WarehouseDescription(observer, warehouse) == committedDescription);
    }
}

static string? WarehouseDescription(IDbConnection connection, int warehouse) =>
    Execute(connection, "SELECT Description FROM dbo.Warehouse WHERE Id = @Id;", ("@Id", warehouse)) as string;

static object? Execute(IDbConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
    SqlHelper.ExecuteScalar(connection, sql, parameters.ToDictionary(item => item.Name, item => item.Value));

static int[] Visible(WarehouseScope scope, IDbConnection connection, int first, int second)
{
    var row = new WarehouseRow();
    var fields = WarehouseRow.Fields;
    var query = new SqlQuery().From(row).Select(fields.Id).Where(fields.Id.In([first, second]))
        .Where(scope.Filter(fields.Id)).OrderBy(fields.Id);
    using var reader = query.ExecuteReader(connection);
    var visible = new List<int>();
    while (reader.Read())
        visible.Add(reader.GetInt32(0));
    return visible.ToArray();
}

static void Check(string test, bool passed)
{
    if (!passed)
        throw new InvalidOperationException(test);
    Console.WriteLine($"PASS {test}");
}

static void Reject(string test, string intent, string code, Action run)
{
    try
    {
        run();
    }
    catch (ValidationError error) when (error.ErrorCode == code)
    {
        Console.WriteLine($"PASS {test} {intent} rejected with {code}");
        return;
    }
    throw new InvalidOperationException($"FAIL {test} {intent}: expected {code}.");
}

static void RejectTransactionless(string intent, Action authorize)
{
    try
    {
        authorize();
    }
    catch (InvalidOperationException)
    {
        Console.WriteLine($"PASS 01R-SCOPE-01 {intent} rejected");
        return;
    }
    throw new InvalidOperationException($"FAIL 01R-SCOPE-01 expected rejection for {intent}.");
}

sealed class FixturePermissions : IPermissionService
{
    public HashSet<string> Keys { get; } = new(StringComparer.Ordinal);
    public bool HasPermission(string permission) => Keys.Contains(permission);
}

sealed record FixtureContext(ClaimsPrincipal? User, IPermissionService Permissions, ITwoLevelCache Cache) : IRequestContext
{
    public IBehaviorProvider Behaviors { get; } = new NoWarehouseBehaviors();
    public ITextLocalizer Localizer => NullTextLocalizer.Instance;
}

sealed class NoWarehouseBehaviors : IBehaviorProvider
{
    public IEnumerable Resolve(Type handlerType, Type rowType, Type behaviorType) => Array.Empty<object>();
}

sealed class TransactionlessUnitOfWork(IDbConnection connection) : IUnitOfWork
{
    public IDbConnection Connection => connection;
    public event Action OnCommit { add { } remove { } }
    public event Action OnRollback { add { } remove { } }
}
