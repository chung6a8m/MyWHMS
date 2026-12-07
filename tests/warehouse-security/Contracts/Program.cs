using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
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
    var scope = new WarehouseScope(new FixtureContext(Principal(userId), permissions));
    var unauthenticated = new WarehouseScope(new FixtureContext(new ClaimsPrincipal(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture))])), permissions));

    Check("unassigned principal cannot list either warehouse", Visible(scope, connection, first, second).Length == 0);
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, first));
    Reject("WarehouseScopeDenied", () => scope.RequireAll(connection, WarehousePermissionKeys.Update));

    AddGrant(connection, userId, first);
    Check("one grant returns only that warehouse", Visible(scope, connection, first, second).SequenceEqual([first]));
    Check("unauthenticated claim cannot use stored scope", Visible(unauthenticated, connection, first, second).Length == 0);
    scope.Require(connection, WarehousePermissionKeys.Update, first, first);
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, first, second));
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update));
    Reject("WarehouseScopeDenied", () => scope.RequireAll(connection, WarehousePermissionKeys.Update));

    AddGrant(connection, userId, second);
    scope.Require(connection, WarehousePermissionKeys.Update, second, first);
    Check("scope check requires both warehouses and ignores duplicates", Visible(scope, connection, first, second).SequenceEqual([first, second]));

    using (var protectedConnection = OpenConnection(configured.ConnectionString))
    using (var unitOfWork = new UnitOfWork(protectedConnection))
    using (var revocationConnection = OpenConnection(configured.ConnectionString))
    {
        scope.Require(unitOfWork.Connection, WarehousePermissionKeys.Update, first);
        Execute(revocationConnection, "SET LOCK_TIMEOUT 1000;");
        try
        {
            Revoke(revocationConnection, userId, first);
            throw new InvalidOperationException("Revocation changed a grant used by the in-flight transaction.");
        }
        catch (SqlException exception) when (exception.Number == 1222)
        {
            Console.WriteLine("PASS an authorized transaction holds the grant against concurrent revocation");
        }
    }

    Revoke(connection, userId, first);
    Check("the next request sees committed revocation", Visible(scope, connection, first, second).SequenceEqual([second]));
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, first, second));

    AddGrant(connection, userId, null);
    scope.RequireAll(connection, WarehousePermissionKeys.Update);
    scope.Require(connection, WarehousePermissionKeys.Update, first, second);
    Check("explicit all scope expands to both warehouses", Visible(scope, connection, first, second).SequenceEqual([first, second]));
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, int.MaxValue));
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, 0));
    Reject("AccessDenied", () => scope.Require(connection, WarehousePermissionKeys.Post, first, second));
    Reject("AccessDenied", () => scope.RequireAll(connection, WarehousePermissionKeys.Create));

    Execute(connection, "UPDATE dbo.Users SET IsActive = 0 WHERE UserId = @UserId;", ("@UserId", userId));
    Check("inactive principal loses list scope immediately", Visible(scope, connection, first, second).Length == 0);
    Reject("WarehouseScopeDenied", () => scope.Require(connection, WarehousePermissionKeys.Update, first));
    Reject("WarehouseScopeDenied", () => scope.RequireAll(connection, WarehousePermissionKeys.Update));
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

static void Revoke(IDbConnection connection, int userId, int warehouseId) => Execute(connection,
    "DELETE dbo.UserWarehouseGrant WHERE UserId = @UserId AND WarehouseId = @WarehouseId;",
    ("@UserId", userId), ("@WarehouseId", warehouseId));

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

static void Reject(string code, Action run)
{
    try
    {
        run();
    }
    catch (ValidationError error) when (error.ErrorCode == code)
    {
        Console.WriteLine($"PASS rejected {code}");
        return;
    }
    throw new InvalidOperationException($"Expected rejection {code}.");
}

sealed class FixturePermissions : IPermissionService
{
    public HashSet<string> Keys { get; } = new(StringComparer.Ordinal);
    public bool HasPermission(string permission) => Keys.Contains(permission);
}

sealed record FixtureContext(ClaimsPrincipal? User, IPermissionService Permissions) : IRequestContext
{
    public IBehaviorProvider Behaviors => throw new NotSupportedException();
    public ITwoLevelCache Cache => throw new NotSupportedException();
    public ITextLocalizer Localizer => NullTextLocalizer.Instance;
}
