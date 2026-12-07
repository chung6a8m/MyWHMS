using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.RegularExpressions;
using Microsoft.Data.SqlClient;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.MasterData;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions.DependencyInjection;
using Serenity.Localization;
using Serenity.Services;

var configuration = new SqlConnectionStringBuilder(
    Environment.GetEnvironmentVariable("MYWHMS_MASTERDATA_SQL")
        ?? throw new InvalidOperationException("No isolated SQL connection was provided."));
if (!configuration.IntegratedSecurity || configuration.InitialCatalog != "MasterDataFresh" ||
    !Regex.IsMatch(configuration.DataSource, @"^\(localdb\)\\MyWhms01B_[0-9a-f]{32}$"))
    throw new InvalidOperationException("The fixture requires the disposable WHMS-01B LocalDB instance.");

var connectionString = configuration.ConnectionString;
var services = new ServiceCollection();
services.AddTypeSource([typeof(ProductRow).Assembly, typeof(SaveRequest<>).Assembly]);
services.AddServiceHandlers();
using var provider = services.BuildServiceProvider();
RowFieldsProvider.SetDefaultFrom(provider);
provider.AddBaseTexts();
var localizer = provider.GetRequiredService<ITextLocalizer>();
var context = new MasterDataContractContext(provider.GetRequiredService<IBehaviorProvider>(),
    provider.GetRequiredService<ITwoLevelCache>(), localizer);

Require(typeof(ProductUnitSnapshots).GetMethods()
    .Where(method => method.Name == nameof(ProductUnitSnapshots.Capture))
    .All(method => method.GetParameters().FirstOrDefault()?.ParameterType == typeof(IUnitOfWork)),
    "01R-UOM-01 every write capture overload requires a unit of work");

using (var connection = OpenConnection(connectionString))
{
    var baseUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Base");
    var caseUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Case");
    var unrelatedUnit = Insert(connection, "UnitMeasure", ["Name"], "Snapshot Unrelated");
    var group = Insert(connection, "ProductGroup", ["Name"], "Snapshot Group");
    var product = Insert(connection, "Product", ["Number", "Name", "BaseUnitMeasureId", "ProductGroupId"],
        "SNAPSHOT-FIXTURE", "Snapshot Product", baseUnit, group);
    var conversionId = Insert(connection, "ProductUnitConversion", ["ProductId", "UnitMeasureId", "Factor"],
        product, caseUnit, 12.5m);

    using var transactionless = new TransactionlessUnitOfWork(connection);
    RejectInactive("01R-UOM-01 capture rejects a transactionless unit of work",
        () => ProductUnitSnapshots.Capture(transactionless, product, baseUnit, 1m, localizer));
    Require(ProductUnitSnapshots.Preview(connection, product, baseUnit, 1m, localizer) ==
        new ProductUnitSnapshot(1m, baseUnit, baseUnit, 1m, 1m),
        "01R-UOM-01 preview accepts an independent read connection");

    using var unitOfWork = BusinessUnitOfWork.Begin(connection);
    var baseSnapshot = ProductUnitSnapshots.Capture(unitOfWork, product, baseUnit, 9999999999999.999999m, localizer);
    Require(baseSnapshot == new ProductUnitSnapshot(9999999999999.999999m, baseUnit, baseUnit, 1m,
        9999999999999.999999m), "01R-UOM-02 identity conversion preserves the full decimal(19,6) maximum");
    Require(ProductUnitSnapshots.Capture(unitOfWork, product, baseUnit, 0.000001m, localizer) ==
        new ProductUnitSnapshot(0.000001m, baseUnit, baseUnit, 1m, 0.000001m),
        "01R-UOM-02 identity conversion preserves the minimum quantity");

    var snapshot = ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1.375m, localizer);
    UpdateFactor(connection, conversionId, 10m);
    var changed = ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1.375m, localizer);
    Require(snapshot == new ProductUnitSnapshot(1.375m, caseUnit, baseUnit, 12.5m, 17.1875m) &&
        changed.ConversionFactor == 10m && changed.BaseQuantity == 13.75m,
        "01R-UOM-02 changing setup preserves the earlier snapshot");

    Reject("UnknownProductUnit", () => ProductUnitSnapshots.Capture(unitOfWork, product, unrelatedUnit, 1m, localizer));
    Reject("UnknownProductUnit", () => ProductUnitSnapshots.Capture(unitOfWork, int.MaxValue, baseUnit, 1m, localizer));
    foreach (var invalid in new[] { 0m, -1m, 0.0000001m, 10000000000000m })
        Reject("InvalidInputQuantity", () => ProductUnitSnapshots.Capture(unitOfWork, product, baseUnit, invalid, localizer));

    Reject("BaseQuantityOverflow",
        () => ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1000000000000m, localizer));
    UpdateFactor(connection, conversionId, 0.000000001m);
    Require(ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1000m, localizer) ==
        new ProductUnitSnapshot(1000m, caseUnit, baseUnit, 0.000000001m, 0.000001m),
        "01R-UOM-02 minimum stored factor produces an exact base quantity");
    Reject("InexactBaseQuantity",
        () => ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1m, localizer));
    UpdateFactor(connection, conversionId, 9999999999.999999999m);
    Require(ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 1000m, localizer) ==
        new ProductUnitSnapshot(1000m, caseUnit, baseUnit, 9999999999.999999999m, 9999999999999.999999m),
        "01R-UOM-02 maximum stored factor produces the exact maximum base quantity");
    UpdateFactor(connection, conversionId, 1.000000001m);
    Reject("InexactBaseQuantity",
        () => ProductUnitSnapshots.Capture(unitOfWork, product, caseUnit, 9000000000000.000001m, localizer));

    var previousCulture = CultureInfo.CurrentUICulture;
    try
    {
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("en-US");
        Reject("InvalidInputQuantity", () => ProductUnitSnapshots.Preview(connection, product, baseUnit, 0m, localizer),
            "Enter a positive quantity within the supported range and precision.");
        CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo("vi-VN");
        Reject("InvalidInputQuantity", () => ProductUnitSnapshots.Preview(connection, product, baseUnit, 0m, localizer),
            "Nhập số lượng dương trong phạm vi và độ chính xác được hỗ trợ.");
        Console.WriteLine("PASS 01R-UOM-07 snapshot validation uses en-US and vi-VN LocalText");
    }
    finally
    {
        CultureInfo.CurrentUICulture = previousCulture;
    }
}

using (var connection = OpenConnection(connectionString))
using (var competing = OpenConnection(connectionString))
{
    var baseUnit = Insert(connection, "UnitMeasure", ["Name"], "Concurrent Base");
    var alternate = Insert(connection, "UnitMeasure", ["Name"], "Concurrent Alternate");
    var group = Insert(connection, "ProductGroup", ["Name"], "Concurrent Group");
    var product = Insert(connection, "Product", ["Number", "Name", "BaseUnitMeasureId", "ProductGroupId"],
        "SNAPSHOT-LOCK-FIXTURE", "Concurrent Product", baseUnit, group);
    var conversionId = Insert(connection, "ProductUnitConversion", ["ProductId", "UnitMeasureId", "Factor"],
        product, alternate, 5m);

    Require(!Equals(Execute(connection, "SELECT @@SPID"), Execute(competing, "SELECT @@SPID")),
        "01R-UOM-03 competing handlers use separate SQL sessions");
    CheckTransactionOwnership(connection, competing, product, alternate, localizer);
    Execute(connection, "CREATE TABLE #CapturedQuantity (Factor decimal(19,9), BaseQuantity decimal(19,6))");
    Execute(competing, "SET LOCK_TIMEOUT 500");

    // A preview inside a read transaction must still leave the setup writable.
    using (var preview = new UnitOfWork(connection))
    {
        var beforeUpdate = ProductUnitSnapshots.Preview(preview.Connection, product, alternate, 1m, localizer);
        Commit(competing, work => ChangeFactor(context, work, conversionId, "6"));
        Require(beforeUpdate.ConversionFactor == 5m && ReadFactor(competing, conversionId) == 6m,
            "01R-UOM-01 preview leaves the alternate factor writable before the read transaction ends");
    }

    using (var capture = BusinessUnitOfWork.Begin(connection))
    {
        var snapshot = ProductUnitSnapshots.Capture(capture, product, alternate, 2m, localizer);
        PersistCapture(capture, snapshot);
        Blocked("01R-UOM-03 factor update waits for capture commit",
            () => Commit(competing, work => ChangeFactor(context, work, conversionId, "8")));
        Require(ReadFactor(competing, conversionId) == 6m, "01R-UOM-03 blocked update leaves factor 6");
        capture.Commit();
        RejectInactive("01R-UOM-01 capture rejects a committed unit of work",
            () => ProductUnitSnapshots.Capture(capture, product, alternate, 1m, localizer));
    }
    Commit(competing, work => ChangeFactor(context, work, conversionId, "8"));
    Require(ReadFactor(competing, conversionId) == 8m &&
        ProductUnitSnapshots.Preview(competing, product, alternate, 2m, localizer).BaseQuantity == 16m &&
        (int)Execute(connection, "SELECT COUNT(*) FROM #CapturedQuantity WHERE Factor = 6 AND BaseQuantity = 12")! == 1,
        "01R-UOM-03 committed capture retains factor 6 and quantity 12 after the setup changes to 8");

    using (var capture = BusinessUnitOfWork.Begin(connection))
    {
        PersistCapture(capture, ProductUnitSnapshots.Capture(capture, product, alternate, 2m, localizer));
        Blocked("01R-UOM-04 conversion deletion waits for capture rollback",
            () => Commit(competing, work => DeleteConversion(context, work, conversionId)));
        Require(ReadFactor(competing, conversionId) == 8m, "01R-UOM-04 blocked deletion leaves factor 8");
        capture.Dispose();
        RejectInactive("01R-UOM-01 capture rejects a rolled-back unit of work",
            () => ProductUnitSnapshots.Capture(capture, product, alternate, 1m, localizer));
    }
    Commit(competing, work => DeleteConversion(context, work, conversionId));
    Require(ReadFactor(competing, conversionId) is null &&
        (int)Execute(connection, "SELECT COUNT(*) FROM #CapturedQuantity")! == 1,
        "01R-UOM-04 rollback removes staged capture and allows deletion while preserving the prior capture");
    Reject("UnknownProductUnit", () => ProductUnitSnapshots.Preview(competing, product, alternate, 2m, localizer));

    using (var change = BusinessUnitOfWork.Begin(connection))
    {
        ChangeBaseUnit(context, change, product, alternate);
        Blocked("01R-UOM-05 conversion creation waits for a concurrent base-unit change",
            () => Commit(competing, work => CreateConversion(context, work, product, alternate)));
        change.Commit();
    }
    Reject("BaseUnitConversion", () => Commit(competing, work => CreateConversion(context, work, product, alternate)));
    Require(ReadBaseUnit(competing, product) == alternate && CountConversions(competing, product) == 0,
        "01R-UOM-05 committed base change keeps the new base free of alternate conversions");

    using (var create = BusinessUnitOfWork.Begin(connection))
    {
        CreateConversion(context, create, product, baseUnit);
        Blocked("01R-UOM-06 base-unit change waits for a concurrent conversion creation",
            () => Commit(competing, work => ChangeBaseUnit(context, work, product, baseUnit)));
        create.Commit();
    }
    Reject("BaseUnitChange", () => Commit(competing, work => ChangeBaseUnit(context, work, product, baseUnit)));
    Require(ReadBaseUnit(competing, product) == alternate && CountConversions(competing, product) == 1 &&
        ProductUnitSnapshots.Preview(competing, product, baseUnit, 2m, localizer).BaseQuantity == 6m,
        "01R-UOM-06 committed alternate conversion preserves the prior base and exact factor 3");
}

using (var connection = OpenConnection(connectionString))
{
    using var noTransaction = new TransactionlessUnitOfWork(connection);
    RejectInactive("allocator requires an active transaction", () => DocumentNumberAllocator.Next(noTransaction, "Product"));

    var previousNumber = ReadProductSequence(connection);
    using (var committed = BusinessUnitOfWork.Begin(connection))
    {
        DocumentNumberAllocator.Next(committed, "Product");
        committed.Commit();
        RejectInactive("01R-TXN-01 allocator rejects a committed unit of work",
            () => DocumentNumberAllocator.Next(committed, "Product"));
    }
    using (var rolledBackWork = BusinessUnitOfWork.Begin(connection))
    {
        DocumentNumberAllocator.Next(rolledBackWork, "Product");
        rolledBackWork.Dispose();
        RejectInactive("01R-TXN-01 allocator rejects a rolled-back unit of work",
            () => DocumentNumberAllocator.Next(rolledBackWork, "Product"));
    }
    Require(ReadProductSequence(connection) == previousNumber + 1,
        "01R-TXN-01 allocator attempts after transaction end leave the sequence unchanged");

    using var unitOfWork = BusinessUnitOfWork.Begin(connection);
    Reject("NumberSequenceUnavailable", () => DocumentNumberAllocator.Next(unitOfWork, "MissingFixtureSequence"));
    Execute(connection, "UPDATE dbo.NumberSequence SET LastValue = 2147483646 WHERE SequenceKey = 'Product'");
    Require(DocumentNumberAllocator.Next(unitOfWork, "Product") == "PRD-2147483647",
        "The final representable sequence number is allocatable");
    Reject("NumberSequenceUnavailable", () => DocumentNumberAllocator.Next(unitOfWork, "Product"));
}

string Allocate(bool commit)
{
    using var connection = OpenConnection(connectionString);
    using var unitOfWork = BusinessUnitOfWork.Begin(connection);
    var number = DocumentNumberAllocator.Next(unitOfWork, "Product");
    if (commit)
        unitOfWork.Commit();
    return number;
}

int lastValue;
using (var connection = OpenConnection(connectionString))
    lastValue = ReadProductSequence(connection);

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

static decimal? ReadFactor(IDbConnection connection, int conversionId) =>
    (decimal?)Execute(connection, "SELECT Factor FROM dbo.ProductUnitConversion WHERE Id = @P0", conversionId);

static int ReadBaseUnit(IDbConnection connection, int productId) =>
    (int)Execute(connection, "SELECT BaseUnitMeasureId FROM dbo.Product WHERE Id = @P0", productId)!;

static int CountConversions(IDbConnection connection, int productId) =>
    (int)Execute(connection, "SELECT COUNT(*) FROM dbo.ProductUnitConversion WHERE ProductId = @P0", productId)!;

static int ReadProductSequence(IDbConnection connection) =>
    (int)Execute(connection, "SELECT LastValue FROM dbo.NumberSequence WHERE SequenceKey = 'Product'")!;

static void PersistCapture(IUnitOfWork unitOfWork, ProductUnitSnapshot snapshot) =>
    Execute(unitOfWork.Connection, "INSERT #CapturedQuantity (Factor, BaseQuantity) VALUES (@P0, @P1)",
        snapshot.ConversionFactor, snapshot.BaseQuantity);

static void CheckTransactionOwnership(IDbConnection connection, IDbConnection observer, int productId, int unitId,
    ITextLocalizer localizer)
{
    Execute(connection, "CREATE TABLE #OwnedCapture (BaseQuantity decimal(19,6))");
    var failed = new List<string>();
    using (var unbound = new UnitOfWork(connection))
    {
        CheckDenied(() => ProductUnitSnapshots.Capture(unbound, productId, unitId, 2m, localizer),
            "capture rejects an unbound native unit with a live transaction");
        CheckDenied(() => DocumentNumberAllocator.Next(unbound, "Product"),
            "allocation rejects an unbound native unit with a live transaction");
    }

    foreach (var commit in new[] { true, false })
    {
        var outcome = commit ? "commit" : "rollback";
        int before = ReadProductSequence(observer);
        using var first = BusinessUnitOfWork.Begin(connection);
        DocumentNumberAllocator.Next(first, "Product");
        if (commit)
            first.Commit();
        else
            first.Dispose();

        int afterFirst = before + (commit ? 1 : 0);
        Require(ReadProductSequence(observer) == afterFirst,
            $"F8-TXN-OWN first unit's sequence state after {outcome}");

        using var successor = BusinessUnitOfWork.Begin(connection);
        CheckDenied(() => ProductUnitSnapshots.Capture(first, productId, unitId, 2m, localizer),
            $"stale capture after {outcome} with a live successor");
        CheckDenied(() => DocumentNumberAllocator.Next(first, "Product"),
            $"stale allocation after {outcome} with a live successor");

        var snapshot = ProductUnitSnapshots.Capture(successor, productId, unitId, 2m, localizer);
        Execute(successor.Connection, "INSERT #OwnedCapture (BaseQuantity) VALUES (@P0)", snapshot.BaseQuantity);
        DocumentNumberAllocator.Next(successor, "Product");
        Check(snapshot.BaseQuantity == 10m && ReadProductSequence(successor.Connection) == afterFirst + 1,
            $"successor captures exact quantity and advances the sequence exactly once before {outcome}");
        if (commit)
            successor.Commit();
        else
            successor.Dispose();

        Check(ReadProductSequence(observer) == afterFirst + (commit ? 1 : 0) &&
            (int)Execute(connection, "SELECT COUNT(*) FROM #OwnedCapture WHERE BaseQuantity = 10")! == 1,
            $"persisted sequence and staged snapshot match the successor's {outcome}");
    }

    if (failed.Count > 0)
        throw new InvalidOperationException($"F8-TXN-OWN failed {failed.Count} ownership assertions.");

    void Check(bool passed, string assertion)
    {
        Console.WriteLine($"{(passed ? "PASS" : "FAIL")} F8-TXN-OWN {assertion}");
        if (!passed)
            failed.Add(assertion);
    }

    void CheckDenied(Action action, string assertion)
    {
        try
        {
            action();
        }
        catch (InvalidOperationException)
        {
            Check(true, assertion);
            return;
        }

        Check(false, assertion);
    }
}

static void Commit(IDbConnection connection, Action<IUnitOfWork> run)
{
    using var unitOfWork = BusinessUnitOfWork.Begin(connection);
    run(unitOfWork);
    unitOfWork.Commit();
}

static void ChangeFactor(IRequestContext context, IUnitOfWork unitOfWork, int conversionId, string factor) =>
    new ProductUnitConversionSaveHandler(context).UpdateAsync(unitOfWork, new()
    {
        EntityId = conversionId,
        Entity = new() { FactorText = factor }
    }).GetAwaiter().GetResult();

static void DeleteConversion(IRequestContext context, IUnitOfWork unitOfWork, int conversionId) =>
    new ProductUnitConversionDeleteHandler(context).DeleteAsync(unitOfWork, new() { EntityId = conversionId })
        .GetAwaiter().GetResult();

static void CreateConversion(IRequestContext context, IUnitOfWork unitOfWork, int productId, int unitId) =>
    new ProductUnitConversionSaveHandler(context).CreateAsync(unitOfWork,
        new() { Entity = new() { ProductId = productId, UnitMeasureId = unitId, FactorText = "3" } })
        .GetAwaiter().GetResult();

static void ChangeBaseUnit(IRequestContext context, IUnitOfWork unitOfWork, int productId, int unitId) =>
    new ProductSaveHandler(context).UpdateAsync(unitOfWork,
        new() { EntityId = productId, Entity = new() { BaseUnitMeasureId = unitId } })
        .GetAwaiter().GetResult();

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

static void Reject(string code, Action run, string? expectedMessage = null)
{
    try
    {
        run();
    }
    catch (ValidationError error) when (error.ErrorCode == code)
    {
        Require(expectedMessage == null || error.Message == expectedMessage,
            expectedMessage == null ? $"rejected {code}" :
                $"rejected {code} with {CultureInfo.CurrentUICulture.Name} message '{error.Message}'");
        return;
    }
    throw new Exception($"Expected rejection {code}");
}

static void RejectInactive(string test, Action run)
{
    try
    {
        run();
    }
    catch (InvalidOperationException)
    {
        Console.WriteLine($"PASS {test}");
        return;
    }
    throw new Exception(test);
}

static void Blocked(string test, Action run)
{
    try
    {
        run();
    }
    catch (SqlException error) when (error.Number == 1222)
    {
        Console.WriteLine($"PASS {test} (SQL lock timeout 1222)");
        return;
    }
    throw new Exception(test);
}

sealed record MasterDataContractContext(IBehaviorProvider Behaviors, ITwoLevelCache Cache, ITextLocalizer Localizer)
    : IRequestContext
{
    public ClaimsPrincipal? User => null;
    public IPermissionService Permissions { get; } = new MasterDataContractPermissions();
}

sealed class MasterDataContractPermissions : IPermissionService
{
    public bool HasPermission(string permission) => permission == MasterDataPermissionKeys.Manage;
}
