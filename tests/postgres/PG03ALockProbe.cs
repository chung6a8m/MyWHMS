using System.Data;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Administration.Endpoints;
using MyWHMS.AppServices;
using MyWHMS.Common;
using MyWHMS.Inventory;
using Npgsql;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;

namespace PostgresFixture;

// PG03A/Locks only. Native sub-observations map explicitly to the frozen
// 38-row contract; this selection cannot qualify PG03A Full or hosted composite.
internal static class PG03ALockProbe
{
    private const string Resource = "Inventory:Balance:1:23";
    private const long Key = -319624917357159075L;
    private const string Other = "Inventory:Balance:12:3";
    private const long OtherKey = -6513598480854757882L;

    // Explicit sub-observations, not generated from the formal contract.
    private static readonly string[] expectedDiagnostics =
    [
        "provider-pins",
        "order/consumer-boundary",
        "key/cross-process-vector",
        "key/canonical-format",
        "key/unicode-native",
        "order/plan-dedup",
        "order/mixed-held",
        "order/reversed-wait",
        "order/forward-wait",
        "order/both-progress",
        "order/nested",
        "order/nested-rejections",
        "order/route-mixing",
        "order/partial-cancellation",
        "order/released-prior-lock",
        "exclusive/reentry",
        "exclusive/release",
        "exclusive/successor",
        "shared/reentry",
        "shared/release",
        "shared/successor",
        "owner/unbound",
        "owner/stale-commit",
        "owner/stale-commit/live-successor",
        "owner/stale-rollback",
        "owner/stale-rollback/live-successor",
        "owner/stale-async-dispose",
        "owner/stale-async-dispose/live-successor",
        "owner/isolation/RepeatableRead/driver",
        "owner/isolation/RepeatableRead/server",
        "owner/isolation/Serializable/driver",
        "owner/isolation/Serializable/server",
        "owner/legacy-postgres-rejected",
        "owner/aborted-preflight-requires-rollback",
        "owner/active-persisted",
        "owner/closed-connection",
        "owner/provider-mismatch",
        "owner/poison/commit",
        "owner/poison/commit-async",
        "owner/native/sync/commit",
        "owner/native/sync/rollback",
        "owner/native/sync/poison",
        "owner/native/async/commit",
        "owner/native/async/rollback",
        "owner/native/async/poison",
        "shared-shared",
        "shared-shared/one-release",
        "shared-shared/both-release",
        "shared-exclusive/wait",
        "shared-exclusive/unrelated",
        "shared-exclusive/unrelated-release",
        "shared-exclusive/progress",
        "shared-exclusive/waiter-release",
        "exclusive-shared/wait",
        "exclusive-shared/unrelated",
        "exclusive-shared/unrelated-release",
        "exclusive-shared/progress",
        "exclusive-shared/waiter-release",
        "timeout/wait",
        "timeout/native-error",
        "timeout/restored",
        "timeout/waiter-release",
        "cancellation/wait",
        "cancellation/native-error",
        "cancellation/restored",
        "cancellation/waiter-release",
        "first-row/1-2/commit/absent",
        "first-row/1-2/commit/first-reads-absence",
        "first-row/1-2/commit/wait",
        "first-row/1-2/commit/fresh-read",
        "first-row/1-2/commit/durable",
        "first-row/1-2/commit/release",
        "first-row/2-1/commit/absent",
        "first-row/2-1/commit/first-reads-absence",
        "first-row/2-1/commit/wait",
        "first-row/2-1/commit/fresh-read",
        "first-row/2-1/commit/durable",
        "first-row/2-1/commit/release",
        "first-row/1-2/rollback/absent",
        "first-row/1-2/rollback/first-reads-absence",
        "first-row/1-2/rollback/wait",
        "first-row/1-2/rollback/fresh-read",
        "first-row/1-2/rollback/durable",
        "first-row/1-2/rollback/release",
        "first-row/1-2/rollback/fresh-owner-retry-read",
        "first-row/1-2/rollback/fresh-owner-retry-durable",
        "first-row/2-1/rollback/absent",
        "first-row/2-1/rollback/first-reads-absence",
        "first-row/2-1/rollback/wait",
        "first-row/2-1/rollback/fresh-read",
        "first-row/2-1/rollback/durable",
        "first-row/2-1/rollback/release",
        "first-row/2-1/rollback/fresh-owner-retry-read",
        "first-row/2-1/rollback/fresh-owner-retry-durable",
        "pool/commit/held",
        "pool/commit/same-backend-clean",
        "pool/rollback/held",
        "pool/rollback/same-backend-clean",
    ];

    // Explicit proof routing: each formal obligation has its own actual
    // observation prerequisites. A diagnostic count alone cannot qualify it.
    private static readonly Dictionary<string, string[]> formalMap = new(StringComparer.Ordinal)
    {
        ["PG03A-01/active-owner"] = ["owner/active-persisted"],
        ["PG03A-01/unbound-owner"] = ["owner/unbound"],
        ["PG03A-01/completed-commit-predecessor"] = ["owner/stale-commit", "owner/stale-commit/live-successor"],
        ["PG03A-01/completed-rollback-predecessor"] = ["owner/stale-rollback", "owner/stale-rollback/live-successor"],
        ["PG03A-01/native-completion-callback"] = ["owner/native/sync/commit", "owner/native/sync/rollback", "owner/native/async/commit", "owner/native/async/rollback", "owner/native/sync/poison", "owner/native/async/poison", "owner/poison/commit", "owner/poison/commit-async"],
        ["PG03A-01/async-dispose-successor"] = ["owner/stale-async-dispose", "owner/stale-async-dispose/live-successor"],
        ["PG03A-01/closed-connection"] = ["owner/closed-connection"],
        ["PG03A-01/provider-mismatch"] = ["owner/provider-mismatch", "owner/legacy-postgres-rejected"],
        ["PG03A-01/isolation-provider"] = ["owner/isolation/RepeatableRead/driver", "owner/isolation/Serializable/driver"],
        ["PG03A-01/isolation-server-changed"] = ["owner/isolation/RepeatableRead/server", "owner/isolation/Serializable/server"],
        ["PG03A-02/fixed-key-vector"] = ["key/cross-process-vector"],
        ["PG03A-02/cross-process-key"] = ["key/cross-process-vector", "key/canonical-format"],
        ["PG03A-02/namespace-distinction"] = ["key/cross-process-vector", "key/canonical-format"],
        ["PG03A-02/numeric-uuid-format"] = ["key/canonical-format", "order/plan-dedup"],
        ["PG03A-02/unicode-parameterization"] = ["key/unicode-native", "key/canonical-format", "key/cross-process-vector"],
        ["PG03A-02/shared-reentry"] = ["shared/reentry", "shared/release", "shared/successor", "shared-exclusive/wait", "shared-exclusive/progress"],
        ["PG03A-02/exclusive-reentry"] = ["exclusive/reentry", "exclusive/release", "exclusive/successor", "exclusive-shared/wait", "exclusive-shared/progress"],
        ["PG03A-03/shared-shared"] = ["shared-shared", "shared-shared/one-release", "shared-shared/both-release"],
        ["PG03A-03/shared-exclusive"] = ["shared-exclusive/wait", "shared-exclusive/progress", "shared-exclusive/waiter-release"],
        ["PG03A-03/exclusive-shared"] = ["exclusive-shared/wait", "exclusive-shared/progress", "exclusive-shared/waiter-release"],
        ["PG03A-03/exclusive-exclusive"] = ["first-row/1-2/commit/wait", "first-row/1-2/commit/fresh-read", "first-row/1-2/commit/durable"],
        ["PG03A-03/unrelated-progress"] = ["shared-exclusive/unrelated", "shared-exclusive/unrelated-release", "exclusive-shared/unrelated", "exclusive-shared/unrelated-release"],
        ["PG03A-03/commit-release"] = ["first-row/1-2/commit/wait", "first-row/1-2/commit/fresh-read", "first-row/1-2/commit/durable", "first-row/1-2/commit/release"],
        ["PG03A-03/rollback-release"] = ["first-row/1-2/rollback/wait", "first-row/1-2/rollback/fresh-read", "first-row/1-2/rollback/durable", "first-row/1-2/rollback/release"],
        ["PG03A-03/bounded-timeout"] = ["timeout/wait", "timeout/native-error", "timeout/restored", "timeout/waiter-release"],
        ["PG03A-03/cancellation"] = ["cancellation/wait", "cancellation/native-error", "cancellation/restored", "cancellation/waiter-release", "order/partial-cancellation"],
        ["PG03A-03/pooled-successor"] = ["pool/commit/held", "pool/commit/same-backend-clean", "pool/rollback/held", "pool/rollback/same-backend-clean"],
        ["PG03A-03/timeout-restoration"] = ["shared/reentry", "exclusive/reentry", "shared-exclusive/progress", "exclusive-shared/progress", "timeout/restored", "cancellation/restored", "pool/commit/same-backend-clean", "pool/rollback/same-backend-clean"],
        ["PG03A-04/first-row-commit-a-b"] = ["first-row/1-2/commit/absent", "first-row/1-2/commit/first-reads-absence", "first-row/1-2/commit/wait", "first-row/1-2/commit/fresh-read", "first-row/1-2/commit/durable", "first-row/1-2/commit/release"],
        ["PG03A-04/first-row-commit-b-a"] = ["first-row/2-1/commit/absent", "first-row/2-1/commit/first-reads-absence", "first-row/2-1/commit/wait", "first-row/2-1/commit/fresh-read", "first-row/2-1/commit/durable", "first-row/2-1/commit/release"],
        ["PG03A-04/first-row-rollback-a"] = ["first-row/1-2/rollback/absent", "first-row/1-2/rollback/first-reads-absence", "first-row/1-2/rollback/wait", "first-row/1-2/rollback/fresh-read", "first-row/1-2/rollback/durable", "first-row/1-2/rollback/release", "first-row/1-2/rollback/fresh-owner-retry-read", "first-row/1-2/rollback/fresh-owner-retry-durable"],
        ["PG03A-04/first-row-rollback-b"] = ["first-row/2-1/rollback/absent", "first-row/2-1/rollback/first-reads-absence", "first-row/2-1/rollback/wait", "first-row/2-1/rollback/fresh-read", "first-row/2-1/rollback/durable", "first-row/2-1/rollback/release", "first-row/2-1/rollback/fresh-owner-retry-read", "first-row/2-1/rollback/fresh-owner-retry-durable"],
        ["PG03A-05/opposite-input-order"] = ["order/reversed-wait", "order/forward-wait", "order/both-progress"],
        ["PG03A-05/duplicate-resource"] = ["order/plan-dedup", "order/mixed-held"],
        ["PG03A-05/mixed-mode-order"] = ["order/plan-dedup", "order/mixed-held", "order/nested-rejections"],
        ["PG03A-05/nested-order"] = ["order/nested", "order/nested-rejections", "order/route-mixing", "order/released-prior-lock"],
        ["PG03A-05/observed-wait"] = ["order/reversed-wait", "order/forward-wait", "shared-exclusive/wait", "exclusive-shared/wait", "timeout/wait", "cancellation/wait", "order/partial-cancellation"],
        ["PG03A-05/lock-order-consumer-boundary"] = ["order/consumer-boundary", "order/route-mixing"],
    };

    internal static bool HasExactFormalMap() =>
        formalMap.Count == 38 && formalMap.Keys.ToHashSet(StringComparer.Ordinal)
            .SetEquals(Receipt.Vector(TransactionContract.Required(TransactionSelection.Locks))) &&
        expectedDiagnostics.Length == 98 &&
        expectedDiagnostics.Distinct(StringComparer.Ordinal).Count() == expectedDiagnostics.Length &&
        formalMap.Values.All(ids => ids.Length != 0 && ids.Distinct(StringComparer.Ordinal).Count() == ids.Length &&
            ids.All(id => expectedDiagnostics.Contains(id, StringComparer.Ordinal)));

    private sealed record DiagnosticObservation(string Id, bool Passed, object? Actual);

    private static object InvokeCandidate(string name, params object?[] arguments)
    {
        var method = typeof(QuantityPosting).Assembly.GetType("MyWHMS.Inventory.InventoryLocks", true)!
            .GetMethod(name, BindingFlags.Static | BindingFlags.NonPublic) ??
            throw new InvalidOperationException("Task 2 application lock primitive is missing: " + name);
        return method.Invoke(null, arguments)!;
    }

    private static Task Acquire(IUnitOfWork owner, string resource, bool shared, CancellationToken token) =>
        (Task)InvokeCandidate("AcquirePostgresAsync", owner, resource, shared, token);

    private static Task AcquireOrdered(IUnitOfWork owner, CancellationToken token,
        params (int WarehouseId, int ProductId, bool Shared)[] requested) =>
        (Task)InvokeCandidate("AcquirePostgresBalancesAsync", owner, requested, token);

    private sealed record KeyObservation(int Pid, string Culture, string AssemblySha256, string FixtureAssemblySha256,
        TransactionContract.KeyExpectation[] Keys, string[] Formatted, bool InvalidDocumentRejected, bool InvalidUtf16Rejected);

    // Pure child, intentionally no admin connection or application host.
    internal static int KeyProcess(string[] args)
    {
        if (args is not [var culture] || culture is not ("en-US" or "ar-SA")) return 2;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfo.GetCultureInfo(culture);
            var operation = Guid.Parse("01234567-89ab-cdef-0123-456789abcdef");
            var keys = TransactionContract.KeyCases.Concat(TransactionContract.PostingKeyCases)
                .Select(x => new TransactionContract.KeyExpectation(x.Resource,
                    (long)InvokeCandidate("CanonicalPostgresKey", x.Resource))).ToArray();
            var formatted = new[] {
                (string)InvokeCandidate("PostgresBalanceResource", 2, 1),
                (string)InvokeCandidate("PostgresBalanceResource", 12, 3),
                (string)InvokeCandidate("PostgresOperationResource", operation),
                (string)InvokeCandidate("PostgresDocumentResource", (byte)0, "GoodsReceive", 42L),
                (string)InvokeCandidate("PostgresDocumentResource", (byte)1, "GoodsReceive", 42L) };
            bool invalidDocument = false, invalidUtf16 = false;
            try { _ = InvokeCandidate("PostgresDocumentResource", (byte)1, "Kho Đà Nẵng", 42L); }
            catch (TargetInvocationException ex) when (ex.InnerException is ArgumentException) { invalidDocument = true; }
            try { _ = InvokeCandidate("CanonicalPostgresKey", "\uD800"); }
            catch (TargetInvocationException ex) when (ex.InnerException is System.Text.EncoderFallbackException) { invalidUtf16 = true; }
            Console.WriteLine(JsonSerializer.Serialize(new KeyObservation(Environment.ProcessId, CultureInfo.CurrentCulture.Name,
                Receipt.Hash(typeof(QuantityPosting).Assembly.Location), Receipt.Hash(typeof(Program).Assembly.Location),
                keys, formatted, invalidDocument, invalidUtf16), Receipt.Json));
            return 0;
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 1; }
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
        bool shared, Task pending, CancellationToken token, long key = Key)
    {
        var clock = Stopwatch.StartNew();
        while (clock.Elapsed < TimeSpan.FromSeconds(5) && !pending.IsCompleted)
        {
            if (await Held(observer, pid, key, shared ? "ShareLock" : "ExclusiveLock", false, token) == 1)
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

    internal static async Task<int> Run(FixtureOptions options, ArtifactPlan artifacts)
    {
        // Admission and loaded artifact identity precede receipt creation,
        // process launch or any database mutation.
        try
        {
            if (options.Stage != PostgresStage.PG03A || options.CheckSet != PostgresCheckSet.Locks ||
                options.FailureProbe || options.ProcessCleanupFailure || options.ReviewFixes ||
                !options.Disposable || options.SourceSha != options.FixtureSha || !HasExactFormalMap())
                throw new InvalidOperationException("Only exact PG03A/Locks is admitted.");
            artifacts.Verify(options.Stage, options.CheckSet, options.Report, options.SourceSha);
            ArtifactPreflight.PlainDirectory(options.Report);
            if (File.Exists(Path.Combine(options.Report, "fixture.json")))
                throw new InvalidOperationException("A fresh fixture receipt path is required.");
            if (Receipt.Hash(typeof(QuantityPosting).Assembly.Location) != artifacts.Current.AssemblySha256)
                throw new InvalidOperationException("Loaded application differs from the qualified current artifact.");
        }
        catch (Exception ex) { Console.Error.WriteLine(ex); return 2; }

        var report = options.Report;
        Directory.CreateDirectory(report);
        Directory.SetCurrentDirectory(artifacts.Current.Directory);
        var ownership = new Receipt(Path.Combine(report, "fixture.json"), options.SourceSha,
            options.FixtureSha, stage: PostgresStage.PG03A, checkSet: PostgresCheckSet.Locks)
        {
            CurrentArtifact = artifacts.Current,
            ArtifactPlanPath = options.Artifacts
        };
        var checks = new List<DiagnosticObservation>();
        var checkIds = new HashSet<string>(StringComparer.Ordinal);
        ownership.Facts["artifactPlan"] = artifacts;
        ownership.Facts["expectedDiagnostics"] = expectedDiagnostics;
        ownership.Facts["diagnosticMap"] = formalMap;
        ownership.Facts["lockDiagnostics"] = checks;
        ownership.Facts["artifacts"] = new[] { "MyWHMS.Web.dll", "MyWHMS.Web.deps.json", "MyWHMS.Web.runtimeconfig.json",
            "PostgresFixture.dll", "Npgsql.dll" }.ToDictionary(x => x, Receipt.Hash);
        ownership.Facts["deadlineSeconds"] = 100;
        ownership.Save();
        PostgresDatabase? database = null;
        Receipt.Failure? primary = null;
        var secondary = new List<Receipt.Failure>();
        bool databaseRemoved = false;
        string? serverVersionNumber = null;
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(100));
        var token = deadline.Token;

        void Check(string id, bool passed, object? actual = null)
        {
            if (!expectedDiagnostics.Contains(id, StringComparer.Ordinal) || !checkIds.Add(id))
                throw new InvalidOperationException("Unexpected or duplicate lock diagnostic: " + id);
            checks.Add(new(id, passed, actual));
            ownership.Save();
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
            database = new PostgresDatabase(ownership, disposable: true, failureProbe: false, purpose: "locks");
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

            // Verify the real code-owned PG02 capability boundary, including
            // denied routes with a counting downstream/factory sentinel.
            var gateConnections = new ProviderCases.Connections();
            var policy = new DatabaseCapabilities(gateConnections);
            var actions = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>().ToArray();
            var futureDomains = new[] { "MyWHMS.Inventory", "MyWHMS.Purchasing", "MyWHMS.Sales", "MyWHMS.Transfers",
                "MyWHMS.Adjustments", "MyWHMS.StockCounts", "MyWHMS.Attachments", "MyWHMS.Reports", "MyWHMS.Mobile" };
            var future = actions.Where(x => futureDomains.Any(d => x.ControllerTypeInfo.FullName?.StartsWith(d + ".", StringComparison.Ordinal) == true)).ToArray();
            var availableFuture = future.SelectMany(x => new[] { "GET", "POST", "PUT", "DELETE" }
                .Where(method => policy.IsActionAvailable(x, method))
                .Select(method => x.ControllerTypeInfo.FullName + "/" + x.ActionName + "/" + method)).ToArray();
            var gateFacts = new List<object>();
            bool gatesPassed = true;
            foreach (var (method, path) in CatalogContract.DeniedRoutes)
            {
                using var scope = host.Services.CreateScope();
                var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider,
                    User = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.Name, "admin"),
                        new Claim(ClaimTypes.NameIdentifier, "1")], "Fixture")) };
                http.Request.Method = method;
                http.Request.Path = path;
                http.Response.Body = new MemoryStream();
                var matched = actions.SingleOrDefault(x => string.Equals("/" + x.AttributeRouteInfo?.Template?.TrimStart('/'),
                    path, StringComparison.OrdinalIgnoreCase));
                if (matched != null) http.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(matched), "fixture"));
                else if (!path.StartsWith("/DynamicData/", StringComparison.Ordinal) && !path.StartsWith("/DynJS.axd/", StringComparison.Ordinal))
                    throw new InvalidOperationException("Required denied route has no real action: " + path);
                int downstream = 0;
                await new DatabaseCapabilityMiddleware(_ =>
                {
                    downstream++;
                    gateConnections.NewByKey("Default");
                    return Task.CompletedTask;
                }).Invoke(http, policy, host.Services.GetRequiredService<ITextLocalizer>());
                var body = System.Text.Encoding.UTF8.GetString(((MemoryStream)http.Response.Body).ToArray());
                bool gatePassed = http.Response.StatusCode == 503 && body.Contains("CapabilityUnavailable", StringComparison.Ordinal) &&
                    downstream == 0 && gateConnections.Calls == 0;
                gatesPassed &= gatePassed;
                gateFacts.Add(new { method, path, status = http.Response.StatusCode, downstream, gatePassed });
            }
            Check("order/consumer-boundary", policy.IsRestrictedPostgres && future.Length > 0 &&
                availableFuture.Length == 0 && gatesPassed && gateConnections.Calls == 0,
                new { futureActionCount = future.Length, availableFuture, gateFacts, gateConnections.Calls });

            // The application schema is untouched. This independently observed
            // relation is owned exclusively by the disposable diagnostic.
            await PostgresDatabase.Execute(observer,
                "CREATE TABLE public.pg03a_lock_probe(id integer PRIMARY KEY, value integer NOT NULL)", token);

            var expectedKeys = TransactionContract.KeyCases.Concat(TransactionContract.PostingKeyCases).ToArray();
            var formatted = new[] { "Inventory:Balance:2:1", "Inventory:Balance:12:3",
                "Inventory:Operation:01234567-89ab-cdef-0123-456789abcdef",
                "Inventory:Document:0:GoodsReceive:42", "Inventory:Document:1:GoodsReceive:42" };
            var keyResults = new List<KeyObservation>();
            foreach (var culture in new[] { "en-US", "ar-SA" })
            {
                ProcessFact fact;
                int exit;
                await using (var child = ApplicationProcess.KeyChild(ownership, report, culture))
                {
                    fact = child.Fact;
                    exit = await child.Wait(token);
                }
                if (exit != 0 || fact.CleanupFailures.Count != 0 || !fact.CleanupAttempted || !fact.StreamsDrained ||
                    fact.Id == null || fact.StoppedByFixture)
                    throw new InvalidOperationException("Canonical key child failed or did not clean up.");
                var observed = JsonSerializer.Deserialize<KeyObservation>(File.ReadAllText(fact.Stdout), Receipt.Json)
                    ?? throw new InvalidOperationException("Canonical key child did not retain actual observations.");
                if (observed.Pid != fact.Id || observed.Culture != culture || observed.Pid == Environment.ProcessId ||
                    observed.AssemblySha256 != artifacts.Current.AssemblySha256 ||
                    observed.FixtureAssemblySha256 != artifacts.FixtureAssemblySha256)
                    throw new InvalidOperationException("Canonical key child identity mismatch.");
                keyResults.Add(observed);
            }
            Check("key/cross-process-vector", keyResults.Select(x => x.Pid).Distinct().Count() == 2 &&
                keyResults.All(x => x.Keys.SequenceEqual(expectedKeys) && x.InvalidUtf16Rejected &&
                    x.Keys.Select(k => k.Key).Distinct().Count() == expectedKeys.Length), keyResults);
            Check("key/canonical-format", keyResults.All(x => x.Formatted.SequenceEqual(formatted) &&
                x.InvalidDocumentRejected), new { formatted, observed = keyResults.Select(x => x.Formatted) });
            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                var unicode = expectedKeys.Skip(14).Take(2).ToArray();
                foreach (var sample in unicode) await Acquire(owner, sample.Resource, false, token);
                Check("key/unicode-native", unicode[0].Resource.Normalize() == unicode[1].Resource.Normalize() &&
                    unicode[0].Key != unicode[1].Key &&
                    await Held(observer, pid, unicode[0].Key, "ExclusiveLock", true, token) == 1 &&
                    await Held(observer, pid, unicode[1].Key, "ExclusiveLock", true, token) == 1 &&
                    await AllAdvisory(observer, pid, token) == 2, new { pid, unicode });
            }

            foreach (var shared in new[] { false, true })
            {
                var name = shared ? "shared" : "exclusive";
                using var connection = connections.NewByKey("Default");
                int pid;
                string before;
                using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    pid = Pid(connection);
                    var actual = connection.GetCurrentActualTransaction();
                    before = Timeout(connection);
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
                Check(name + "/successor", Timeout(connection) == before &&
                    await AllAdvisory(observer, Pid(connection), token) == 0);
            }

            async Task<long> ProbeRows() => (long)(await PostgresDatabase.Row(observer,
                "SELECT count(*) FROM public.pg03a_lock_probe", token))[0]!;

            // Reject stale or unbound owners before acquiring even an absent-row lock.
            async Task<Exception?> RejectOwner(IUnitOfWork owner)
            {
                try { await Acquire(owner, Resource, false, token); return null; }
                catch (Exception ex) { return ex; }
            }

            using (var connection = connections.NewByKey("Default"))
            using (var unbound = new UnitOfWork(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                var error = await RejectOwner(unbound);
                Check("owner/unbound", error is InvalidOperationException &&
                    await ProbeRows() == 0 && await AllAdvisory(observer, pid, token) == 0 &&
                    SqlHelper.ExecuteScalar(connection, "SELECT 1") is 1,
                    error == null ? null : Receipt.Failure.From(error));
            }

            foreach (var completion in new[] { "commit", "rollback", "async-dispose" })
            {
                using var connection = connections.NewByKey("Default");
                var predecessor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                try
                {
                    if (completion == "commit") predecessor.Commit();
                }
                finally
                {
                    if (completion == "async-dispose") await predecessor.DisposeAsync();
                    else predecessor.Dispose();
                }

                using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var pid = Pid(connection);
                var error = await RejectOwner(predecessor);
                Check("owner/stale-" + completion, error is InvalidOperationException &&
                    await ProbeRows() == 0 && await AllAdvisory(observer, pid, token) == 0 &&
                    SqlHelper.ExecuteScalar(connection, "SELECT 1") is 1,
                    error == null ? null : Receipt.Failure.From(error));
                await Acquire(successor, Resource, false, token);
                Check("owner/stale-" + completion + "/live-successor",
                    await Held(observer, pid, Key, "ExclusiveLock", true, token) == 1);
            }

            foreach (var (requested, serverChanged) in new[] {
                (IsolationLevel.RepeatableRead, false), (IsolationLevel.Serializable, false),
                (IsolationLevel.RepeatableRead, true), (IsolationLevel.Serializable, true) })
            {
                using var connection = connections.NewByKey("Default");
                using var owner = BusinessUnitOfWork.Begin(connection,
                    serverChanged ? IsolationLevel.ReadCommitted : requested);
                // SET TRANSACTION must precede the first query on the server.
                if (serverChanged)
                    await Native(connection, requested == IsolationLevel.RepeatableRead ?
                        "SET TRANSACTION ISOLATION LEVEL REPEATABLE READ" :
                        "SET TRANSACTION ISOLATION LEVEL SERIALIZABLE", token);
                var pid = Pid(connection);
                var providerIsolation = connection.GetCurrentActualTransaction()?.IsolationLevel;
                var serverIsolation = SqlHelper.ExecuteScalar(connection, "SHOW transaction_isolation") as string;
                var error = await RejectOwner(owner);
                Check("owner/isolation/" + requested + (serverChanged ? "/server" : "/driver"),
                    error is NotSupportedException &&
                    providerIsolation == (serverChanged ? IsolationLevel.ReadCommitted : requested) &&
                    serverIsolation == (requested == IsolationLevel.RepeatableRead ? "repeatable read" : "serializable") &&
                    await AllAdvisory(observer, pid, token) == 0,
                    new { providerIsolation, serverIsolation, error = error == null ? null : Receipt.Failure.From(error) });
            }

            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                var legacy = typeof(QuantityPosting).Assembly.GetType("MyWHMS.Inventory.InventoryLocks", true)!
                    .GetMethod("Acquire", BindingFlags.Static | BindingFlags.NonPublic)!;
                Exception? error = null;
                try { legacy.Invoke(null, [connection, Resource, null, false]); }
                catch (TargetInvocationException ex) { error = ex.InnerException; }
                Check("owner/legacy-postgres-rejected", error is NotSupportedException &&
                    await AllAdvisory(observer, pid, token) == 0 &&
                    SqlHelper.ExecuteScalar(connection, "SELECT 1") is 1,
                    error == null ? null : Receipt.Failure.From(error));
            }

            // A server-side failure before lock acquisition can leave a live
            // driver transaction aborted. Preflight cannot prove recovery.
            {
                using var connection = connections.NewByKey("Default");
                int pid;
                Exception? original = null;
                Exception? rejected;
                using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    pid = Pid(connection);
                    await WriteValue(connection, 17, token);
                    try { await Native(connection, "SELECT 1 / @value", token, 0); }
                    catch (PostgresException ex) { original = ex; }
                    rejected = await RejectOwner(owner);
                } // The caller, not the helper, rolls back.
                var durable = await PostgresDatabase.Row(observer,
                    "SELECT count(*) FROM public.pg03a_lock_probe WHERE id=1", token);
                Check("owner/aborted-preflight-requires-rollback",
                    NativeError(original)?.SqlState == "22012" &&
                    NativeError(rejected)?.SqlState == "25P02" &&
                    rejected?.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] is true &&
                    await AllAdvisory(observer, pid, token) == 0 &&
                    (long)durable[0]! == 0,
                    new { originalState = NativeError(original)?.SqlState,
                        rejectedState = NativeError(rejected)?.SqlState,
                        rollbackRequired = rejected?.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"],
                        durableRows = durable[0] });
            }

            async Task<int> DurableValue() =>
                (int)(await PostgresDatabase.Row(observer,
                    "SELECT COALESCE((SELECT value FROM public.pg03a_lock_probe WHERE id=1),0)", token))[0]!;
            async Task ClearProbe() =>
                await PostgresDatabase.Execute(observer, "DELETE FROM public.pg03a_lock_probe", token);

            // Real same-owner write and independent durable commit.
            using (var connection = connections.NewByKey("Default"))
            {
                var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                using (owner)
                {
                    var native = connection.GetCurrentActualTransaction();
                    var pid = Pid(connection);
                    await Acquire(owner, Resource, false, token);
                    await WriteValue(connection, 1, token);
                    var bound = ReferenceEquals(native, connection.GetCurrentActualTransaction()) &&
                        native?.IsolationLevel == IsolationLevel.ReadCommitted &&
                        (string?)await Native(connection, "SHOW transaction_isolation", token) == "read committed" &&
                        await Held(observer, pid, Key, "ExclusiveLock", true, token) == 1 &&
                        await DurableValue() == 0;
                    owner.Commit();
                    Check("owner/active-persisted", bound && await DurableValue() == 1 &&
                        await AllAdvisory(observer, pid, token) == 0, new { bound, pid, durable = await DurableValue() });
                }
            }
            await ClearProbe();

            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                connection.Close();
                var error = await RejectOwner(owner);
                Check("owner/closed-connection", error is InvalidOperationException &&
                    await AllAdvisory(observer, pid, token) == 0 && await DurableValue() == 0,
                    new { pid, state = connection.State, error = error == null ? null : Receipt.Failure.From(error) });
            }
            // Actual PostgreSQL driver paired with the wrong Serenity dialect.
            using (var connection = new WrappedConnection(new NpgsqlConnection(database.ConnectionString), SqlServer2012Dialect.Instance))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = (int)(await Native(connection, "SELECT pg_backend_pid()", token))!;
                var error = await RejectOwner(owner);
                Check("owner/provider-mismatch", error is NotSupportedException &&
                    await AllAdvisory(observer, pid, token) == 0 && await DurableValue() == 0 &&
                    await Native(connection, "SELECT 1", token) is 1,
                    new { pid, dialect = connection.GetDialect().ServerType, error = error == null ? null : Receipt.Failure.From(error) });
            }

            // Recreate a *committable* transaction after the actual preflight
            // failure using a fixture-only outer savepoint. The owner must
            // still reject commit; an exception Data flag alone cannot do it.
            async Task<Exception> Poison(IUnitOfWork owner)
            {
                var connection = owner.Connection;
                var transaction = (NpgsqlTransaction)connection.GetCurrentActualTransaction()!;
                await transaction.SaveAsync("fixture_outer", token);
                try { await Native(connection, "SELECT 1 / @value", token, 0); }
                catch (PostgresException ex) when (ex.SqlState == "22012") { }
                var failure = await RejectOwner(owner);
                if (NativeError(failure)?.SqlState != "25P02" ||
                    failure?.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] is not true)
                    throw new InvalidOperationException("Expected native rollback-required disposition.", failure);
                await transaction.RollbackAsync("fixture_outer", token);
                await transaction.ReleaseAsync("fixture_outer", token);
                if (await Native(connection, "SELECT 1", token) is not 1)
                    throw new InvalidOperationException("Fixture did not restore a committable server transaction.");
                return failure;
            }

            foreach (var asyncCommit in new[] { false, true })
            {
                using var connection = connections.NewByKey("Default");
                int pid;
                bool rejected, rejectedAgain;
                var commits = 0; var rollbacks = 0;
                using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    pid = Pid(connection);
                    owner.OnCommit += () => commits++;
                    owner.OnRollback += () => rollbacks++;
                    await Acquire(owner, Resource, false, token);
                    await WriteValue(connection, 17, token);
                    var failure = await Poison(owner);
                    rejectedAgain = await RejectOwner(owner) is InvalidOperationException next &&
                        ReferenceEquals(next.InnerException, failure);
                    rejected = false;
                    try { if (asyncCommit) await owner.CommitAsync(token); else owner.Commit(); }
                    catch (InvalidOperationException ex) when (ReferenceEquals(ex.InnerException, failure)) { rejected = true; }
                }
                Check("owner/poison/" + (asyncCommit ? "commit-async" : "commit"),
                    rejected && rejectedAgain && commits == 0 && rollbacks == 1 &&
                    await DurableValue() == 0 && await AllAdvisory(observer, pid, token) == 0,
                    new { pid, rejected, rejectedAgain, commits, rollbacks, durable = await DurableValue() });
            }

            // Use the actual registered native endpoint filter, not a fake
            // UOW or a wrapper-only completion. Its delegate touches only the
            // disposable probe relation, never permission or inventory tables.
            var descriptor = host.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>().Single(x => x.ControllerTypeInfo.AsType() == typeof(RolePermissionEndpoint) &&
                    x.ActionName == "Update");
            foreach (var asyncFilter in new[] { false, true })
            foreach (var completion in new[] { "commit", "rollback", "poison" })
            {
                await ClearProbe();
                using var scope = host.Services.CreateScope();
                var http = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
                var action = new ActionContext(http, new RouteData(), descriptor);
                await using var endpoint = new RolePermissionEndpoint();
                endpoint.ControllerContext = new ControllerContext(action);
                var executing = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), endpoint);
                ActionExecutedContext? executed = null;
                Exception? expectedFailure = null;
                bool callbackRan = false, successorUsable = false, staleRejected = false, sameConnection = false;
                int commits = 0, rollbacks = 0, pid = 0;
                async Task<ActionExecutedContext> Invoke()
                {
                    var supplied = (IUnitOfWork)executing.ActionArguments["uow"]!;
                    pid = Pid(supplied.Connection);
                    if (supplied is not BusinessUnitOfWork)
                        throw new InvalidOperationException("Native endpoint failed to supply a bound owner.");
                    supplied.OnCommit += () => commits++;
                    supplied.OnRollback += () => rollbacks++;
                    void Callback()
                    {
                        callbackRan = true;
                        using var successor = BusinessUnitOfWork.Begin(supplied.Connection, IsolationLevel.ReadCommitted);
                        sameConnection = ReferenceEquals(successor.Connection, supplied.Connection);
                        staleRejected = RejectOwner(supplied).GetAwaiter().GetResult() is InvalidOperationException;
                        Acquire(successor, Resource, false, token).GetAwaiter().GetResult();
                        successorUsable = Held(observer, Pid(successor.Connection), Key, "ExclusiveLock", true, token).GetAwaiter().GetResult() == 1;
                    }
                    if (completion == "commit") supplied.OnCommit += Callback;
                    else supplied.OnRollback += Callback;
                    await Acquire(supplied, Resource, false, token);
                    await WriteValue(supplied.Connection, 17, token);
                    if (completion == "poison") expectedFailure = await Poison(supplied);
                    else if (completion == "rollback") expectedFailure = new InvalidOperationException("Fixture action failed.");
                    executed = new ActionExecutedContext(action, [], endpoint)
                    {
                        Result = new ObjectResult(new { ok = true }),
                        // A poisoned action deliberately catches the exception
                        // and returns a seemingly successful result.
                        Exception = completion == "rollback" ? expectedFailure : null
                    };
                    return executed;
                }
                if (asyncFilter)
                    await endpoint.OnActionExecutionAsync(executing, async () => { await Task.Yield(); return await Invoke(); });
                else
                {
                    endpoint.OnActionExecuting(executing);
                    endpoint.OnActionExecuted(await Invoke());
                }
                var committed = completion == "commit";
                Check("owner/native/" + (asyncFilter ? "async" : "sync") + "/" + completion,
                    callbackRan && sameConnection && staleRejected && successorUsable &&
                    commits == (committed ? 1 : 0) && rollbacks == (committed ? 0 : 1) &&
                    ReferenceEquals(executed?.Exception, expectedFailure) &&
                    (committed || executed?.ExceptionHandled == false) &&
                    await DurableValue() == (committed ? 17 : 0) &&
                    await AllAdvisory(observer, pid, token) == 0,
                    new { callbackRan, sameConnection, staleRejected, successorUsable, commits, rollbacks, pid,
                        exceptionRetained = ReferenceEquals(executed?.Exception, expectedFailure), durable = await DurableValue() });
            }
            await ClearProbe();

            // Mixed-mode and nested cases use the following independently
            // frozen keys. Separate contention cases below distinguish numeric
            // ordering from both ordinal resource strings and signed hashes.
            const long lower = -7218201831759015982L; // Inventory:Balance:2:1
            const long higher = OtherKey;            // Inventory:Balance:12:3
            const string lowerResource = "Inventory:Balance:2:1";
            var requests = new (int WarehouseId, int ProductId, bool Shared)[] { (12, 3, true), (2, 1, true), (12, 3, false) };
            var planned = ((int WarehouseId, int ProductId, bool Shared)[])InvokeCandidate("PlanPostgresBalances", requests);
            Check("order/plan-dedup", planned.SequenceEqual(new (int, int, bool)[] { (2, 1, true), (12, 3, false) }),
                planned.Select(x => new { x.WarehouseId, x.ProductId, x.Shared }).ToArray());
            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                await AcquireOrdered(owner, token, requests);
                Check("order/mixed-held", await Held(observer, pid, lower, "ShareLock", true, token) == 1 &&
                    await Held(observer, pid, higher, "ExclusiveLock", true, token) == 1 &&
                    await AllAdvisory(observer, pid, token) == 2);
            }

            // Each pair reverses both ordinal string order and signed hash order
            // relative to numeric domain order. Exercise warehouse and product
            // precedence separately; expected bigint literals are independent.
            var orderCases = new[] {
                (Name: "warehouse", LowWarehouse: 1, LowProduct: 23, HighWarehouse: 12, HighProduct: 3,
                    LowResource: Resource, HighResource: Other, LowKey: Key, HighKey: OtherKey),
                (Name: "product", LowWarehouse: 1, LowProduct: 3, HighWarehouse: 1, HighProduct: 23,
                    LowResource: "Inventory:Balance:1:3", HighResource: Resource,
                    LowKey: 1876409506258086711L, HighKey: Key)
            };
            var orderResults = new List<(bool Reversed, bool Forward, bool Progress, object Actual)>();
            foreach (var item in orderCases)
            {
                if ((item.LowWarehouse, item.LowProduct).CompareTo((item.HighWarehouse, item.HighProduct)) >= 0 ||
                    string.CompareOrdinal(item.LowResource, item.HighResource) <= 0 || item.LowKey <= item.HighKey)
                    throw new InvalidOperationException("Lock-order oracle does not distinguish numeric, ordinal and signed hash order.");

                using var cc = connections.NewByKey("Default");
                using var ca = connections.NewByKey("Default");
                using var cb = connections.NewByKey("Default");
                using var blocker = BusinessUnitOfWork.Begin(cc, IsolationLevel.ReadCommitted);
                using var a = BusinessUnitOfWork.Begin(ca, IsolationLevel.ReadCommitted);
                using var b = BusinessUnitOfWork.Begin(cb, IsolationLevel.ReadCommitted);
                using var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                Task? pendingA = null, pendingB = null;
                try
                {
                    var pc = Pid(cc); var pa = Pid(ca); var pb = Pid(cb);
                    var low = (item.LowWarehouse, item.LowProduct, false);
                    var high = (item.HighWarehouse, item.HighProduct, false);
                    await Acquire(blocker, item.LowResource, false, token);
                    pendingA = AcquireOrdered(a, waitCancellation.Token, high, low);
                    var reversed = new[] { pc, pa, pb }.Distinct().Count() == 3 &&
                        await WaitObserved(observer, pa, false, pendingA, token, item.LowKey) &&
                        await Held(observer, pa, item.HighKey, "ExclusiveLock", true, token) == 0;
                    blocker.Commit();
                    await pendingA; pendingA = null;
                    pendingB = AcquireOrdered(b, waitCancellation.Token, low, high);
                    var forward = await WaitObserved(observer, pb, false, pendingB, token, item.LowKey) &&
                        await Held(observer, pb, item.HighKey, "ExclusiveLock", true, token) == 0 &&
                        await Held(observer, pa, item.LowKey, "ExclusiveLock", true, token) == 1 &&
                        await Held(observer, pa, item.HighKey, "ExclusiveLock", true, token) == 1 &&
                        await AllAdvisory(observer, pa, token) == 2;
                    a.Commit();
                    await pendingB; pendingB = null;
                    var bHeld = await AllAdvisory(observer, pb, token);
                    var bothKeysHeld = await Held(observer, pb, item.LowKey, "ExclusiveLock", true, token) == 1 &&
                        await Held(observer, pb, item.HighKey, "ExclusiveLock", true, token) == 1;
                    b.Commit();
                    var progress = bHeld == 2 && bothKeysHeld &&
                        await AllAdvisory(observer, pc, token) == 0 &&
                        await AllAdvisory(observer, pa, token) == 0 &&
                        await AllAdvisory(observer, pb, token) == 0;
                    orderResults.Add((reversed, forward, progress, new { item.Name, pc, pa, pb,
                        expectedFirst = item.LowKey, expectedSecond = item.HighKey, item.LowResource, item.HighResource,
                        reversed, forward, progress, bHeld, bothKeysHeld }));
                }
                finally { await Drain(pendingA, waitCancellation); await Drain(pendingB, waitCancellation); }
            }
            Check("order/reversed-wait", orderResults.Count == 2 && orderResults.All(x => x.Reversed),
                orderResults.Select(x => x.Actual).ToArray());
            Check("order/forward-wait", orderResults.Count == 2 && orderResults.All(x => x.Forward),
                orderResults.Select(x => x.Actual).ToArray());
            Check("order/both-progress", orderResults.Count == 2 && orderResults.All(x => x.Progress),
                orderResults.Select(x => x.Actual).ToArray());

            async Task<bool> RejectOrdered(IUnitOfWork owner, params (int, int, bool)[] keys)
            {
                try { await AcquireOrdered(owner, token, keys); return false; }
                catch (InvalidOperationException) { return true; }
            }
            bool orderedToDirect, directToOrdered;
            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                await AcquireOrdered(owner, token, (2, 1, true));
                await AcquireOrdered(owner, token, (12, 3, false), (2, 1, true));
                Check("order/nested", await Held(observer, pid, lower, "ShareLock", true, token) == 1 &&
                    await Held(observer, pid, higher, "ExclusiveLock", true, token) == 1 &&
                    await AllAdvisory(observer, pid, token) == 2);
                bool earlierRejected = await RejectOrdered(owner, (1, 23, false));
                bool upgradeRejected = await RejectOrdered(owner, (2, 1, false));
                Check("order/nested-rejections", earlierRejected && upgradeRejected &&
                    await AllAdvisory(observer, pid, token) == 2 &&
                    await Held(observer, pid, Key, "ExclusiveLock", true, token) == 0 &&
                    await Held(observer, pid, lower, "ExclusiveLock", true, token) == 0 &&
                    await Native(connection, "SELECT 1", token) is 1);
                orderedToDirect = await RejectOwner(owner) is InvalidOperationException &&
                    await AllAdvisory(observer, pid, token) == 2;
            }
            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                await Acquire(owner, Resource, false, token);
                directToOrdered = await RejectOrdered(owner, (2, 1, false)) &&
                    await AllAdvisory(observer, pid, token) == 1;
            }
            Check("order/route-mixing", orderedToDirect && directToOrdered, new { orderedToDirect, directToOrdered });

            // A later lock failure may be recoverable in isolation but the
            // whole ordered acquisition is not successful. Poison the owner.
            using (var ca = connections.NewByKey("Default"))
            using (var cb = connections.NewByKey("Default"))
            using (var a = BusinessUnitOfWork.Begin(ca, IsolationLevel.ReadCommitted))
            using (var b = BusinessUnitOfWork.Begin(cb, IsolationLevel.ReadCommitted))
            using (var waitCancellation = CancellationTokenSource.CreateLinkedTokenSource(token))
            {
                Task? pending = null;
                try
                {
                    var pb = Pid(cb);
                    await Acquire(a, Other, false, token);
                    await WriteValue(cb, 17, token);
                    pending = AcquireOrdered(b, waitCancellation.Token, (12, 3, false), (2, 1, false));
                    bool observed = await WaitObserved(observer, pb, false, pending, token, higher) &&
                        await Held(observer, pb, lower, "ExclusiveLock", true, token) == 1;
                    waitCancellation.Cancel();
                    Exception? failure = null;
                    try { await pending; } catch (Exception ex) { failure = ex; }
                    pending = null;
                    bool rejected = false;
                    try { b.Commit(); }
                    catch (InvalidOperationException ex) when (ReferenceEquals(ex.InnerException, failure)) { rejected = true; }
                    b.Dispose();
                    Check("order/partial-cancellation", observed &&
                        (failure is OperationCanceledException || NativeError(failure)?.SqlState == "57014") &&
                        failure?.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] is true && rejected &&
                        await AllAdvisory(observer, pb, token) == 0 && await DurableValue() == 0,
                        new { observed, rejected, sqlState = NativeError(failure)?.SqlState, durable = await DurableValue() });
                }
                finally { await Drain(pending, waitCancellation); }
            }
            // An external savepoint rollback must not let a nested request
            // pretend an earlier lock is still held.
            using (var connection = connections.NewByKey("Default"))
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var pid = Pid(connection);
                var transaction = (NpgsqlTransaction)connection.GetCurrentActualTransaction()!;
                await transaction.SaveAsync("fixture_order", token);
                await AcquireOrdered(owner, token, (2, 1, false));
                await transaction.RollbackAsync("fixture_order", token);
                await transaction.ReleaseAsync("fixture_order", token);
                var released = await AllAdvisory(observer, pid, token) == 0;
                Exception? failure = null;
                try { await AcquireOrdered(owner, token, (12, 3, false)); }
                catch (InvalidOperationException ex) { failure = ex; }
                bool rejected = false;
                try { owner.Commit(); }
                catch (InvalidOperationException ex) when (ReferenceEquals(ex.InnerException, failure)) { rejected = true; }
                Check("order/released-prior-lock", released && failure?.Data["MyWHMS.InventoryLock.RequiresOwnerRollback"] is true &&
                    rejected && await AllAdvisory(observer, pid, token) == 0, new { released, rejected, pid });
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
                    var recovering = scenario is "timeout" or "cancellation";
                    if (recovering)
                    {
                        // Work and a caller-owned lock established before the
                        // helper's private savepoint must survive recovery.
                        await Acquire(b, Other, false, token);
                        await WriteValue(cb, 17, token);
                    }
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
                        var retainedValue = await ReadValue(cb, token);
                        var retainedLock = await Held(observer, pb, OtherKey, "ExclusiveLock", true, token);
                        var failedLock = await Held(observer, pb, Key, "ExclusiveLock", true, token);
                        var durableBeforeCommit = await DurableValue();
                        Check(scenario + "/restored", Timeout(cb) == previous &&
                            SqlHelper.ExecuteScalar(cb, "SELECT 1") is 1 &&
                            retainedValue == 17 && retainedLock == 1 && failedLock == 0 &&
                            durableBeforeCommit == 0 && await AllAdvisory(observer, pb, token) == 1 &&
                            await Held(observer, pa, Key, aShared ? "ShareLock" : "ExclusiveLock", true, token) == 1,
                            new { previous, after = Timeout(cb), retainedValue, retainedLock, failedLock, durableBeforeCommit });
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
                            Check(scenario + "/unrelated-release", !pending.IsCompleted && await AllAdvisory(observer, pc, token) == 0);
                        }
                        if (scenario == "shared-exclusive") a.Commit(); else a.Dispose();
                        await pending;
                        pending = null;
                        Check(scenario + "/progress", Timeout(cb) == previous &&
                            await AllAdvisory(observer, pa, token) == 0 &&
                            await Held(observer, pb, Key, bShared ? "ShareLock" : "ExclusiveLock", true, token) == 1);
                    }
                    b.Commit();
                    var durableAfterCommit = await DurableValue();
                    Check(scenario + "/waiter-release", await AllAdvisory(observer, pb, token) == 0 &&
                        durableAfterCommit == (recovering ? 17 : 0), new { pb, durable = durableAfterCommit });
                    if (recovering) await ClearProbe();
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

            // The normal disposable fixture disables pooling. Test a deliberately
            // single-backend pool separately, so a mere new connection is not proof.
            var poolSettings = new NpgsqlConnectionStringBuilder(database.ConnectionString)
            {
                Pooling = true, MaxPoolSize = 1, MinPoolSize = 0, NoResetOnClose = false
            };
            Environment.SetEnvironmentVariable("Data__Default__ConnectionString", poolSettings.ConnectionString);
            try
            {
                using var pooledHost = MyWHMS.Program.CreateHostBuilder(["--contentRoot", artifacts.Current.Directory]).Build();
                var pooledConnections = pooledHost.Services.GetRequiredService<ISqlConnections>();
                foreach (var commit in new[] { true, false })
                {
                    var name = commit ? "pool/commit" : "pool/rollback";
                    int pid;
                    string originalTimeout;
                    using (var connection = pooledConnections.NewByKey("Default"))
                    using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                    {
                        pid = Pid(connection);
                        originalTimeout = Timeout(connection);
                        await Native(connection, "SELECT set_config('lock_timeout','2s',true)", token);
                        await Acquire(owner, Resource, false, token);
                        Check(name + "/held", await Held(observer, pid, Key, "ExclusiveLock", true, token) == 1 &&
                            Timeout(connection) == "2s");
                        if (commit) owner.Commit();
                    }
                    using (var connection = pooledConnections.NewByKey("Default"))
                    using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                    {
                        var successorPid = Pid(connection);
                        Check(name + "/same-backend-clean", successorPid == pid &&
                            Timeout(connection) == originalTimeout &&
                            await AllAdvisory(observer, successorPid, token) == 0,
                            new { pid, successorPid, originalTimeout, observed = Timeout(connection) });
                    }
                }
            }
            finally
            {
                Environment.SetEnvironmentVariable("Data__Default__ConnectionString", database.ConnectionString);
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
        }

        // Completion is fail-closed. Record all raw observations and cleanup
        // even on failure. Do not synthesize formal rows from the expected vector.
        ownership.PrimaryFailure = primary;
        ownership.CleanupFailures.AddRange(secondary);
        var processesStopped = ownership.Processes.Count == 2 &&
            ownership.Processes.All(x => x.Id.HasValue && x.ExitCode == 0 && x.CleanupAttempted &&
                x.StreamsDrained && x.CleanupFailures.Count == 0 && !x.StoppedByFixture);
        ownership.Facts["databaseRemoved"] = databaseRemoved;
        ownership.Facts["processesStopped"] = processesStopped;
        ownership.Facts["provider"] = new { serverVersionNumber,
            driverVersion = typeof(NpgsqlConnection).Assembly.GetName().Version?.ToString(),
            runtimeVersion = Environment.Version.ToString() };
        bool allObserved = HasExactFormalMap() && checks.Count == expectedDiagnostics.Length &&
            checkIds.SetEquals(expectedDiagnostics) && checks.All(x => x.Passed);
        try
        {
            foreach (var process in ownership.Processes)
            {
                if (!process.StdoutDrained) ownership.UndrainedLogs.Add(Path.GetRelativePath(report, process.Stdout));
                if (!process.StderrDrained) ownership.UndrainedLogs.Add(Path.GetRelativePath(report, process.Stderr));
            }
            foreach (var log in Directory.EnumerateFiles(report, "*.log", SearchOption.AllDirectories)
                .Where(log => Path.GetFileName(log) is not ("fixture.stdout.log" or "fixture.stderr.log") &&
                    !ownership.UndrainedLogs.Contains(Path.GetRelativePath(report, log), StringComparer.Ordinal)))
                ownership.LogHashes[Path.GetRelativePath(report, log)] = Receipt.Hash(log);
            if (ownership.PrimaryFailure == null && ownership.CleanupFailures.Count == 0 &&
                databaseRemoved && processesStopped && allObserved)
            {
                var byId = checks.ToDictionary(x => x.Id, StringComparer.Ordinal);
                foreach (var obligation in TransactionContract.Planned.Where(x => x.Selection == TransactionSelection.Locks))
                {
                    var ids = formalMap[obligation.Case + "/" + obligation.Id];
                    var observed = ids.Select(id => byId[id]).ToArray();
                    ownership.Check(obligation.Case, obligation.Id, observed.All(x => x.Passed),
                        obligation.Expected, new { observations = observed });
                }
            }
            else if (ownership.PrimaryFailure == null)
                ownership.PrimaryFailure = Receipt.Failure.From(new InvalidOperationException(
                    "Required lock observations, process or database cleanup incomplete."));
        }
        catch (Exception ex)
        {
            if (ownership.PrimaryFailure == null) ownership.PrimaryFailure = Receipt.Failure.From(ex);
            else ownership.CleanupFailures.Add(Receipt.Failure.From(ex));
        }
        ownership.Complete();
        ownership.Save();
        Console.WriteLine(ownership.Status);
        return ownership.Status == "FOCUSED_PASS" ? 0 : 1;
    }
}
