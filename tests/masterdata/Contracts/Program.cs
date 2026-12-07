using System.Data;
using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using MyWHMS.MasterData;
using Serenity.Data;
using Serenity.Services;

var configuration = new SqlConnectionStringBuilder(
    Environment.GetEnvironmentVariable("MYWHMS_MASTERDATA_SQL")
        ?? throw new InvalidOperationException("No isolated SQL connection was provided."));
if (!configuration.IntegratedSecurity || configuration.InitialCatalog != "MasterDataFresh" ||
    !Regex.IsMatch(configuration.DataSource, @"^\(localdb\)\\MyWhms01B_[0-9a-f]{32}$"))
    throw new InvalidOperationException("The fixture requires the disposable WHMS-01B LocalDB instance.");

var connectionString = configuration.ConnectionString;
using (var connection = OpenConnection(connectionString))
using (var unitOfWork = new UnitOfWork(connection))
{
    var baseUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Base");
    var caseUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Case");
    var unrelatedUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Unrelated");
    var group = Insert(connection, "ProductGroup", ["Name"], "Snapshot Group");
    var product = Insert(connection, "Product", ["Number", "Name", "BaseUnitMeasureId", "ProductGroupId"],
        "SNAPSHOT-FIXTURE", "Snapshot Product", baseUnit, group);
    var conversionId = Insert(connection, "ProductUnitConversion", ["ProductId", "UnitMeasureId", "Factor"],
        product, caseUnit, 12.5m);

    var baseSnapshot = ProductUnitSnapshots.Capture(connection, product, baseUnit, 9999999999999.999999m);
    Require(baseSnapshot == new ProductUnitSnapshot(9999999999999.999999m, baseUnit, baseUnit, 1m,
        9999999999999.999999m), "Identity conversion preserves the full decimal(19,6) maximum");

    var snapshot = ProductUnitSnapshots.Capture(connection, product, caseUnit, 1.375m);
    UpdateFactor(connection, conversionId, 10m);
    var changed = ProductUnitSnapshots.Capture(connection, product, caseUnit, 1.375m);
    Require(snapshot == new ProductUnitSnapshot(1.375m, caseUnit, baseUnit, 12.5m, 17.1875m) &&
        changed.ConversionFactor == 10m && changed.BaseQuantity == 13.75m,
        "Changing setup preserves the earlier snapshot");

    Reject("UnknownProductUnit", () => ProductUnitSnapshots.Capture(connection, product, unrelatedUnit, 1m));
    Reject("UnknownProductUnit", () => ProductUnitSnapshots.Capture(connection, int.MaxValue, baseUnit, 1m));
    foreach (var invalid in new[] { 0m, -1m, 0.0000001m, 10000000000000m })
        Reject("InvalidInputQuantity", () => ProductUnitSnapshots.Capture(connection, product, baseUnit, invalid));

    Reject("BaseQuantityOverflow", () => ProductUnitSnapshots.Capture(connection, product, caseUnit, 1000000000000m));
    UpdateFactor(connection, conversionId, 0.000000001m);
    Require(ProductUnitSnapshots.Capture(connection, product, caseUnit, 1000m).BaseQuantity == 0.000001m,
        "Minimum stored factor can produce an exactly representable base quantity");
    Reject("InexactBaseQuantity", () => ProductUnitSnapshots.Capture(connection, product, caseUnit, 1m));
    UpdateFactor(connection, conversionId, 1.000000001m);
    Reject("InexactBaseQuantity", () => ProductUnitSnapshots.Capture(connection, product, caseUnit, 9000000000000.000001m));
}

using (var connection = OpenConnection(connectionString))
{
    var baseUnit = Insert(connection, "UnitMeasure", ["Name"], "Concurrent Base");
    var alternate = Insert(connection, "UnitMeasure", ["Name"], "Concurrent Alternate");
    var group = Insert(connection, "ProductGroup", ["Name"], "Concurrent Group");
    var product = Insert(connection, "Product", ["Number", "Name", "BaseUnitMeasureId", "ProductGroupId"],
        "SNAPSHOT-LOCK-FIXTURE", "Concurrent Product", baseUnit, group);
    var conversionId = Insert(connection, "ProductUnitConversion", ["ProductId", "UnitMeasureId", "Factor"],
        product, alternate, 5m);

    using var unitOfWork = new UnitOfWork(connection);
    var captured = ProductUnitSnapshots.Capture(connection, product, alternate, 1m);
    using var competing = OpenConnection(connectionString);
    Execute(competing, "SET LOCK_TIMEOUT 500");
    try
    {
        UpdateFactor(competing, conversionId, 8m);
        throw new Exception("The conversion changed while its confirmation snapshot was in a transaction.");
    }
    catch (SqlException error) when (error.Number == 1222)
    {
        Console.WriteLine("PASS competing conversion update waits for the snapshot transaction");
    }

    unitOfWork.Commit();
    UpdateFactor(competing, conversionId, 8m);
    Require(captured.ConversionFactor == 5m &&
        ProductUnitSnapshots.Capture(competing, product, alternate, 1m).ConversionFactor == 8m,
        "A later write affects future snapshots and preserves the committed factor");
}

using (var connection = OpenConnection(connectionString))
{
    using var noTransaction = new TransactionlessUnitOfWork(connection);
    try
    {
        DocumentNumberAllocator.Next(noTransaction, "Product");
        throw new Exception("The allocator allowed a transactionless unit of work.");
    }
    catch (InvalidOperationException)
    {
        Console.WriteLine("PASS allocator requires an active transaction");
    }

    using var unitOfWork = new UnitOfWork(connection);
    Reject("NumberSequenceUnavailable", () => DocumentNumberAllocator.Next(unitOfWork, "MissingFixtureSequence"));
    Execute(connection, "UPDATE dbo.NumberSequence SET LastValue = 2147483646 WHERE SequenceKey = 'Product'");
    Require(DocumentNumberAllocator.Next(unitOfWork, "Product") == "PRD-2147483647",
        "The final representable sequence number is allocatable");
    Reject("NumberSequenceUnavailable", () => DocumentNumberAllocator.Next(unitOfWork, "Product"));
}

string Allocate(bool commit)
{
    using var connection = OpenConnection(connectionString);
    using var unitOfWork = new UnitOfWork(connection);
    var number = DocumentNumberAllocator.Next(unitOfWork, "Product");
    if (commit)
        unitOfWork.Commit();
    return number;
}

int lastValue;
using (var connection = OpenConnection(connectionString))
    lastValue = (int)Execute(connection, "SELECT LastValue FROM dbo.NumberSequence WHERE SequenceKey = 'Product'")!;

var rolledBack = Allocate(false);
var allocations = await Task.WhenAll(Enumerable.Range(0, 12).Select(_ => Task.Run(() => Allocate(true))));
var expected = Enumerable.Range(lastValue + 1, 12).Select(value => $"PRD-{value.ToString("D6", CultureInfo.InvariantCulture)}").ToArray();
Require(rolledBack == expected[0] && allocations.Order(StringComparer.Ordinal).SequenceEqual(expected),
    "Twelve independent committed transactions allocate unique consecutive numbers after rollback");

static WrappedConnection OpenConnection(string connectionString)
{
    var connection = new WrappedConnection(new SqlConnection(connectionString), SqlServer2012Dialect.Instance);
    connection.EnsureOpen();
    return connection;
}

static int Insert(IDbConnection connection, string table, string[] columns, params object[] values)
{
    var names = Enumerable.Range(0, values.Length).Select(index => $"@P{index}");
    return (int)Execute(connection,
        $"INSERT dbo.{table} ({string.Join(", ", columns)}) OUTPUT inserted.Id VALUES ({string.Join(", ", names)})",
        values)!;
}

static void UpdateFactor(IDbConnection connection, int conversionId, decimal factor) =>
    Execute(connection, "UPDATE dbo.ProductUnitConversion SET Factor = @P0 WHERE Id = @P1", factor, conversionId);

static object? Execute(IDbConnection connection, string sql, params object[] values)
{
    using var command = connection.CreateCommand();
    command.CommandText = sql;
    for (var index = 0; index < values.Length; index++)
    {
        var parameter = command.CreateParameter();
        parameter.ParameterName = $"@P{index}";
        parameter.Value = values[index];
        command.Parameters.Add(parameter);
    }
    return command.ExecuteScalar();
}

static void Require(bool condition, string assertion)
{
    if (!condition)
        throw new Exception(assertion);
    Console.WriteLine($"PASS {assertion}");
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
    throw new Exception($"Expected rejection {code}");
}
