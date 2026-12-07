using System.Data;
using System.Globalization;
using System.Security.Claims;
using Microsoft.Data.SqlClient;
using MyWHMS.Inventory;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;

internal static class InventoryFixture
{
    public static QuantityMovement WithZeroAcquisitionCost(QuantityMovement movement) =>
        movement.QuantityDelta > 0 && movement.AcquisitionUnitCost is null
            ? movement with { AcquisitionUnitCost = 0m }
            : movement;

    public static WrappedConnection OpenConnection(string connectionString)
    {
        var connection = new WrappedConnection(new SqlConnection(connectionString), SqlServer2012Dialect.Instance);
        connection.EnsureOpen();
        return connection;
    }

    public static object? Execute(IDbConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
        SqlHelper.ExecuteScalar(connection, sql, parameters.ToDictionary(item => item.Name, item => item.Value));

    public static int CreateWarehouse(IDbConnection connection, string name) =>
        (int)Execute(connection, "INSERT dbo.Warehouse (Name) OUTPUT inserted.Id VALUES (@Name);", ("@Name", name))!;

    public static int CreateUser(IDbConnection connection, string name) =>
        (int)Execute(connection, """
            INSERT dbo.Users (Username, NormalizedUsername, DisplayName, Source, PasswordHash, PasswordSalt, InsertDate, InsertUserId)
            OUTPUT inserted.UserId
            VALUES (@Name, @NormalizedName, @Name, 'site', 'fixture', 'fixture', SYSUTCDATETIME(), 1);
            """, ("@Name", name), ("@NormalizedName", name.ToUpperInvariant()))!;

    public static int CreateProduct(IDbConnection connection, string number, int baseUnit, int group, bool physical = true) =>
        (int)Execute(connection, """
            INSERT dbo.Product (Number, Name, BaseUnitMeasureId, ProductGroupId, Physical)
            OUTPUT inserted.Id VALUES (@Number, @Number, @Unit, @Group, @Physical);
            """, ("@Number", number), ("@Unit", baseUnit), ("@Group", group), ("@Physical", physical))!;

    public static void AddGrant(IDbConnection connection, int userId, int warehouseId) =>
        Execute(connection, "INSERT dbo.UserWarehouseGrant (UserId, WarehouseId) VALUES (@User, @Warehouse);",
            ("@User", userId), ("@Warehouse", warehouseId));

    public static ClaimsPrincipal Principal(int userId) => new(new ClaimsIdentity(
        [new Claim(ClaimTypes.NameIdentifier, userId.ToString(CultureInfo.InvariantCulture))], "LocalFixture"));

    public static decimal? Balance(IDbConnection connection, int warehouse, int product, int unit) =>
        (decimal?)Execute(connection, """
            SELECT OnHandQuantity FROM dbo.InventoryBalance
            WHERE WarehouseId = @Warehouse AND ProductId = @Product AND BaseUnitMeasureId = @Unit;
            """, ("@Warehouse", warehouse), ("@Product", product), ("@Unit", unit));

    public static void CheckBalance(IDbConnection connection, int warehouse, int product, int unit, decimal expected)
    {
        var actual = Balance(connection, warehouse, product, unit);
        Check(FormattableString.Invariant(
            $"02A-LEDGER-01 warehouse={warehouse} product={product} baseUnit={unit} expected={expected} actual={actual}"),
            actual == expected);
    }

    public static int LedgerRows(IDbConnection connection, QuantityPost request) =>
        (int)Execute(connection, "SELECT COUNT(*) FROM dbo.InventoryLedger WHERE OperationId = @Operation;",
            ("@Operation", request.OperationId))!;

    public static decimal? LedgerDelta(IDbConnection connection, QuantityPost request, long line, int warehouse, int product, int unit) =>
        (decimal?)Execute(connection, """
            SELECT QuantityDelta FROM dbo.InventoryLedger
            WHERE OperationId = @Operation AND LineId = @Line AND
                WarehouseId = @Warehouse AND ProductId = @Product AND BaseUnitMeasureId = @Unit;
            """, ("@Operation", request.OperationId), ("@Line", line), ("@Warehouse", warehouse),
            ("@Product", product), ("@Unit", unit));

    public static void CheckAbsent(IDbConnection connection, QuantityPost request, string assertion) =>
        Check(assertion + " left no operation or ledger rows", LedgerRows(connection, request) == 0 &&
            Execute(connection, "SELECT COUNT(*) FROM dbo.InventoryOperation WHERE OperationId = @Operation;",
                ("@Operation", request.OperationId)) is 0);

    public static void Check(string assertion, bool passed)
    {
        if (!passed)
            throw new InvalidOperationException($"FAIL {assertion}");
        Console.WriteLine($"PASS {assertion}");
    }

    public static void Reject(string assertion, string code, Action run)
    {
        try
        {
            run();
        }
        catch (ValidationError error) when (error.ErrorCode == code)
        {
            Console.WriteLine($"PASS {assertion} rejected with {code}");
            return;
        }
        throw new InvalidOperationException($"FAIL {assertion} was expected to reject with {code}");
    }

    public static void RejectSql(string assertion, int number, Action run)
    {
        try
        {
            run();
        }
        catch (SqlException error) when (error.Number == number)
        {
            Console.WriteLine($"PASS {assertion} rejected with SQL error {number}");
            return;
        }
        throw new InvalidOperationException($"FAIL {assertion} was expected to reject with SQL error {number}");
    }
}

internal sealed class InventoryFixtureContext(ClaimsPrincipal user, params string[] permissions) : IRequestContext
{
    public ClaimsPrincipal? User => user;
    public IPermissionService Permissions { get; } = new InventoryFixturePermissions(permissions);
    public ITextLocalizer Localizer => NullTextLocalizer.Instance;
    public ITwoLevelCache Cache => throw new NotSupportedException();
    public IBehaviorProvider Behaviors => throw new NotSupportedException();

    private sealed class InventoryFixturePermissions(string[] keys) : IPermissionService
    {
        public bool HasPermission(string permission) => keys.Contains(permission, StringComparer.Ordinal);
    }
}
