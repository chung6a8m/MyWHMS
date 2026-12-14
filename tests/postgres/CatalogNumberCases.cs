using System.Data;
using System.Globalization;
using System.Runtime.ExceptionServices;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.MasterData.Endpoints;
using Npgsql;
using Serenity.Data;
using Serenity.Services;

namespace PostgresFixture;

internal static class CatalogNumberCases
{
    private const string OwnershipError = "This operation requires the active transaction of a business unit of work.";
    private const string IsolationError = "PostgreSQL catalog configuration requires ReadCommitted isolation.";
    // Independent literals: no allocator output or candidate seed inspection
    // generates the required namespace/prefix contract.
    internal static readonly IReadOnlyDictionary<string, string> NamespacePrefixes = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["Product"] = "PRD", ["Customer"] = "CST", ["Vendor"] = "VND", ["CustomerContact"] = "CC", ["VendorContact"] = "VC"
    };
    private static readonly string[] Bindings = ["native", "bound"];
    private static readonly string[] Completions = ["commit", "dispose"];
    private static readonly string[] LifecycleChecks = ["completed-owner", "successor-commit", "successor-rollback", "completion-callback"];

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var fixture = await CatalogFixture.Create(services, database, receipt, "number", token);
        var suite = new Suite(fixture);
        await suite.Initialize();
        await suite.Namespaces();
        await suite.CommitAndRollback();
        await suite.DownstreamFailure();
        await suite.Unavailable();
        await suite.Isolation();
        await suite.ActiveOwner();
        await suite.OwnerLifetimes();
        await suite.CallerCompletion();
        await suite.Concurrent();
    }

    internal sealed record Entry(string? Number, CatalogFixture.NativeError? Error, CatalogFixture.Counter[] Before,
        CatalogFixture.Counter[]? Pending, CatalogFixture.Counter[] After, string? CachedIsolation, string? ServerIsolation,
        bool CallerPending, int Commits, int Rollbacks, bool RolledBack);

    internal static Task<Entry> ObserveEntry(CatalogFixture fixture)
    {
        var before = CatalogFixture.ReadCounters(fixture.Observer);
        string? number = null, cached = null, server = null;
        CatalogFixture.NativeError? error = null;
        CatalogFixture.Counter[]? pending = null;
        var commits = 0;
        var rollbacks = 0;
        var callerPending = false;
        using (var connection = fixture.Connection())
        using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
        {
            work.OnCommit += () => commits++;
            work.OnRollback += () => rollbacks++;
            cached = connection.GetCurrentActualTransaction()?.IsolationLevel.ToString();
            server = (string?)CatalogFixture.Scalar(connection, "SHOW transaction_isolation");
            try
            {
                number = DocumentNumberAllocator.Next(work, "Product", fixture.Context.Localizer);
                pending = CatalogFixture.ReadCounters(connection);
                callerPending = commits == 0 && rollbacks == 0 && connection.GetCurrentActualTransaction()?.Connection != null;
            }
            catch (Exception failure) when (failure is not OperationCanceledException) { error = CatalogFixture.Error(failure); }
            // A provider syntax error aborts this transaction. Its original
            // exception is retained; no query is attempted before rollback.
        }
        var after = CatalogFixture.ReadCounters(fixture.Observer);
        return Task.FromResult(new Entry(number, error, before, pending, after, cached, server, callerPending, commits, rollbacks,
            before.SequenceEqual(after) && commits == 0 && rollbacks == 1));
    }

    private sealed record Allocation(string Key, string Expected, string Actual, CatalogFixture.Counter[] Before,
        CatalogFixture.Counter[] Pending, CatalogFixture.Counter[] External, CatalogFixture.Counter[] After,
        bool Active, int Commits, int Rollbacks, bool Passed);
    private sealed record Successor(string Completion, string Expected, string Actual, CatalogFixture.NativeError? StaleError,
        CatalogFixture.Counter[] Before, CatalogFixture.Counter[] AfterRejection, CatalogFixture.Counter[] Pending,
        CatalogFixture.Counter[] External, CatalogFixture.Counter[] Durable, bool SameConnection, bool TransactionObjectReused,
        bool Active, bool CallerPending, int Commits, int Rollbacks, bool Passed);
    private sealed record Worker(int Index, int Backend, string Number, int PendingLastValue, bool CallerPending, bool Active, int Commits, int Rollbacks);

    private sealed class Suite(CatalogFixture fixture)
    {
        private int baseUnit;
        private int group;
        private int nextProduct;

        public async Task Initialize()
        {
            baseUnit = await fixture.InsertId("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Catalog number base') RETURNING \"Id\"");
            group = await fixture.InsertId("INSERT INTO dbo.\"ProductGroup\" (\"Name\") VALUES ('Catalog number group') RETURNING \"Id\"");
            fixture.Receipt.Facts["catalogNumberContract"] = new
            {
                namespaces = NamespacePrefixes, finalInteger = 2147483647, finalProductNumber = "PRD-2147483647",
                concurrentCommittedTransactions = 12, bindings = Bindings, completions = Completions, lifecycleChecks = LifecycleChecks,
                isolation = new[] { "ReadCommitted", "RepeatableRead/requested", "RepeatableRead/server-changed", "Serializable/requested", "Serializable/server-changed" },
                downstreamFailure = "Actual ProductSaveHandler allocates before rejecting nonzero seventh decimal digit in UnitPriceText"
            };
            fixture.Receipt.Save();
        }

        private string Next(IUnitOfWork owner, string key = "Product") => DocumentNumberAllocator.Next(owner, key, fixture.Context.Localizer);
        private ProductRow Product(string label, string price = "2.500000") => new()
        {
            Name = "Catalog number " + label + " " + (++nextProduct).ToString(CultureInfo.InvariantCulture),
            BaseUnitMeasureId = baseUnit, ProductGroupId = group, UnitPriceText = price
        };
        private static int Last(CatalogFixture.Counter[] counters, string key = "Product") => counters.Single(x => x.Key == key).LastValue;
        private static string Expected(CatalogFixture.Counter[] counters, string key = "Product", int step = 1) =>
            NamespacePrefixes[key] + "-" + (Last(counters, key) + step).ToString("D6", CultureInfo.InvariantCulture);
        private static bool Active(IDbConnection connection, IDbTransaction? transaction) =>
            transaction?.Connection != null && ReferenceEquals(transaction, connection.GetCurrentActualTransaction());
        private static bool Ownership(CatalogFixture.NativeError? error) => error != null && error.Type == typeof(InvalidOperationException).FullName &&
            error.Message == OwnershipError && error.SqlState == null;
        private CatalogFixture.NativeError? TryNext(IUnitOfWork owner, string key = "Product")
        {
            try { _ = Next(owner, key); return null; }
            catch (Exception failure) when (failure is not OperationCanceledException) { return CatalogFixture.Error(failure); }
        }

        public Task Namespaces()
        {
            foreach (var pair in NamespacePrefixes)
            {
                var before = CatalogFixture.ReadCounters(fixture.Observer);
                var expected = Expected(before, pair.Key);
                string actual;
                CatalogFixture.Counter[] pending, external;
                var commits = 0;
                var rollbacks = 0;
                bool active;
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    work.OnCommit += () => commits++;
                    work.OnRollback += () => rollbacks++;
                    var transaction = connection.GetCurrentActualTransaction();
                    actual = Next(work, pair.Key);
                    pending = CatalogFixture.ReadCounters(connection);
                    external = CatalogFixture.ReadCounters(fixture.Observer);
                    active = Active(connection, transaction) && commits == 0 && rollbacks == 0;
                }
                var after = CatalogFixture.ReadCounters(fixture.Observer);
                var passed = before.Length == 5 && before.Single(x => x.Key == pair.Key).Prefix == pair.Value && expected == actual &&
                    CatalogFixture.CounterChange(before, pending, pair.Key, 1) && before.SequenceEqual(external) && before.SequenceEqual(after) &&
                    active && commits == 0 && rollbacks == 1;
                Check("namespace/" + pair.Key, passed,
                    new { key = pair.Key, prefix = pair.Value, expected, otherNamespacesUnchanged = true, typedIntegerReads = true },
                    new Allocation(pair.Key, expected, actual, before, pending, external, after, active, commits, rollbacks, passed));
            }
            return Task.CompletedTask;
        }

        public Task CommitAndRollback()
        {
            foreach (var commit in new[] { true, false })
            {
                var before = CatalogFixture.ReadCounters(fixture.Observer);
                var expected = Expected(before);
                string actual, second;
                CatalogFixture.Counter[] pending, external;
                var commits = 0;
                var rollbacks = 0;
                bool active;
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    work.OnCommit += () => commits++;
                    work.OnRollback += () => rollbacks++;
                    var transaction = connection.GetCurrentActualTransaction();
                    actual = Next(work);
                    second = Next(work);
                    pending = CatalogFixture.ReadCounters(connection);
                    external = CatalogFixture.ReadCounters(fixture.Observer);
                    active = Active(connection, transaction) && commits == 0 && rollbacks == 0;
                    if (commit) work.Commit();
                }
                var after = CatalogFixture.ReadCounters(fixture.Observer);
                string retry;
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted)) retry = Next(work);
                var final = CatalogFixture.ReadCounters(fixture.Observer);
                var correctAfter = commit ? CatalogFixture.CounterChange(before, after, "Product", 2) : before.SequenceEqual(after);
                Check(commit ? "commit" : "rollback", actual == expected && second == Expected(before, step: 2) &&
                    CatalogFixture.CounterChange(before, pending, "Product", 2) && before.SequenceEqual(external) && correctAfter &&
                    retry == Expected(after) && after.SequenceEqual(final) && active && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1),
                    "Two allocations live in the same caller transaction; commit persists exactly two, rollback reuses the first business number, and a retry does not commit itself",
                    new { commit, expected, actual, second, before, pending, external, after, retry, final, active, commits, rollbacks });
            }
            return Task.CompletedTask;
        }

        public async Task DownstreamFailure()
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            var productsBefore = await fixture.Snapshot("Product");
            var row = Product("invalid price after allocation", "1.0000001");
            CatalogFixture.NativeError? error;
            CatalogFixture.Counter[] pending, external;
            bool usable, active, absentPending;
            var commits = 0;
            var rollbacks = 0;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                work.OnCommit += () => commits++;
                work.OnRollback += () => rollbacks++;
                var transaction = connection.GetCurrentActualTransaction();
                error = await CatalogFixture.ErrorOf(async () =>
                {
                    await new ProductSaveHandler(fixture.Context).CreateAsync(work, new SaveRequest<ProductRow> { Entity = row }, fixture.Token);
                });
                // This is a managed native parser rejection, so the actual
                // allocated counter and still-usable caller can be inspected.
                pending = CatalogFixture.ReadCounters(connection);
                external = CatalogFixture.ReadCounters(fixture.Observer);
                usable = CatalogFixture.Scalar(connection, "SELECT 1") is int one && one == 1;
                absentPending = Convert.ToInt64(CatalogFixture.Scalar(connection, "SELECT count(*) FROM dbo.\"Product\" WHERE \"Name\"=@name", ("name", row.Name)), CultureInfo.InvariantCulture) == 0;
                active = Active(connection, transaction) && commits == 0 && rollbacks == 0;
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            var productsAfter = await fixture.Snapshot("Product");
            string retried;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted)) retried = Next(work);
            Check("downstream-save-failure", error?.Code == "InvalidDecimal" && error.Arguments == "UnitPriceText" && error.SqlState == null &&
                CatalogFixture.CounterChange(before, pending, "Product", 1) && before.SequenceEqual(external) && before.SequenceEqual(after) &&
                productsBefore == productsAfter && retried == Expected(before) && usable && absentPending && active && commits == 0 && rollbacks == 1,
                "Actual ProductSaveHandler reached and advanced allocation before InvalidDecimal; the caller remained active, rollback restored entity/counter state, and retry reused the business number",
                new { input = new { row.Name, row.BaseUnitMeasureId, row.ProductGroupId, row.UnitPriceText }, error, before, pending, external, after,
                    productsBefore, productsAfter, retried, usable, absentPending, active, commits, rollbacks });
        }

        public Task Unavailable()
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            CatalogFixture.NativeError? missing;
            CatalogFixture.Counter[] missingPending;
            string following;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                missing = TryNext(work, "CatalogMissing");
                missingPending = CatalogFixture.ReadCounters(connection);
                following = Next(work);
            }
            var afterMissing = CatalogFixture.ReadCounters(fixture.Observer);
            Check("missing-namespace", before.All(x => x.Key != "CatalogMissing") && missing?.Code == "NumberSequenceUnavailable" && missing.SqlState == null &&
                before.SequenceEqual(missingPending) && before.SequenceEqual(afterMissing) && following == Expected(before),
                "A genuinely absent namespace returns the native unavailable error, writes nothing and leaves the caller usable", new { missing, before, missingPending, afterMissing, following });

            CatalogFixture.NativeError? exhausted;
            string last;
            CatalogFixture.Counter[] atMaximum, afterRejected;
            bool active;
            var commits = 0;
            var rollbacks = 0;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                work.OnCommit += () => commits++;
                work.OnRollback += () => rollbacks++;
                var transaction = connection.GetCurrentActualTransaction();
                CatalogFixture.Scalar(connection, "UPDATE dbo.\"NumberSequence\" SET \"LastValue\"=2147483646 WHERE \"SequenceKey\"='Product' RETURNING \"LastValue\"");
                last = Next(work);
                atMaximum = CatalogFixture.ReadCounters(connection);
                exhausted = TryNext(work);
                afterRejected = CatalogFixture.ReadCounters(connection);
                active = Active(connection, transaction) && commits == 0 && rollbacks == 0;
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            Check("exhausted-namespace", last == "PRD-2147483647" && Last(atMaximum) == 2147483647 &&
                before.Select(x => x.Key == "Product" ? x with { LastValue = 2147483647 } : x).SequenceEqual(atMaximum) &&
                atMaximum.Single(x => x.Key == "Product").LastValue.GetType() == typeof(int) && exhausted?.Code == "NumberSequenceUnavailable" &&
                exhausted.SqlState == null && atMaximum.SequenceEqual(afterRejected) && before.SequenceEqual(after) && active && commits == 0 && rollbacks == 1,
                new { lastValue = 2147483647, number = "PRD-2147483647", noWrapOrTruncation = true, nextError = "NumberSequenceUnavailable", setupRolledBack = true },
                new { last, atMaximum, exhausted, afterRejected, before, after, active, commits, rollbacks });
            return Task.CompletedTask;
        }

        public async Task Isolation()
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            string? cached, actual;
            string number;
            CatalogFixture.Counter[] pending, external;
            bool active;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var transaction = connection.GetCurrentActualTransaction();
                cached = transaction?.IsolationLevel.ToString();
                actual = (string?)CatalogFixture.Scalar(connection, "SHOW transaction_isolation");
                number = Next(work);
                pending = CatalogFixture.ReadCounters(connection);
                external = CatalogFixture.ReadCounters(fixture.Observer);
                active = Active(connection, transaction);
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            Check("read-committed", cached == "ReadCommitted" && actual == "read committed" && number == Expected(before) && active &&
                CatalogFixture.CounterChange(before, pending, "Product", 1) && before.SequenceEqual(external) && before.SequenceEqual(after),
                "Both actual Npgsql transaction property and server isolation are ReadCommitted before mutation; allocation remains caller-owned",
                new { cached, actual, number, before, pending, external, after, active });

            foreach (var level in new[] { IsolationLevel.RepeatableRead, IsolationLevel.Serializable })
            {
                List<object> observations = [];
                var passed = true;
                foreach (var serverChanged in new[] { false, true })
                {
                    var baseline = CatalogFixture.ReadCounters(fixture.Observer);
                    CatalogFixture.NativeError? error;
                    CatalogFixture.Counter[] unchangedPending;
                    bool usable, stillActive, callerPending;
                    string? cachedLevel, serverLevel;
                    long writeLocks;
                    var commits = 0;
                    var rollbacks = 0;
                    int backend;
                    using (var connection = fixture.Connection())
                    using (var work = BusinessUnitOfWork.Begin(connection, serverChanged ? IsolationLevel.ReadCommitted : level))
                    {
                        work.OnCommit += () => commits++;
                        work.OnRollback += () => rollbacks++;
                        var transaction = connection.GetCurrentActualTransaction();
                        backend = ((NpgsqlConnection)transaction!.Connection!).ProcessID;
                        // SET is deliberately the first server command. A prior
                        // SELECT would prevent changing isolation in PostgreSQL.
                        if (serverChanged)
                            CatalogFixture.Scalar(connection, level == IsolationLevel.RepeatableRead
                                ? "SET TRANSACTION ISOLATION LEVEL REPEATABLE READ" : "SET TRANSACTION ISOLATION LEVEL SERIALIZABLE");
                        cachedLevel = transaction.IsolationLevel.ToString();
                        serverLevel = (string?)CatalogFixture.Scalar(connection, "SHOW transaction_isolation");
                        error = TryNext(work);
                        writeLocks = (long)(await fixture.Row("""
                            SELECT count(*) FROM pg_locks WHERE pid=@pid AND relation='dbo."NumberSequence"'::regclass
                            AND mode IN ('RowExclusiveLock','ShareRowExclusiveLock','ExclusiveLock','AccessExclusiveLock')
                            """, CatalogFixture.P("pid", backend)))[0]!;
                        usable = CatalogFixture.Scalar(connection, "SELECT 1") is int one && one == 1;
                        unchangedPending = CatalogFixture.ReadCounters(connection);
                        stillActive = Active(connection, transaction);
                        callerPending = commits == 0 && rollbacks == 0;
                    }
                    var durable = CatalogFixture.ReadCounters(fixture.Observer);
                    var expectedServer = level == IsolationLevel.RepeatableRead ? "repeatable read" : "serializable";
                    var correct = cachedLevel == (serverChanged ? "ReadCommitted" : level.ToString()) && serverLevel == expectedServer &&
                        error != null && error.Type == typeof(NotSupportedException).FullName && error.Message == IsolationError && error.SqlState == null &&
                        writeLocks == 0 && usable && stillActive && callerPending && baseline.SequenceEqual(unchangedPending) && baseline.SequenceEqual(durable) && commits == 0 && rollbacks == 1;
                    passed &= correct;
                    observations.Add(new { mode = serverChanged ? "server-changed" : "requested", level = level.ToString(), cachedLevel, serverLevel, backend,
                        error, writeLocks, usable, stillActive, callerPending, baseline, unchangedPending, durable, commits, rollbacks, correct });
                }
                Check(level == IsolationLevel.RepeatableRead ? "repeatable-read-rejected" : "serializable-rejected", passed && observations.Count == 2,
                    "Requested unsupported isolation and server-only changes behind a cached ReadCommitted property reject before a counter write lock or mutation; caller remains usable and owns rollback", observations);
            }
        }

        public Task ActiveOwner()
        {
            List<object> observations = [];
            var passed = true;
            foreach (var transactionless in new[] { false, true })
            {
                var before = CatalogFixture.ReadCounters(fixture.Observer);
                CatalogFixture.NativeError? error;
                CatalogFixture.Counter[] afterRejection;
                string successor;
                using (var connection = fixture.Connection())
                {
                    connection.EnsureOpen();
                    using var native = transactionless ? null : new UnitOfWork(connection, IsolationLevel.ReadCommitted);
                    IUnitOfWork invalid = (IUnitOfWork?)native ?? new NoTransaction(connection);
                    error = TryNext(invalid);
                    afterRejection = CatalogFixture.ReadCounters(connection);
                    native?.Dispose();
                    using var next = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    successor = Next(next);
                }
                var after = CatalogFixture.ReadCounters(fixture.Observer);
                var correct = Ownership(error) && before.SequenceEqual(afterRejection) && before.SequenceEqual(after) && successor == Expected(before);
                passed &= correct;
                observations.Add(new { kind = transactionless ? "transactionless" : "unbound-native", error, before, afterRejection, after, successor, correct });
            }
            Check("active-owner", passed && observations.Count == 2,
                "Real live native unbound and transactionless owners reject before mutation; a proper same-connection business successor remains usable", observations);
            return Task.CompletedTask;
        }

        public async Task OwnerLifetimes()
        {
            foreach (var binding in Bindings)
                foreach (var completion in Completions)
                    await Lifecycle(binding, completion == "commit");
        }

        private async Task Lifecycle(string binding, bool commit)
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            var prefix = binding + "/" + (commit ? "commit" : "dispose") + "/";
            var product = Product(prefix);
            var commits = 0;
            var rollbacks = 0;
            bool bound = false, callerPending = false, callbackRan = false, completedTransactionAbsent = false, entityExternallyAbsent = false;
            int? id = null;
            string? pendingNumber = null, pendingPrice = null;
            CatalogFixture.Counter[]? pending = null, external = null, callbackBefore = null, callbackAfterRejection = null;
            CatalogFixture.NativeError? completedError = null, afterCompletionError = null;
            Successor? committedSuccessor = null, rolledBackSuccessor = null;
            IUnitOfWork? supplied = null;
            IDbTransaction? predecessorTransaction = null;
            var failure = commit ? null : new InvalidOperationException("Catalog fixture requests actual native caller rollback after ProductCreate.");
            ActionExecutedContext? executed = null;

            void CompletionCallback()
            {
                callbackRan = true;
                var owner = supplied ?? throw new InvalidOperationException("Native owner was not supplied.");
                completedTransactionAbsent = owner.Connection.GetCurrentActualTransaction() == null;
                callbackBefore = CatalogFixture.ReadCounters(owner.Connection);
                completedError = TryNext(owner);
                callbackAfterRejection = CatalogFixture.ReadCounters(owner.Connection);
                committedSuccessor = RunSuccessor(owner, predecessorTransaction, commit: true);
                rolledBackSuccessor = RunSuccessor(owner, predecessorTransaction, commit: false);
            }
            async Task<SaveResponse> Execute(IUnitOfWork owner, Func<IUnitOfWork, Task<SaveResponse>> action)
            {
                supplied = owner;
                bound = owner is BusinessUnitOfWork;
                predecessorTransaction = owner.Connection.GetCurrentActualTransaction();
                owner.OnCommit += () => commits++;
                owner.OnRollback += () => rollbacks++;
                if (commit) owner.OnCommit += CompletionCallback; else owner.OnRollback += CompletionCallback;
                var result = await action(owner);
                id = Convert.ToInt32(result.EntityId, CultureInfo.InvariantCulture);
                pending = CatalogFixture.ReadCounters(owner.Connection);
                external = CatalogFixture.ReadCounters(fixture.Observer);
                pendingNumber = (string?)CatalogFixture.Scalar(owner.Connection, "SELECT \"Number\" FROM dbo.\"Product\" WHERE \"Id\"=@id", ("id", id));
                pendingPrice = (string?)CatalogFixture.Scalar(owner.Connection, "SELECT CAST(\"UnitPrice\" AS text) FROM dbo.\"Product\" WHERE \"Id\"=@id", ("id", id));
                entityExternallyAbsent = !await fixture.Exists("Product", id.Value);
                callerPending = commits == 0 && rollbacks == 0 && Active(owner.Connection, predecessorTransaction);
                return result;
            }

            if (binding == "bound")
            {
                using var connection = fixture.Connection();
                using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                await Execute(owner, uow => new ProductSaveHandler(fixture.Context).CreateAsync(uow, new SaveRequest<ProductRow> { Entity = product }, fixture.Token));
                if (commit) owner.Commit(); else owner.Dispose();
                afterCompletionError = TryNext(owner);
            }
            else
            {
                using var requestScope = fixture.Services.CreateScope();
                var descriptor = fixture.Services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                    .OfType<ControllerActionDescriptor>().Single(x => x.ControllerTypeInfo.AsType() == typeof(ProductEndpoint) && x.ActionName == "Create");
                var http = new DefaultHttpContext { RequestServices = requestScope.ServiceProvider, User = fixture.Actor };
                var action = new ActionContext(http, new RouteData(), descriptor);
                await using var endpoint = new ProductEndpoint { ControllerContext = new ControllerContext(action) };
                var executing = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), endpoint);
                await endpoint.OnActionExecutionAsync(executing, async () =>
                {
                    var native = (IUnitOfWork)executing.ActionArguments["uow"]!;
                    var response = await Execute(native, uow => endpoint.Create(uow, new SaveRequest<ProductRow> { Entity = product }, new ProductSaveHandler(fixture.Context), fixture.Token));
                    executed = new ActionExecutedContext(action, [], endpoint) { Result = new ObjectResult(response), Exception = failure };
                    return executed;
                });
                afterCompletionError = TryNext(supplied ?? throw new InvalidOperationException("Native endpoint did not bind its business owner."));
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            var exists = id.HasValue && await fixture.Exists("Product", id.Value);
            var durableEntity = exists ? await fixture.Stored("Product", id!.Value, ["Number", "Name", "UnitPriceText"]) : null;
            var expectedCallback = before.Select(x => x.Key == "Product" && commit ? x with { LastValue = x.LastValue + 1 } : x).ToArray();
            var ownerCorrect = bound && callerPending && entityExternallyAbsent && pendingNumber == Expected(before) && pendingPrice == "2.500000" && pending != null && external != null &&
                CatalogFixture.CounterChange(before, pending, "Product", 1) && before.SequenceEqual(external) &&
                callbackBefore != null && callbackBefore.SequenceEqual(expectedCallback) && callbackAfterRejection != null && callbackBefore.SequenceEqual(callbackAfterRejection) &&
                Ownership(completedError) && Ownership(afterCompletionError) && exists == commit &&
                (!commit || durableEntity != null && CatalogFixture.MatchesSubset(durableEntity,
                    CatalogFixture.E(("Number", Expected(before)), ("Name", product.Name), ("UnitPriceText", "2.500000")))) &&
                commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1) &&
                (binding == "bound" || ReferenceEquals(executed?.Exception, failure));
            var common = new { binding, completion = commit ? "commit" : "dispose", id, before, pending, external, callbackBefore, callbackAfterRejection,
                completedError, afterCompletionError, after, exists, pendingNumber, pendingPrice, entityExternallyAbsent, durableEntity, bound, callerPending, commits, rollbacks };
            Check(prefix + "completed-owner", ownerCorrect,
                "Actual native or explicitly bound completion invalidates the predecessor before callback/successor access; its original entity and counter commit or roll back together", common);
            Check(prefix + "successor-commit", ownerCorrect && committedSuccessor is { Passed: true },
                "A same-connection successor survives stale predecessor rejection and commits exactly its own allocation", new { common, committedSuccessor });
            Check(prefix + "successor-rollback", ownerCorrect && rolledBackSuccessor is { Passed: true } &&
                committedSuccessor != null && committedSuccessor.Durable.SequenceEqual(after),
                "A second same-connection successor survives stale predecessor rejection and rolls back only its own allocation", new { common, rolledBackSuccessor });
            Check(prefix + "completion-callback", ownerCorrect && callbackRan && completedTransactionAbsent &&
                committedSuccessor is { Passed: true, SameConnection: true } && rolledBackSuccessor is { Passed: true, SameConnection: true } &&
                CatalogFixture.CounterChange(before, after, "Product", (commit ? 1 : 0) + 1),
                "The real completion event marks the old owner before consumer callbacks; both successor outcomes work on the same connection even when Npgsql reuses the transaction object",
                new { common, callbackRan, completedTransactionAbsent, committedSuccessor, rolledBackSuccessor,
                    nativeFilter = binding == "native" ? "ProductEndpoint.OnActionExecutionAsync/Create" : null });
        }

        private Successor RunSuccessor(IUnitOfWork predecessor, IDbTransaction? predecessorTransaction, bool commit)
        {
            var connection = predecessor.Connection;
            var before = CatalogFixture.ReadCounters(connection);
            var expected = Expected(before);
            var commits = 0;
            var rollbacks = 0;
            CatalogFixture.NativeError? stale;
            CatalogFixture.Counter[] rejected, pending, external;
            string number;
            bool active, callerPending, sameConnection, reused;
            using (var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                successor.OnCommit += () => commits++;
                successor.OnRollback += () => rollbacks++;
                var transaction = connection.GetCurrentActualTransaction();
                sameConnection = ReferenceEquals(successor.Connection, predecessor.Connection);
                reused = ReferenceEquals(predecessorTransaction, transaction);
                stale = TryNext(predecessor);
                rejected = CatalogFixture.ReadCounters(connection);
                number = Next(successor);
                pending = CatalogFixture.ReadCounters(connection);
                external = CatalogFixture.ReadCounters(fixture.Observer);
                active = Active(connection, transaction);
                callerPending = commits == 0 && rollbacks == 0;
                if (commit) successor.Commit();
            }
            var durable = CatalogFixture.ReadCounters(fixture.Observer);
            var passed = Ownership(stale) && before.SequenceEqual(rejected) && number == expected &&
                CatalogFixture.CounterChange(before, pending, "Product", 1) && before.SequenceEqual(external) &&
                (commit ? CatalogFixture.CounterChange(before, durable, "Product", 1) : before.SequenceEqual(durable)) &&
                sameConnection && active && callerPending && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1);
            return new(commit ? "commit" : "rollback", expected, number, stale, before, rejected, pending, external, durable,
                sameConnection, reused, active, callerPending, commits, rollbacks, passed);
        }

        public Task CallerCompletion()
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            string first, second;
            CatalogFixture.Counter[] pending, external;
            bool usable, callerPending;
            var commits = 0;
            var rollbacks = 0;
            using (var connection = fixture.Connection())
            using (var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                owner.OnCommit += () => commits++;
                owner.OnRollback += () => rollbacks++;
                var transaction = connection.GetCurrentActualTransaction();
                first = Next(owner);
                usable = CatalogFixture.Scalar(connection, "SELECT 1") is int one && one == 1;
                second = Next(owner);
                pending = CatalogFixture.ReadCounters(connection);
                external = CatalogFixture.ReadCounters(fixture.Observer);
                callerPending = commits == 0 && rollbacks == 0 && Active(connection, transaction);
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            Check("caller-owns-completion", first == Expected(before) && second == Expected(before, step: 2) &&
                CatalogFixture.CounterChange(before, pending, "Product", 2) && before.SequenceEqual(external) && before.SequenceEqual(after) &&
                usable && callerPending && commits == 0 && rollbacks == 1,
                "Allocator never commits, rolls back or replaces the caller transaction; two real allocations remain externally invisible and disappear on caller disposal",
                new { before, first, second, pending, external, after, usable, callerPending, commits, rollbacks });
            return Task.CompletedTask;
        }

        public async Task Concurrent()
        {
            var before = CatalogFixture.ReadCounters(fixture.Observer);
            var release = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            var started = Enumerable.Range(0, 12).Select(_ => new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously)).ToArray();
            var workers = new List<Task<Worker>>();
            using var holderConnection = fixture.Connection();
            using var holder = BusinessUnitOfWork.Begin(holderConnection, IsolationLevel.ReadCommitted);
            var holderPid = ((NpgsqlConnection)holderConnection.GetCurrentActualTransaction()!.Connection!).ProcessID;
            var heldNumber = Next(holder);
            var observerPid = fixture.Observer.ProcessID;
            int[] backends = [];
            bool blocked = false;
            Worker[] results = [];
            Exception? primary = null;
            try
            {
                for (var i = 0; i < 12; i++)
                {
                    var index = i;
                    // The allocator is synchronous. Dedicated bounded workers
                    // avoid thread-pool starvation while PostgreSQL blocks them.
                    workers.Add(Task.Factory.StartNew(() =>
                    {
                        try
                        {
                            using var connection = fixture.Connection();
                            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                            var transaction = connection.GetCurrentActualTransaction();
                            var pid = ((NpgsqlConnection)transaction!.Connection!).ProcessID;
                            started[index].TrySetResult(pid);
                            release.Task.GetAwaiter().GetResult();
                            fixture.Token.ThrowIfCancellationRequested();
                            var commits = 0;
                            var rollbacks = 0;
                            work.OnCommit += () => commits++;
                            work.OnRollback += () => rollbacks++;
                            var number = Next(work);
                            var pending = Last(CatalogFixture.ReadCounters(connection));
                            var active = Active(connection, transaction);
                            var callerPending = commits == 0 && rollbacks == 0;
                            work.Commit();
                            return new Worker(index, pid, number, pending, callerPending, active, commits, rollbacks);
                        }
                        catch (Exception error) { started[index].TrySetException(error); throw; }
                    }, CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default));
                }
                backends = await Task.WhenAll(started.Select(x => x.Task)).WaitAsync(TimeSpan.FromSeconds(20), fixture.Token);
                release.TrySetResult();
                var until = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(10);
                while (DateTimeOffset.UtcNow < until)
                {
                    blocked = (bool)(await fixture.Row("SELECT EXISTS(SELECT 1 FROM pg_stat_activity WHERE pid=ANY(@pids) AND @holder=ANY(pg_blocking_pids(pid)))",
                        CatalogFixture.P("pids", backends), CatalogFixture.P("holder", holderPid)))[0]!;
                    if (blocked || workers.Any(x => x.IsCompleted)) break;
                    await Task.Delay(25, fixture.Token);
                }
            }
            catch (Exception error) { primary = error; }
            finally
            {
                // Even an assertion/setup/cancellation failure releases all
                // waiters, rolls back the original holder, and joins workers.
                release.TrySetResult();
                try { holder.Dispose(); }
                catch (Exception error)
                {
                    if (primary == null) primary = error; else fixture.Receipt.CleanupFailures.Add(Receipt.Failure.From(error));
                }
                try { results = await Task.WhenAll(workers).WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None); }
                catch (Exception error)
                {
                    if (primary == null) primary = error; else fixture.Receipt.CleanupFailures.Add(Receipt.Failure.From(error));
                }
            }
            if (primary != null)
            {
                fixture.Receipt.Facts["catalogNumberConcurrencyFailure"] = new { before, heldNumber, observerPid, holderPid, backends, blocked,
                    workers = workers.Select((work, index) => new { index, status = work.Status.ToString(), error = work.Exception == null ? null : Receipt.Failure.From(work.Exception) }),
                    primary = Receipt.Failure.From(primary) };
                fixture.Receipt.Save();
                ExceptionDispatchInfo.Capture(primary).Throw();
            }
            var after = CatalogFixture.ReadCounters(fixture.Observer);
            var expected = Enumerable.Range(1, 12).Select(step => Expected(before, step: step)).Order(StringComparer.Ordinal).ToArray();
            var actual = results.Select(x => x.Number).Order(StringComparer.Ordinal).ToArray();
            Check("concurrent-unique", results.Length == 12 && backends.Distinct().Count() == 12 &&
                !backends.Contains(holderPid) && !backends.Contains(observerPid) && holderPid != observerPid && blocked &&
                actual.SequenceEqual(expected) && actual.Distinct(StringComparer.Ordinal).Count() == 12 && actual.Contains(heldNumber, StringComparer.Ordinal) &&
                results.All(x => x.CallerPending && x.Active && x.Commits == 1 && x.Rollbacks == 0 && x.Number == "PRD-" + x.PendingLastValue.ToString("D6", CultureInfo.InvariantCulture)) &&
                CatalogFixture.CounterChange(before, after, "Product", 12) && workers.All(x => x.IsCompletedSuccessfully),
                "Twelve distinct real caller transactions allocate exact consecutive unique values after holder rollback, commit once each, and are all released/joined; actual server blocking is observed for at least one worker",
                new { before, heldNumber, observerPid, holderPid, backends, blocked, expected, actual, results, after, allWorkersJoined = workers.All(x => x.IsCompleted) });
        }

        private void Check(string id, bool passed, object expected, object actual) => fixture.Check("PG02-04", id, passed, expected, actual);
    }

    private sealed class NoTransaction(IDbConnection connection) : IUnitOfWork
    {
        public IDbConnection Connection => connection;
        public event Action OnCommit { add { } remove { } }
        public event Action OnRollback { add { } remove { } }
    }
}
