using System.Data;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using Npgsql;
using Serenity.Data;

namespace PostgresFixture;

// Test-first baseline diagnostic, not an admitted runtime PG03A selection.
// Test-side access to the internal legacy primitive executes the actual unchanged
// application assembly and native transaction on real PostgreSQL.
internal static class PG03AInitialRed
{
    private const string Resource = "Inventory:Balance:1:23";
    private const long Key = -319624917357159075L; // Independent TransactionContract literal.

    private static PostgresException? NativeError(Exception? error)
    {
        for (var current = error; current != null; current = current.InnerException)
            if (current is PostgresException postgres)
                return postgres;
        return null;
    }

    private static async Task<long> Held(NpgsqlConnection observer, int pid, CancellationToken token)
    {
        var row = await PostgresDatabase.Row(observer, """
            SELECT count(*) FROM pg_locks
            WHERE pid = @pid AND locktype = 'advisory' AND granted AND objsubid = 1
              AND mode = 'ExclusiveLock'
              AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
              AND classid::bigint = ((CAST(@key AS bigint) >> 32) & 4294967295)
              AND objid::bigint = (CAST(@key AS bigint) & 4294967295)
            """, token, new NpgsqlParameter("pid", pid), new NpgsqlParameter("key", Key));
        return (long)row[0]!;
    }

    internal static async Task<int> Run(string[] args)
    {
        FixtureOptions options;
        ArtifactPlan artifacts;
        try
        {
            options = FixtureOptions.Parse(args);
            if (options.Stage != PostgresStage.PG02 || options.CheckSet != PostgresCheckSet.Full ||
                options.FailureProbe || options.ProcessCleanupFailure || options.ReviewFixes ||
                options.SourceSha != options.FixtureSha)
                throw new InvalidOperationException("Initial RED requires the exact current PG02 Full publication route, not a runtime PG03A selection.");
            ArtifactPreflight.PlainFile(options.Artifacts);
            artifacts = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(options.Artifacts), Receipt.Json)
                ?? throw new InvalidOperationException("Artifact plan is missing.");
            artifacts.Verify(options.Stage, options.CheckSet, options.Report, options.SourceSha);
            ArtifactPreflight.PlainDirectory(options.Report);
            if (Directory.Exists(options.Report) && Directory.EnumerateFileSystemEntries(options.Report).Any())
                throw new InvalidOperationException("Initial RED requires a fresh report directory.");
            if (Receipt.Hash(typeof(QuantityPosting).Assembly.Location) != artifacts.Current.AssemblySha256)
                throw new InvalidOperationException("Loaded application differs from the qualified current artifact.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Initial RED admission failed: " + ex.GetType().FullName);
            return 2;
        }

        var report = options.Report;
        Directory.CreateDirectory(report);
        Directory.SetCurrentDirectory(artifacts.Current.Directory);
        // Reuse the existing ownership/cleanup machinery only. No PG02 runtime rows.
        var ownership = new Receipt(Path.Combine(report, "ownership-only.json"), options.SourceSha,
            options.FixtureSha, stage: PostgresStage.PG02, checkSet: PostgresCheckSet.Full);
        ownership.Facts["scope"] = "PG03A initial RED database ownership only; no PG02 or PG03A assertions";
        ownership.Save();
        PostgresDatabase? database = null;
        Receipt.Failure? primary = null;
        string? infrastructureError = null;
        string? sqlState = null;
        string? serverVersionNumber = null;
        var driverVersion = typeof(NpgsqlConnection).Assembly.GetName().Version?.ToString();
        var runtimeVersion = Environment.Version.ToString();
        var ownerActiveBefore = false;
        var acquisitionReturned = false;
        var databaseRemoved = false;
        long? lockCountDuringOwner = null;
        long? lockCountAfterOwner = null;
        int? backendPid = null;
        var started = DateTimeOffset.UtcNow;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(90));
        var token = deadline.Token;
        try
        {
            database = new PostgresDatabase(ownership, disposable: true, failureProbe: false, purpose: "fresh");
            await database.Create(token);
            Environment.SetEnvironmentVariable("Data__Default__ProviderName", "Npgsql");
            Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
            Environment.SetEnvironmentVariable("DataProtection__FolderPath", Path.Combine(artifacts.Current.Directory, "pg-fixture-keys"));
            using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", artifacts.Current.Directory]).Build();
            await using var observer = await database.Open(token);
            var version = await PostgresDatabase.Row(observer, "SELECT current_setting('server_version_num')", token);
            serverVersionNumber = (string)version[0]!;
            using (var connection = host.Services.GetRequiredService<ISqlConnections>().NewByKey("Default"))
            {
                connection.SetCommandTimeout(10);
                using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    var transaction = connection.GetCurrentActualTransaction();
                    backendPid = Convert.ToInt32(SqlHelper.ExecuteScalar(connection, "SELECT pg_backend_pid()"));
                    ownerActiveBefore = connection.GetDialect().ServerType == "Postgres" &&
                        transaction?.Connection != null && transaction.IsolationLevel == IsolationLevel.ReadCommitted &&
                        SqlHelper.ExecuteScalar(connection, "SHOW transaction_isolation") is string isolation && isolation == "read committed";
                    if (!ownerActiveBefore || await Held(observer, backendPid.Value, token) != 0)
                        throw new InvalidOperationException("Initial RED preconditions failed.");
                    var method = typeof(QuantityPosting).Assembly.GetType("MyWHMS.Inventory.InventoryLocks", throwOnError: true)!
                        .GetMethods(BindingFlags.Static | BindingFlags.NonPublic).Single(m =>
                            m.Name == "Acquire" && m.GetParameters().Length == 4 &&
                            m.GetParameters()[0].ParameterType == typeof(IDbConnection) &&
                            m.GetParameters()[1].ParameterType == typeof(string) &&
                            m.GetParameters()[3].ParameterType == typeof(bool));
                    try
                    {
                        method.Invoke(null, new object?[] { connection, Resource, null, false });
                        acquisitionReturned = true;
                    }
                    catch (TargetInvocationException ex) when (NativeError(ex) is { } pg)
                    {
                        sqlState = pg.SqlState;
                        primary = Receipt.Failure.From(ex);
                        Console.Error.WriteLine("Observed native SQLSTATE " + sqlState + ": " + pg.MessageText);
                    }
                    lockCountDuringOwner = await Held(observer, backendPid.Value, token);
                } // Dispose/rollback must finish before release is observed.
                lockCountAfterOwner = await Held(observer, backendPid.Value, token);
            }
        }
        catch (Exception ex)
        {
            // Infrastructure/cleanup/reflection failures cannot be expected RED.
            infrastructureError = ex.GetType().FullName;
            Console.Error.WriteLine("Initial RED infrastructure failure: " + infrastructureError);
        }
        finally
        {
            if (database != null)
            {
                try
                {
                    await database.Cleanup();
                    using var cleanupDeadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
                    databaseRemoved = ownership.Databases.Count == 1 &&
                        ownership.Databases.All(x => x.Created && x.CleanupAttempted && x.Removed && x.CleanupFailure == null) &&
                        ownership.CleanupFailures.Count == 0 && !await database.Exists(database.Name, cleanupDeadline.Token);
                }
                catch (Exception ex)
                {
                    infrastructureError ??= ex.GetType().FullName;
                }
            }
            ownership.Complete(deliberateFailure: true);
            ownership.Save();
        }
        var clean = infrastructureError == null && databaseRemoved && ownerActiveBefore &&
            serverVersionNumber == "180007" && driverVersion == "10.0.3.0" &&
            runtimeVersion == "10.0.16" && lockCountAfterOwner == 0;
        var expectedRed = clean && !acquisitionReturned && sqlState == "42601" &&
            primary != null && lockCountDuringOwner == 0;
        var unexpectedGreen = clean && acquisitionReturned && primary == null && lockCountDuringOwner == 1;
        var result = new
        {
            schemaVersion = "whms-pg03a-initial-red-v1",
            status = expectedRed ? "EXPECTED_RED" : unexpectedGreen ? "UNEXPECTED_GREEN" : "INVALID",
            qualificationEligible = false,
            diagnosticId = "PG03A-INITIAL-RED-LOCK-ACQUIRE",
            sourceSha = options.SourceSha, fixtureSha = options.FixtureSha,
            assemblySha256 = artifacts.Current.AssemblySha256,
            manifestSha256 = artifacts.Current.ManifestSha256,
            fixtureAssemblySha256 = artifacts.FixtureAssemblySha256,
            executionIdentity = ownership.ExecutionIdentity,
            expected = new { acquisitionReturns = true, exclusiveTransactionLocks = 1L, locksAfterRollback = 0L },
            resource = Resource, key = Key, ownerActiveBefore, backendPid, acquisitionReturned, lockCountDuringOwner,
            lockCountAfterOwner, primaryFailure = primary, sqlState, infrastructureError, databaseRemoved,
            serverVersionNumber, driverVersion, runtimeVersion, startedUtc = started, completedUtc = DateTimeOffset.UtcNow
        };
        var resultPath = Path.Combine(report, "red.json");
        File.WriteAllText(resultPath + ".tmp", JsonSerializer.Serialize(result, Receipt.Json));
        File.Move(resultPath + ".tmp", resultPath, true);
        Console.WriteLine(result.status);
        // A real failing desired-behavior assertion, never a synthetic runtime PASS.
        return expectedRed ? 1 : unexpectedGreen ? 0 : 2;
    }
}
