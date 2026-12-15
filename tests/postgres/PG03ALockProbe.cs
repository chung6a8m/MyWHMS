using System.Data;
using System.Diagnostics;
using System.Reflection;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.Inventory;
using Npgsql;
using Serenity.Data;

namespace PostgresFixture;

// Deliberately separate, non-qualifying diagnostic until the entire frozen
// 38-row Locks ledger and closed PG03A admission are implemented.
internal static class PG03ALockProbe
{
    private const string Resource = "Inventory:Balance:1:23";
    private const long Key = -319624917357159075L;
    private const string Other = "Inventory:Balance:12:3";
    private const long OtherKey = -6513598480854757882L;

    private static Task Acquire(IUnitOfWork owner, string resource, bool shared, CancellationToken token)
    {
        var method = typeof(QuantityPosting).Assembly.GetType("MyWHMS.Inventory.InventoryLocks", true)!
            .GetMethod("AcquirePostgresAsync", BindingFlags.Static | BindingFlags.NonPublic) ??
            throw new InvalidOperationException("Task 2 application lock primitive is missing.");
        return (Task)method.Invoke(null, [owner, resource, shared, token])!;
    }

    private static PostgresException? NativeError(Exception? error)
    {
        for (var current = error; current != null; current = current.InnerException)
            if (current is PostgresException postgres) return postgres;
        return null;
    }

    private static int Pid(IDbConnection connection) =>
        Convert.ToInt32(SqlHelper.ExecuteScalar(connection, "SELECT pg_backend_pid()"));

    private static string Timeout(IDbConnection connection) =>
        (string)SqlHelper.ExecuteScalar(connection, "SHOW lock_timeout")!;

    private static async Task<long> Held(NpgsqlConnection observer, int pid, long key,
        string mode, bool granted, CancellationToken token)
    {
        var row = await PostgresDatabase.Row(observer, """
            SELECT count(*) FROM pg_locks
            WHERE pid = @pid AND locktype = 'advisory' AND granted = @granted AND objsubid = 1
              AND mode = @mode
              AND database = (SELECT oid FROM pg_database WHERE datname = current_database())
              AND classid::bigint = ((CAST(@key AS bigint) >> 32) & 4294967295)
              AND objid::bigint = (CAST(@key AS bigint) & 4294967295)
            """, token, new NpgsqlParameter("pid", pid), new NpgsqlParameter("key", key),
            new NpgsqlParameter("mode", mode), new NpgsqlParameter("granted", granted));
        return (long)row[0]!;
    }

    private static async Task<long> AllAdvisory(NpgsqlConnection observer, int pid, CancellationToken token) =>
        (long)(await PostgresDatabase.Row(observer,
            "SELECT count(*) FROM pg_locks WHERE pid=@pid AND locktype='advisory'", token,
            new NpgsqlParameter("pid", pid)))[0]!;

    private static async Task<bool> WaitObserved(NpgsqlConnection observer, int pid,
        bool shared, Task pending, CancellationToken token)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(5) && !pending.IsCompleted)
        {
            if (await Held(observer, pid, Key, shared ? "ShareLock" : "ExclusiveLock", false, token) == 1)
                return true;
            await Task.Delay(20, token); // Poll an actual server barrier, never infer a wait from delay.
        }
        return false;
    }

    private static async Task<object?> Native(IDbConnection connection, string sql, CancellationToken token,
        int? value = null)
    {
        if (connection.GetCurrentActualTransaction() is not NpgsqlTransaction transaction ||
            transaction.Connection is not { } actual)
            throw new InvalidOperationException("Fixture write/read lost the caller's native transaction.");
        await using var command = new NpgsqlCommand(sql, actual, transaction) { CommandTimeout = 5 };
        if (value.HasValue) command.Parameters.Add(new NpgsqlParameter("value", value.Value));
        return await command.ExecuteScalarAsync(token);
    }

    private static async Task<int> ReadValue(IDbConnection connection, CancellationToken token) =>
        (int)(await Native(connection,
            "SELECT COALESCE((SELECT value FROM public.pg03a_lock_probe WHERE id=1),0)", token))!;

    private static async Task WriteValue(IDbConnection connection, int value, CancellationToken token) =>
        _ = await Native(connection, """
            INSERT INTO public.pg03a_lock_probe(id,value) VALUES (1,@value)
            ON CONFLICT (id) DO UPDATE SET value=EXCLUDED.value RETURNING value
            """, token, value);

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
                throw new InvalidOperationException("Task 2 lock probe requires the exact current PG02 Full publication route, not a runtime PG03A selection.");
            ArtifactPreflight.PlainFile(options.Artifacts);
            artifacts = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(options.Artifacts), Receipt.Json)
                ?? throw new InvalidOperationException("Artifact plan is missing.");
            artifacts.Verify(options.Stage, options.CheckSet, options.Report, options.SourceSha);
            ArtifactPreflight.PlainDirectory(options.Report);
            if (Directory.Exists(options.Report) && Directory.EnumerateFileSystemEntries(options.Report).Any())
                throw new InvalidOperationException("Task 2 lock probe requires a fresh report directory.");
            if (Receipt.Hash(typeof(QuantityPosting).Assembly.Location) != artifacts.Current.AssemblySha256)
                throw new InvalidOperationException("Loaded application differs from the qualified current artifact.");
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine("Task 2 lock probe admission failed: " + ex.GetType().FullName);
            return 2;
        }

        var report = options.Report;
        Directory.CreateDirectory(report);
        Directory.SetCurrentDirectory(artifacts.Current.Directory);
        var ownership = new Receipt(Path.Combine(report, "ownership-only.json"), options.SourceSha,
            options.FixtureSha, stage: PostgresStage.PG02, checkSet: PostgresCheckSet.Full);
        ownership.Facts["scope"] = "PG03A Task 2 partial lock diagnostic ownership only; no PG02/PG03A ledger rows";
        ownership.Save();
        PostgresDatabase? database = null;
        Receipt.Failure? primary = null;
        var secondary = new List<Receipt.Failure>();
        var checks = new List<object>();
        var checkIds = new HashSet<string>(StringComparer.Ordinal);
        bool databaseRemoved = false;
        string? serverVersionNumber = null;
        var started = DateTimeOffset.UtcNow;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var token = deadline.Token;

        void Check(string id, bool passed, object? actual = null)
        {
            if (!checkIds.Add(id)) throw new InvalidOperationException("Duplicate diagnostic check: " + id);
            checks.Add(new { id, passed, actual });
            if (!passed) throw new InvalidOperationException("Task 2 diagnostic failed: " + id);
        }

        async Task Drain(Task? pending, CancellationTokenSource cancellation)
        {
            if (pending == null || pending.IsCompletedSuccessfully) return;
            cancellation.Cancel();
            try { await pending.WaitAsync(TimeSpan.FromSeconds(20)); }
            catch (Exception ex) { secondary.Add(Receipt.Failure.From(ex)); }
        }

        try
        {
            database = new PostgresDatabase(ownership, disposable: true, failureProbe: false, purpose: "fresh");
            await database.Create(token);
            Environment.SetEnvironmentVariable("Data__Default__ProviderName", "Npgsql");
            Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
            Environment.SetEnvironmentVariable("DOTNET_ENVIRONMENT", "Production");
            Environment.SetEnvironmentVariable("DataProtection__FolderPath", Path.Combine(artifacts.Current.Directory, "pg-fixture-keys"));
            using var host = MyWHMS.Program.CreateHostBuilder(["--contentRoot", artifacts.Current.Directory]).Build();
            var connections = host.Services.GetRequiredService<ISqlConnections>();
            await using var observer = await database.Open(token);
            serverVersionNumber = (string)(await PostgresDatabase.Row(observer,
                "SELECT current_setting('server_version_num')", token))[0]!;
            Check("provider-pins", serverVersionNumber == "180007" &&
                typeof(NpgsqlConnection).Assembly.GetName().Version?.ToString() == "10.0.3.0" &&
                Environment.Version.ToString() == "10.0.16", new { serverVersionNumber, runtime = Environment.Version.ToString() });

            // The application schema is untouched. This independently observed
            // relation is owned exclusively by the disposable diagnostic.
            await PostgresDatabase.Execute(observer,
                "CREATE TABLE public.pg03a_lock_probe(id integer PRIMARY KEY, value integer NOT NULL)", token);

            foreach (var shared in new[] { false, true })
            {
                var name = shared ? "shared" : "exclusive";
                using var connection = connections.NewByKey("Default");
                int pid;
                using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    pid = Pid(connection);
                    var actual = connection.GetCurrentActualTransaction();
                    var before = Timeout(connection);
                    await Native(connection, "SELECT set_config('lock_timeout','3s',true)", token);
                    var local = Timeout(connection);
                    await Acquire(owner, Resource, shared, token);
                    await Acquire(owner, Resource, shared, token);
                    var mode = shared ? "ShareLock" : "ExclusiveLock";
                    var held = await Held(observer, pid, Key, mode, true, token);
                    Check(name + "/reentry", held == 1 && ReferenceEquals(actual, connection.GetCurrentActualTransaction()) &&
                        Timeout(connection) == local, new { pid, held, before, local, after = Timeout(connection) });
                    if (shared) owner.Commit(); // Other mode rolls back on disposal.
                }
                Check(name + "/release", await AllAdvisory(observer, pid, token) == 0, new { pid });
                using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                Check(name + "/successor", Timeout(connection) == "0" &&
                    await AllAdvisory(observer, Pid(connection), token) == 0);
            }

            // Shared/shared coexistence, not just two calls on one owner.
            using (var ca = connections.NewByKey("Default"))
            using (var cb = connections.NewByKey("Default"))
            using (var a = BusinessUnitOfWork.Begin(ca, IsolationLevel.ReadCommitted))
            using (var b = BusinessUnitOfWork.Begin(cb, IsolationLevel.ReadCommitted))
            {
                var pa = Pid(ca);
                var pb = Pid(cb);
                await Acquire(a, Resource, true, token);
                await Acquire(b, Resource, true, token);
                Check("shared-shared", pa != pb &&
                    await Held(observer, pa, Key, "ShareLock", true, token) == 1 &&
                    await Held(observer, pb, Key, "ShareLock", true, token) == 1, new { pa, pb });
                a.Commit();
                Check("shared-shared/one-release", await AllAdvisory(observer, pa, token) == 0 &&
                    await Held(observer, pb, Key, "ShareLock", true, token) == 1);
                b.Commit();
                Check("shared-shared/both-release", await AllAdvisory(observer, pb, token) == 0);
            }

            // Real independent wait, unrelated progress, timeout and cancellation.
            foreach (var scenario in new[] { "shared-exclusive", "exclusive-shared", "timeout", "cancellation" })
            {
                using var ca = connections.NewByKey("Default");
                using var cb = connections.NewByKey("Default");
                using var a = BusinessUnitOfWork.Begin(ca, IsolationLevel.ReadCommitted);
                using var b = BusinessUnitOfWork.Begin(cb, IsolationLevel.ReadCommitted);
                using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                Task? pending = null;
                try
                {
                    var pa = Pid(ca);
                    var pb = Pid(cb);
                    bool aShared = scenario == "shared-exclusive";
                    bool bShared = scenario == "exclusive-shared";
                    await Native(cb, "SELECT set_config('lock_timeout','3s',true)", token);
                    var previous = Timeout(cb);
                    await Acquire(a, Resource, aShared, token);
                    var clock = Stopwatch.StartNew();
                    pending = Acquire(b, Resource, bShared, waitCancellation.Token);
                    var observed = await WaitObserved(observer, pb, bShared, pending, token);
                    Check(scenario + "/wait", pa != pb && observed && !pending.IsCompleted, new { pa, pb, observed });
                    if (scenario == "timeout" || scenario == "cancellation")
                    {
                        if (scenario == "cancellation") waitCancellation.Cancel();
                        Exception? error = null;
                        try { await pending; } catch (Exception ex) { error = ex; }
                        pending = null; // Failure already observed.
                        var state = NativeError(error)?.SqlState;
                        var elapsed = clock.Elapsed.TotalMilliseconds;
                        bool expected = scenario == "timeout"
                            ? state == "55P03" && elapsed >= 8000 && elapsed <= 20000
                            : error is OperationCanceledException || state == "57014";
                        Check(scenario + "/native-error", expected && error != null &&
                            !error.Data.Contains("MyWHMS.InventoryLock.RequiresOwnerRollback"),
                            new { state, elapsed, failure = error == null ? null : Receipt.Failure.From(error),
                                recovery = error?.Data["MyWHMS.InventoryLock.RecoveryFailure"] is Exception recoveryError ?
                                    Receipt.Failure.From(recoveryError) : null });
                        Check(scenario + "/restored", Timeout(cb) == previous &&
                            SqlHelper.ExecuteScalar(cb, "SELECT 1") is 1 &&
                            await AllAdvisory(observer, pb, token) == 0 &&
                            await Held(observer, pa, Key, aShared ? "ShareLock" : "ExclusiveLock", true, token) == 1,
                            new { previous, after = Timeout(cb) });
                    }
                    else
                    {
                        using (var cc = connections.NewByKey("Default"))
                        using (var c = BusinessUnitOfWork.Begin(cc, IsolationLevel.ReadCommitted))
                        {
                            var pc = Pid(cc);
                            await Acquire(c, Other, false, token);
                            Check(scenario + "/unrelated", pc != pa && pc != pb && !pending.IsCompleted &&
                                await Held(observer, pc, OtherKey, "ExclusiveLock", true, token) == 1);
                            c.Commit();
                            Check(scenario + "/unrelated-release", await AllAdvisory(observer, pc, token) == 0);
                        }
                        if (scenario == "shared-exclusive") a.Commit(); else a.Dispose();
                        await pending;
                        pending = null;
                        Check(scenario + "/progress", Timeout(cb) == previous &&
                            await AllAdvisory(observer, pa, token) == 0 &&
                            await Held(observer, pb, Key, bShared ? "ShareLock" : "ExclusiveLock", true, token) == 1);
                    }
                    b.Commit();
                    Check(scenario + "/waiter-release", await AllAdvisory(observer, pb, token) == 0);
                }
                finally { await Drain(pending, waitCancellation); }
            }

            // Both commit orders and both known-rollback orders on an initially
            // absent fixture row. Explicit new attempt, not automatic replay.
            foreach (var (first, second, commitFirst) in new[] { (1, 2, true), (2, 1, true), (1, 2, false), (2, 1, false) })
            {
                var name = $"first-row/{first}-{second}/{(commitFirst ? "commit" : "rollback")}";
                await PostgresDatabase.Execute(observer, "DELETE FROM public.pg03a_lock_probe", token);
                async Task<(long Count, int Value)> Durable()
                {
                    var row = await PostgresDatabase.Row(observer,
                        "SELECT count(*),COALESCE(sum(value),0)::integer FROM public.pg03a_lock_probe", token);
                    return ((long)row[0]!, (int)row[1]!);
                }
                using var ca = connections.NewByKey("Default");
                using var cb = connections.NewByKey("Default");
                using var a = BusinessUnitOfWork.Begin(ca, IsolationLevel.ReadCommitted);
                using var b = BusinessUnitOfWork.Begin(cb, IsolationLevel.ReadCommitted);
                using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                Task? pending = null;
                try
                {
                    var pa = Pid(ca); var pb = Pid(cb);
                    Check(name + "/absent", await Durable() == (0L, 0));
                    await Acquire(a, Resource, false, token);
                    var before = await ReadValue(ca, token);
                    Check(name + "/first-reads-absence", before == 0);
                    await WriteValue(ca, first, token);
                    pending = Acquire(b, Resource, false, waitCancellation.Token);
                    var observed = await WaitObserved(observer, pb, false, pending, token);
                    Check(name + "/wait", pa != pb && observed && await Durable() == (0L, 0), new { pa, pb, observed });
                    if (commitFirst) a.Commit(); else a.Dispose();
                    await pending; pending = null;
                    var observedValue = await ReadValue(cb, token);
                    Check(name + "/fresh-read", observedValue == (commitFirst ? first : 0), new { observedValue });
                    await WriteValue(cb, observedValue + second, token);
                    b.Commit();
                    var durable = await Durable();
                    Check(name + "/durable", durable == (1L, commitFirst ? 3 : second), new { durable.Count, durable.Value });
                    if (!commitFirst)
                    {
                        using var fresh = connections.NewByKey("Default");
                        using var retry = BusinessUnitOfWork.Begin(fresh, IsolationLevel.ReadCommitted);
                        await Acquire(retry, Resource, false, token);
                        var retryValue = await ReadValue(fresh, token);
                        Check(name + "/fresh-owner-retry-read", retryValue == second);
                        await WriteValue(fresh, retryValue + first, token);
                        retry.Commit();
                        var final = await Durable();
                        Check(name + "/fresh-owner-retry-durable", final == (1L, 3), new { final.Count, final.Value });
                    }
                    Check(name + "/release", await AllAdvisory(observer, pa, token) == 0 &&
                        await AllAdvisory(observer, pb, token) == 0);
                }
                finally { await Drain(pending, waitCancellation); }
            }
        }
        catch (Exception ex)
        {
            primary = Receipt.Failure.From(ex);
            if (ex.Data["MyWHMS.InventoryLock.RecoveryFailure"] is Exception recovery)
                secondary.Add(Receipt.Failure.From(recovery));
            Console.Error.WriteLine(ex);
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
                catch (Exception ex) { secondary.Add(Receipt.Failure.From(ex)); }
            }
            ownership.Complete(deliberateFailure: true);
            ownership.Save();
        }

        // This count is the explicit diagnostic plan, NOT the 38-row contract.
        // Verify all scenarios actually executed; do not bless partial checks.
        var passed = primary == null && secondary.Count == 0 && databaseRemoved && checks.Count == 56;
        var result = new
        {
            schemaVersion = "whms-pg03a-lock-probe-v1",
            status = passed ? "DIAGNOSTIC_PASS" : "FAIL",
            qualificationEligible = false, compositeQualificationEligible = false,
            sourceSha = options.SourceSha, fixtureSha = options.FixtureSha,
            assemblySha256 = artifacts.Current.AssemblySha256,
            manifestSha256 = artifacts.Current.ManifestSha256,
            fixtureAssemblySha256 = artifacts.FixtureAssemblySha256,
            executionIdentity = ownership.ExecutionIdentity,
            serverVersionNumber, driverVersion = typeof(NpgsqlConnection).Assembly.GetName().Version?.ToString(),
            runtimeVersion = Environment.Version.ToString(),
            checks, primaryFailure = primary, cleanupFailures = secondary, databaseRemoved,
            outstandingLocks = TransactionContract.Required(TransactionSelection.Locks),
            startedUtc = started, completedUtc = DateTimeOffset.UtcNow
        };
        var path = Path.Combine(report, "lock-probe.json");
        File.WriteAllText(path + ".tmp", JsonSerializer.Serialize(result, Receipt.Json));
        File.Move(path + ".tmp", path, true);
        Console.WriteLine(result.status);
        return passed ? 0 : 1;
    }
}
