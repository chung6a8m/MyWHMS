using System.Data;
using System.Globalization;
using System.Reflection;
using System.Runtime.ExceptionServices;
using System.Security.Claims;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWHMS.AppServices;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.MasterData.Endpoints;
using MyWHMS.Settings;
using MyWHMS.Settings.Endpoints;
using Npgsql;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Services;

namespace PostgresFixture;

// Uom53 exercises the actual application on one owned current-stage database.
// Explicit fixture permissions do not claim HTTP/capability authorization.
// Probe snapshots live outside dbo/public; rejected stage probes never contain
// inventory history or stand in for the SQL Server history-freeze obligations.
internal static class CatalogUnitCases
{
    private const string OwnershipError = "This operation requires the active transaction of a business unit of work.";
    private const string IsolationError = "PostgreSQL catalog configuration requires ReadCommitted isolation.";
    private const decimal MaximumQuantity = 9999999999999.999999m;
    private static readonly string[] Entries = ["capture", "conversion-create", "conversion-factor", "conversion-delete",
        "product-base", "product-physical", "company-currency", "company-timezone"];
    private static readonly string[] RaceKinds = ["base-before-conversion", "conversion-before-base", "capture-before-factor-edit",
        "factor-edit-before-capture", "capture-before-delete", "delete-before-capture"];
    private static readonly string[] MeaningFields = ["BaseUnitMeasureId", "Physical", "BaseCurrency", "BusinessTimeZone"];
    private static readonly string[] Permissions = [MasterDataPermissionKeys.Read, MasterDataPermissionKeys.Manage,
        SettingsPermissionKeys.Read, SettingsPermissionKeys.Manage];

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        RowFieldsProvider.SetDefaultFrom(services);
        await using var observer = await database.Open(token);
        var suite = new Suite(services, database, receipt, observer, token);
        await suite.Initialize();
        await suite.PreviewNoLock();
        await suite.Arithmetic();
        await suite.CurrentValidation();
        await suite.AbsentConversion();
        await suite.Isolation();
        await suite.OwnerLifetimes();
        await suite.Races();
        await suite.ActiveHistory();
    }

    private sealed record Product(int Id, int? ConversionId);
    private sealed record ProductValue(int Id, string Number, string Name, string? Description, bool Physical,
        decimal UnitPrice, int BaseUnitMeasureId, int ProductGroupId);
    private sealed record ConversionValue(int Id, int ProductId, int UnitMeasureId, decimal Factor);
    private sealed record CompanyValue(string Name, string? Description, string BaseCurrency, short DisplayDecimals,
        string BusinessTimeZone, string? Street, string? City, string? Region, string? ZipCode, string? Country,
        string? PhoneNumber, string? FaxNumber, string? EmailAddress, string? Website);
    private sealed record CounterValue(int Id, string SequenceKey, string Prefix, int LastValue);
    private sealed record State(ProductValue Product, ConversionValue[] Conversions, CompanyValue Company, CounterValue[] Counters);
    private sealed record Error(string? Code, Receipt.Failure Failure);
    private sealed record Operation(Error? Error, ProductUnitSnapshot? Snapshot = null, int? CreatedId = null);
    private sealed record Observation(bool Passed, object Evidence);
    private sealed record Block(string Scenario, int Observer, int Holder, int Waiter, bool Observed);
    private sealed record Rival(Task<int> Started, Task<Operation> Completion);
    private sealed record StageShape(string Id, string Apply, string Restore);
    private sealed record HistoryAttempt(string Shape, string Field, bool Passed, object Evidence);

    private sealed class Suite(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        NpgsqlConnection observer, CancellationToken token)
    {
        private readonly ISqlConnections connections = services.GetRequiredService<ISqlConnections>();
        private readonly ITextLocalizer localizer = services.GetRequiredService<ITextLocalizer>();
        private readonly Guid hostIdentity = Guid.NewGuid();
        private readonly List<Block> raceBlocks = [];
        private readonly List<HistoryAttempt> historyObservations = [];
        private IRequestContext context = null!;
        private ClaimsPrincipal actor = null!;
        private MethodInfo productCapture = null!;
        private MethodInfo companyCapture = null!;
        private DateTimeOffset initializedUtc;
        private int observerPid;
        private int baseUnit;
        private int alternate;
        private int unrelated;
        private int group;
        private int nextProduct;

        public async Task Initialize()
        {
            observerPid = (int)(await Row("SELECT pg_backend_pid()"))[0]!;
            var user = (int)(await Row("""
                INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                SELECT 'pg_uom_fixture','Uom fixture','site','fixture','fixture',TIMESTAMP '2020-01-02',"UserId",1,'PG_UOM_FIXTURE'
                FROM dbo."Users" WHERE "Username"='admin' RETURNING "UserId"
                """))[0]!;
            actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, "pg_uom_fixture")], "PostgresUomFixture"));
            var permissions = new ExplicitPermissions();
            context = new DefaultRequestContext(services.GetRequiredService<IBehaviorProvider>(), services.GetRequiredService<ITwoLevelCache>(),
                localizer, permissions, new ActorAccessor(actor), services.GetService<IOptions<RequestHandlerSettings>>(),
                new DefaultServiceProviderAccessor(services));
            if (permissions.HasPermission(SpecialPermissionKeys.Deny))
                throw new InvalidOperationException("The explicit fixture permission context must deny the native Deny key.");
            baseUnit = (int)(await Row("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Uom Base') RETURNING \"Id\""))[0]!;
            alternate = (int)(await Row("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Uom Alternate') RETURNING \"Id\""))[0]!;
            unrelated = (int)(await Row("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Uom Unrelated') RETURNING \"Id\""))[0]!;
            group = (int)(await Row("INSERT INTO dbo.\"ProductGroup\" (\"Name\") VALUES ('Uom Group') RETURNING \"Id\""))[0]!;
            await Sql("INSERT INTO dbo.\"Tax\" (\"Name\",\"Description\",\"Percentage\") VALUES ('Uom leaf sentinel','Preserve through stage probes',7.125001)");
            await Sql("""
                CREATE SCHEMA whms_fixture;
                CREATE TABLE whms_fixture."CapturedUnit" (
                    "Scenario" text PRIMARY KEY, "ProductId" integer NOT NULL,
                    "InputQuantity" numeric(19,6) NOT NULL, "UnitMeasureId" integer NOT NULL,
                    "BaseUnitMeasureId" integer NOT NULL, "ConversionFactor" numeric(19,9) NOT NULL,
                    "BaseQuantity" numeric(19,6) NOT NULL);
                CREATE TABLE whms_fixture."CatalogVersion" AS
                    SELECT * FROM dbo."VersionInfo" WHERE "Version"=20261213020000;
                """);
            // Force the native row metadata and request context to exist before
            // any committed malformed-stage probe. No assertion IDs are seeded.
            _ = new ProductRow().GetFields();
            _ = new ProductUnitConversionRow().GetFields();
            _ = new CompanySettingsRow().GetFields();
            var inventory = typeof(ProductUnitSnapshots).Assembly.GetType("MyWHMS.Inventory.InventoryMasterData", throwOnError: true)!;
            productCapture = inventory.GetMethod("LockProduct", BindingFlags.Static | BindingFlags.NonPublic, null,
                [typeof(IDbConnection), typeof(int), typeof(bool)], null) ?? throw new MissingMethodException(inventory.FullName, "LockProduct");
            companyCapture = inventory.GetMethod("LockCompany", BindingFlags.Static | BindingFlags.NonPublic, null,
                [typeof(IDbConnection), typeof(bool)], null) ?? throw new MissingMethodException(inventory.FullName, "LockCompany");
            initializedUtc = DateTimeOffset.UtcNow;
            receipt.Facts["uomFixture"] = new
            {
                hostIdentity, initializedUtc, fixtureProcessId = Environment.ProcessId, observerPid, user,
                application = receipt.CurrentArtifact, behaviors = context.Behaviors.GetType().FullName,
                permissions = Permissions, denyKeyGranted = permissions.HasPermission(SpecialPermissionKeys.Deny),
                setup = "Direct SQL Product setup; actual existing Product/Company/conversion handlers and public Preview/Capture",
                probeSchema = "Explicitly owned whms_fixture; no business history rows",
                internalCapture = new { declaringType = inventory.FullName, productMethod = productCapture.ToString(), companyMethod = companyCapture.ToString(),
                    assemblySha256 = Receipt.Hash(inventory.Assembly.Location), access = "Exact existing internal signatures, actual caller connection; no production test seam" },
                cases = new[] { "uom-exact-range", "capture-factor-edit", "capture-conversion-delete", "base-versus-conversion-both-orders",
                    "unsupported-isolation", "history-free-meaning-edit", "running-process-new-stage" }
            };
            receipt.Save();
        }

        public async Task PreviewNoLock()
        {
            var product = await NewProduct("preview", 6m);
            var before = await ReadState(product.Id);
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            Active("PG02-05/preview-no-lock");
            // Intended RED against the unchanged application: this real public
            // query must resolve the quoted PostgreSQL tables before any mutation.
            var preview = ProductUnitSnapshots.Preview(connection, product.Id, alternate, 2m, localizer);
            var holder = Backend(connection);
            var rival = Start("conversion-factor", product, "preview-unused");
            var waiter = 0;
            var completedWhileReadOpen = false;
            Operation? changed = null;
            State? whileOpen = null;
            try
            {
                waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                completedWhileReadOpen = await Completes(rival.Completion);
                if (completedWhileReadOpen)
                {
                    changed = await rival.Completion;
                    whileOpen = await ReadState(product.Id);
                }
            }
            finally { changed = await ReleaseAndJoin(work, commit: false, rival.Completion); }
            var after = await ReadState(product.Id);
            Check("preview-no-lock", preview == Snapshot(2m, 6m, 12m) && completedWhileReadOpen && changed.Error == null &&
                whileOpen != null && SameExceptFactor(before, whileOpen, 8m) && Same(whileOpen, after) && Distinct(holder, waiter),
                "Preview retains no setup write lock: a native factor edit commits while the original read transaction remains open",
                new { preview, observerPid, holder, waiter, completedWhileReadOpen, changed, before, whileOpen, after });
        }

        public async Task Arithmetic()
        {
            var product = await NewProduct("arithmetic", 12.5m);
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var minimum = ProductUnitSnapshots.Capture(work, product.Id, baseUnit, 0.000001m, localizer);
                var maximum = ProductUnitSnapshots.Capture(work, product.Id, baseUnit, MaximumQuantity, localizer);
                var previewMinimum = ProductUnitSnapshots.Preview(connection, product.Id, baseUnit, 0.000001m, localizer);
                var previewMaximum = ProductUnitSnapshots.Preview(connection, product.Id, baseUnit, MaximumQuantity, localizer);
                Check("base-factor-one", minimum == new ProductUnitSnapshot(0.000001m, baseUnit, baseUnit, 1m, 0.000001m) &&
                    maximum == new ProductUnitSnapshot(MaximumQuantity, baseUnit, baseUnit, 1m, MaximumQuantity) &&
                    previewMinimum == minimum && previewMaximum == maximum,
                    "Base-unit Preview/Capture preserve both decimal(19,6) boundary quantities with implicit factor one",
                    new { minimum, maximum, previewMinimum, previewMaximum });
            }
            ProductUnitSnapshot initial;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                initial = ProductUnitSnapshots.Capture(work, product.Id, alternate, 1.375m, localizer);
                Persist(work, "exact-initial", product.Id, initial);
                work.Commit();
            }
            await ChangeFactor(product.ConversionId!.Value, "10");
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var after = ProductUnitSnapshots.Capture(work, product.Id, alternate, 1.375m, localizer);
                var preview = ProductUnitSnapshots.Preview(connection, product.Id, alternate, 1.375m, localizer);
                var stored = await Captured("exact-initial");
                Check("exact-conversion", initial == Snapshot(1.375m, 12.5m, 17.1875m) && stored == initial &&
                    after == Snapshot(1.375m, 10m, 13.75m) && preview == after,
                    "Exact 1.375 × 12.5 = 17.1875 persists unchanged after native setup edit; the next capture uses 10 and yields 13.75",
                    new { initial, stored, after, preview });
            }
            foreach (var boundary in new[]
            {
                (Id: "minimum-factor", Text: "0.000000001", Factor: 0.000000001m, Expected: 0.000001m),
                (Id: "maximum-factor", Text: "9999999999.999999999", Factor: 9999999999.999999999m, Expected: 9999999999999.999999m)
            })
            {
                await ChangeFactor(product.ConversionId.Value, boundary.Text);
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var capture = ProductUnitSnapshots.Capture(work, product.Id, alternate, 1000m, localizer);
                var preview = ProductUnitSnapshots.Preview(connection, product.Id, alternate, 1000m, localizer);
                var factor = ReadState(connection, product.Id).Conversions.Single().Factor;
                Check(boundary.Id, capture == Snapshot(1000m, boundary.Factor, boundary.Expected) && preview == capture && factor == boundary.Factor,
                    new { input = 1000m, boundary.Factor, baseQuantity = boundary.Expected }, new { factor, capture, preview });
            }
            List<object> inexact = [];
            foreach (var item in new[] { (Text: "0.000000001", Input: 1m), (Text: "1.000000001", Input: 9000000000000.000001m) })
            {
                await ChangeFactor(product.ConversionId.Value, item.Text);
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var capture = Validation(() => ProductUnitSnapshots.Capture(work, product.Id, alternate, item.Input, localizer), "InexactBaseQuantity");
                var preview = Validation(() => ProductUnitSnapshots.Preview(connection, product.Id, alternate, item.Input, localizer), "InexactBaseQuantity");
                inexact.Add(new { item.Text, item.Input, capture, preview });
            }
            Check("inexact-six-decimals", inexact.Count == 2, "Reject both the minimum fractional remainder and a large-significand inexact product without rounding", inexact);
            await ChangeFactor(product.ConversionId.Value, "12.5");
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                var capture = Validation(() => ProductUnitSnapshots.Capture(work, product.Id, alternate, 1000000000000m, localizer), "BaseQuantityOverflow");
                var preview = Validation(() => ProductUnitSnapshots.Preview(connection, product.Id, alternate, 1000000000000m, localizer), "BaseQuantityOverflow");
                Check("overflow", capture != null && preview != null, "An exact result beyond decimal(19,6) is rejected by both public entry points", new { capture, preview });
            }
        }

        public async Task CurrentValidation()
        {
            var product = await NewProduct("validation", 6m);
            var before = await ReadState(product.Id);
            List<object> rejected = [];
            foreach (var quantity in new[] { 0m, -1m, 0.0000001m, 10000000000000m })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                rejected.Add(new
                {
                    kind = "quantity", quantity,
                    capture = Validation(() => ProductUnitSnapshots.Capture(work, product.Id, alternate, quantity, localizer), "InvalidInputQuantity"),
                    preview = Validation(() => ProductUnitSnapshots.Preview(connection, product.Id, alternate, quantity, localizer), "InvalidInputQuantity")
                });
            }
            foreach (var factor in new[] { "0", "-1", "0.0000000001", "10000000000", "not-a-number" })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                rejected.Add(new { kind = "factor", factor,
                    error = await Validation(() => UpdateFactor(work, product.ConversionId!.Value, factor), "InvalidDecimal") });
            }
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                rejected.Add(new { kind = "explicit-base-conversion",
                    error = await Validation(() => CreateConversion(work, product.Id, baseUnit, "1"), "BaseUnitConversion") });
                rejected.Add(new { kind = "conversion-blocks-base-change",
                    error = await Validation(() => UpdateProduct(work, product.Id, new() { BaseUnitMeasureId = alternate }), "BaseUnitChange") });
            }
            foreach (var invalid in new[]
            {
                (Code: "CurrencyCode", Row: new CompanySettingsRow { BaseCurrency = "US1" }),
                (Code: "DisplayPrecision", Row: new CompanySettingsRow { DisplayDecimals = 7 }),
                (Code: "TimeZone", Row: new CompanySettingsRow { BusinessTimeZone = "Whms/Unavailable" })
            })
            {
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                rejected.Add(new { kind = "company", invalid.Code,
                    error = await Validation(() => UpdateCompany(work, invalid.Row), invalid.Code) });
            }
            var afterRejected = await ReadState(product.Id);
            State pending;
            using (var connection = Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await UpdateProduct(work, product.Id, new() { Name = "Partial Product patch" });
                await UpdateProduct(work, product.Id, new() { BaseUnitMeasureId = baseUnit, Physical = true });
                await UpdateCompany(work, new() { DisplayDecimals = 4 });
                await UpdateCompany(work, new() { BaseCurrency = before.Company.BaseCurrency.ToLowerInvariant(), BusinessTimeZone = before.Company.BusinessTimeZone });
                pending = ReadState(connection, product.Id);
            }
            var afterRollback = await ReadState(product.Id);
            var stale = await StaleCurrentBase();
            Check("current-field-validation", rejected.Count == 14 && Same(before, afterRejected) && Same(before, afterRollback) &&
                pending.Product == (before.Product with { Name = "Partial Product patch" }) && pending.Conversions.SequenceEqual(before.Conversions) &&
                pending.Company == (before.Company with { DisplayDecimals = 4 }) && pending.Counters.SequenceEqual(before.Counters) && stale.Passed,
                "Native decimal/current-field rules reject unchanged; partial and unchanged assignments preserve other fields; a waiting base edit rereads current Product before testing conversions",
                new { before, rejected, afterRejected, pending, afterRollback, staleCurrentBase = stale.Evidence });
        }

        private async Task<Observation> StaleCurrentBase()
        {
            var product = await NewProduct("stale old base");
            using var holder = Connection();
            using var work = BusinessUnitOfWork.Begin(holder, IsolationLevel.ReadCommitted);
            await UpdateProduct(work, product.Id, new() { BaseUnitMeasureId = alternate });
            var conversion = await CreateConversion(work, product.Id, baseUnit, "3");
            var holderPid = Backend(holder);
            var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var waiter = Task.Run(async () =>
            {
                try
                {
                    using var connection = Connection();
                    using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    started.TrySetResult(Backend(connection));
                    var error = await Validation(() => UpdateProduct(owner, product.Id, new() { BaseUnitMeasureId = baseUnit }), "BaseUnitChange");
                    return new Operation(error);
                }
                catch (Exception error) { started.TrySetException(error); throw; }
            }, CancellationToken.None);
            var waiterPid = 0;
            var blocked = false;
            Operation result;
            try
            {
                waiterPid = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
                blocked = await Blocked(waiterPid, holderPid, waiter);
            }
            finally { result = await ReleaseAndJoin(work, commit: true, waiter); }
            var after = await ReadState(product.Id);
            return new(blocked && Distinct(holderPid, waiterPid) && result.Error?.Code == "BaseUnitChange" &&
                after.Product.BaseUnitMeasureId == alternate && after.Conversions.SequenceEqual(new[] { new ConversionValue(conversion, product.Id, baseUnit, 3m) }),
                new { holderPid, waiterPid, observerPid, blocked, result, after,
                    ordering = "Waiter's native Old read sees original base; holder commits another base and an alternate conversion before waiter obtains Product lock" });
        }

        public async Task AbsentConversion()
        {
            List<object> observations = [];
            var passed = true;
            foreach (var commit in new[] { true, false })
            {
                var product = await NewProduct("absent " + commit);
                using var connection = Connection();
                using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var error = Validation(() => ProductUnitSnapshots.Capture(work, product.Id, alternate, 2m, localizer), "UnknownProductUnit");
                var missingProduct = Validation(() => ProductUnitSnapshots.Capture(work, int.MaxValue, baseUnit, 1m, localizer), "UnknownProductUnit");
                var missingPreview = Validation(() => ProductUnitSnapshots.Preview(connection, product.Id, unrelated, 1m, localizer), "UnknownProductUnit");
                var holder = Backend(connection);
                var rival = Start("conversion-create", product, "absent-unused");
                var waiter = 0;
                var blocked = false;
                Operation result;
                try
                {
                    waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                    blocked = await Blocked(waiter, holder, rival.Completion);
                }
                finally { result = await ReleaseAndJoin(work, commit, rival.Completion); }
                var durable = await ReadState(product.Id);
                using var previewConnection = Connection();
                var preview = ProductUnitSnapshots.Preview(previewConnection, product.Id, alternate, 2m, localizer);
                var correct = blocked && Distinct(holder, waiter) && result.Error == null && durable.Product.BaseUnitMeasureId == baseUnit &&
                    durable.Conversions.Length == 1 && durable.Conversions[0].Factor == 3m && preview == Snapshot(2m, 3m, 6m);
                passed &= correct;
                observations.Add(new { commit, error, missingProduct, missingPreview, holder, waiter, observerPid, blocked, result, durable, preview, correct });
            }
            Check("absent-conversion", passed && observations.Count == 2,
                "Unknown unit/product rejects; an absent alternate still retains Product SHARE until caller commit or rollback, blocking native conversion creation", observations);
        }

        public async Task Isolation()
        {
            List<object> supported = [];
            var supportedPassed = true;
            foreach (var requested in new[] { IsolationLevel.Unspecified, IsolationLevel.ReadCommitted })
                foreach (var entry in Entries)
                {
                    var product = await NewProduct("supported " + entry, NeedsConversion(entry) ? 6m : null);
                    var before = await ReadState(product.Id);
                    var scenario = "supported/" + requested + "/" + entry;
                    using var connection = Connection();
                    using var work = BusinessUnitOfWork.Begin(connection, requested);
                    var transaction = connection.GetCurrentActualTransaction();
                    var cached = transaction?.IsolationLevel;
                    var actual = Scalar(connection, "SHOW transaction_isolation") as string;
                    var commits = 0;
                    var rollbacks = 0;
                    work.OnCommit += () => commits++;
                    work.OnRollback += () => rollbacks++;
                    var operation = await Operate(entry, work, product, scenario, token);
                    var pending = ReadState(connection, product.Id);
                    var pendingCapture = Captured(connection, scenario);
                    var external = await ReadState(product.Id);
                    var externalCapture = await Captured(scenario);
                    var sameTransaction = ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                    var callerPending = commits == 0 && rollbacks == 0;
                    object? captureLockEvidence = null;
                    var captureLocks = true;
                    if (entry == "capture")
                    {
                        var productShare = await CanLock("Product", product.Id, "SHARE");
                        var productUpdate = await CanLock("Product", product.Id, "NO KEY UPDATE");
                        var conversionShare = await CanLock("ProductUnitConversion", product.ConversionId!.Value, "SHARE");
                        var conversionUpdate = await CanLock("ProductUnitConversion", product.ConversionId.Value, "NO KEY UPDATE");
                        captureLocks = productShare && !productUpdate && conversionShare && !conversionUpdate;
                        captureLockEvidence = new { productShare, productUpdate, conversionShare, conversionUpdate };
                    }
                    work.Dispose();
                    var durable = await ReadState(product.Id);
                    var durableCapture = await Captured(scenario);
                    var correct = cached == IsolationLevel.ReadCommitted && actual == "read committed" && operation.Error == null &&
                        Matches(entry, before, pending, operation) && sameTransaction && callerPending && captureLocks && Same(before, external) && Same(before, durable) &&
                        (entry != "capture" || pendingCapture == Snapshot(2m, 6m, 12m)) && externalCapture == null && durableCapture == null && commits == 0 && rollbacks == 1;
                    supportedPassed &= correct;
                    supported.Add(new { entry, requested, cached, actual, before, operation, pending, pendingCapture, external, externalCapture,
                        sameTransaction, callerPending, captureLockEvidence, durable, durableCapture, commits, rollbacks, correct });
                }
            foreach (var kind in new[] { "product", "company" })
                foreach (var commit in new[] { true, false })
                {
                    var observed = await InternalShare(kind, commit);
                    supportedPassed &= observed.Passed;
                    supported.Add(observed.Evidence);
                }
            Check("read-committed", supportedPassed && supported.Count == 20,
                "Default/explicit ReadCommitted use the same caller-owned transaction; existing internal Product/Company capture methods hold SHARE-compatible locks through both releases", supported);

            foreach (var requested in new[] { IsolationLevel.RepeatableRead, IsolationLevel.Serializable })
            {
                var actualExpected = requested == IsolationLevel.RepeatableRead ? "repeatable read" : "serializable";
                List<object> rejected = [];
                var passed = true;
                foreach (var alteredOnServer in new[] { false, true })
                    foreach (var entry in Entries.Concat(new[] { "inventory-product-capture", "inventory-company-capture" }))
                    {
                        var product = await NewProduct("unsupported " + entry, NeedsConversion(entry) ? 6m : null);
                        var before = await ReadState(product.Id);
                        var scenario = "unsupported/" + requested + "/" + alteredOnServer + "/" + entry;
                        using var connection = Connection();
                        using var work = BusinessUnitOfWork.Begin(connection, alteredOnServer ? IsolationLevel.ReadCommitted : requested);
                        // This must be the first SQL statement on this owner: no
                        // PID query or old-row read may establish a snapshot first.
                        if (alteredOnServer)
                            Scalar(connection, "SET TRANSACTION ISOLATION LEVEL " + (requested == IsolationLevel.RepeatableRead ? "REPEATABLE READ" : "SERIALIZABLE"));
                        var transaction = connection.GetCurrentActualTransaction();
                        var cached = transaction?.IsolationLevel;
                        var actual = Scalar(connection, "SHOW transaction_isolation") as string;
                        var pid = Backend(connection);
                        var commits = 0;
                        var rollbacks = 0;
                        work.OnCommit += () => commits++;
                        work.OnRollback += () => rollbacks++;
                        Receipt.Failure? error = null;
                        Operation? operation = null;
                        try { operation = await Operate(entry, work, product, scenario, token); }
                        catch (NotSupportedException failure) when (failure.Message == IsolationError) { error = Receipt.Failure.From(failure); }
                        var locks = (long)(await Row("""
                            SELECT count(*) FROM pg_catalog.pg_locks l JOIN pg_catalog.pg_class c ON c.oid=l.relation
                            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                            WHERE l.pid=@pid AND n.nspname='dbo' AND c.relname IN ('Product','ProductUnitConversion','CompanySettings')
                                AND l.mode IN ('RowShareLock','RowExclusiveLock','ShareLock','ShareRowExclusiveLock','ExclusiveLock','AccessExclusiveLock')
                            """, P("pid", pid)))[0]!;
                        var pending = ReadState(connection, product.Id);
                        var usable = Scalar(connection, "SELECT 1") is 1 && ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                        var callerPending = commits == 0 && rollbacks == 0;
                        work.Dispose();
                        var durable = await ReadState(product.Id);
                        var captured = await Captured(scenario);
                        var correct = error != null && cached == (alteredOnServer ? IsolationLevel.ReadCommitted : requested) && actual == actualExpected &&
                            locks == 0 && usable && callerPending && Same(before, pending) && Same(before, durable) && captured == null && commits == 0 && rollbacks == 1;
                        passed &= correct;
                        rejected.Add(new { entry, alteredOnServer, cached, actual, pid, error, operation, locks, usable, callerPending,
                            before, pending, durable, captured, commits, rollbacks, correct });
                    }
                Check(requested == IsolationLevel.RepeatableRead ? "repeatable-read-rejected" : "serializable-rejected", passed && rejected.Count == 20,
                    "Requested and server-altered unsupported isolation reject every lock entry before business row locks or mutation; caller remains active and owns rollback", rejected);
            }
        }

        private async Task<Observation> InternalShare(string kind, bool commit)
        {
            var product = await NewProduct("internal " + kind + " " + commit, 6m);
            var before = await ReadState(product.Id);
            using var connection = Connection();
            using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var identity = kind == "product" ? InventoryProduct(connection, product.Id) : InventoryCompany(connection);
            if (identity is null)
                return new(false, new { entry = "internal-" + kind + "-capture", commit, error = "Native capture returned no identity." });
            var holder = Backend(connection);
            var table = kind == "product" ? "Product" : "CompanySettings";
            var id = kind == "product" ? product.Id : 1;
            var sharesCoexist = await CanLock(table, id, "SHARE");
            var noKeyUpdateBlocked = !await CanLock(table, id, "NO KEY UPDATE");
            var entry = kind == "product" ? "product-physical" : "company-currency";
            var rival = Start(entry, product, "internal-unused");
            var waiter = 0;
            var blocked = false;
            Operation result;
            try
            {
                waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                blocked = await Blocked(waiter, holder, rival.Completion);
            }
            finally { result = await ReleaseAndJoin(owner, commit, rival.Completion); }
            var after = await ReadState(product.Id);
            var released = await CanLock(table, id, "UPDATE");
            return new(sharesCoexist && noKeyUpdateBlocked && blocked && Distinct(holder, waiter) && released && result.Error == null && Matches(entry, before, after, result),
                new { entry = "internal-" + kind + "-capture", commit, identity = identity.ToString(), observerPid, holder, waiter,
                    sharesCoexist, noKeyUpdateBlocked, blocked, result, before, after, released });
        }

        private async Task<bool> CanLock(string table, int id, string strength)
        {
            if (table is not ("Product" or "ProductUnitConversion" or "CompanySettings") || strength is not ("SHARE" or "NO KEY UPDATE" or "UPDATE"))
                throw new InvalidOperationException("Unknown closed Uom lock probe.");
            await using var connection = await database.Open(token);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, token);
            try
            {
                await PostgresDatabase.Row(connection, "SELECT \"Id\" FROM dbo.\"" + table + "\" WHERE \"Id\"=@id FOR " + strength + " NOWAIT", token, P("id", id));
                return true;
            }
            catch (PostgresException error) when (error.SqlState == "55P03") { return false; }
        }

        private object InventoryProduct(IDbConnection connection, int product)
        {
            try { return productCapture.Invoke(null, [connection, product, false]) ?? throw new InvalidOperationException("Native Product capture returned no identity."); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }

        private object InventoryCompany(IDbConnection connection)
        {
            try { return companyCapture.Invoke(null, [connection, false]) ?? throw new InvalidOperationException("Native Company capture returned no identity."); }
            catch (TargetInvocationException error) when (error.InnerException != null)
            {
                ExceptionDispatchInfo.Capture(error.InnerException).Throw();
                throw;
            }
        }

        private static bool NeedsConversion(string entry) => entry is "capture" or "conversion-factor" or "conversion-delete" or "product-physical";
        private bool Matches(string entry, State before, State after, Operation result)
        {
            var expected = entry switch
            {
                "capture" => before,
                "conversion-create" => before with { Conversions = [new ConversionValue(result.CreatedId ?? -1, before.Product.Id, alternate, 3m)] },
                "conversion-factor" => before with { Conversions = [before.Conversions.Single() with { Factor = 8m }] },
                "conversion-delete" => before with { Conversions = [] },
                "product-base" => before with { Product = before.Product with { BaseUnitMeasureId = alternate } },
                "product-physical" => before with { Product = before.Product with { Physical = false } },
                "company-currency" => before with { Company = before.Company with { BaseCurrency = OtherCurrency(before.Company.BaseCurrency) } },
                "company-timezone" => before with { Company = before.Company with { BusinessTimeZone = OtherZone(before.Company.BusinessTimeZone) } },
                _ => throw new InvalidOperationException("Unknown closed pending-state expectation.")
            };
            return result.Error == null && Same(expected, after) && (entry != "capture" || result.Snapshot == Snapshot(2m, 6m, 12m));
        }

        public async Task OwnerLifetimes()
        {
            List<object> observations = [];
            var passed = true;
            foreach (var completeByCommit in new[] { true, false })
                foreach (var successorCommit in new[] { true, false })
                {
                    var product = await NewProduct("owner completed", 6m);
                    var empty = await NewProduct("owner empty");
                    var before = await ReadState(product.Id);
                    var beforeEmpty = await ReadState(empty.Id);
                    var scenario = "completed/" + completeByCommit + "/" + successorCommit;
                    using var connection = Connection();
                    using var predecessor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    var previousTransaction = connection.GetCurrentActualTransaction();
                    var commits = 0;
                    var rollbacks = 0;
                    predecessor.OnCommit += () => commits++;
                    predecessor.OnRollback += () => rollbacks++;
                    if (completeByCommit) predecessor.Commit(); else predecessor.Dispose();
                    var completed = connection.GetCurrentActualTransaction() == null;
                    using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    var transaction = connection.GetCurrentActualTransaction();
                    var rejected = await RejectOwner(predecessor, product, empty);
                    var afterRejection = ReadState(connection, product.Id);
                    var emptyAfterRejection = ReadState(connection, empty.Id);
                    await UpdateFactor(successor, product.ConversionId!.Value, "8");
                    var snapshot = ProductUnitSnapshots.Capture(successor, product.Id, alternate, 2m, localizer);
                    Persist(successor, scenario, product.Id, snapshot);
                    var pending = ReadState(connection, product.Id);
                    var external = await ReadState(product.Id);
                    var active = ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                    if (successorCommit) successor.Commit(); else successor.Dispose();
                    var durable = await ReadState(product.Id);
                    var stored = await Captured(scenario);
                    var correct = completed && rejected.Count == Entries.Length && Same(before, afterRejection) && Same(beforeEmpty, emptyAfterRejection) &&
                        snapshot == Snapshot(2m, 8m, 16m) && SameExceptFactor(before, pending, 8m) && Same(before, external) && active &&
                        (successorCommit ? SameExceptFactor(before, durable, 8m) && stored == snapshot : Same(before, durable) && stored == null) &&
                        commits == (completeByCommit ? 1 : 0) && rollbacks == (completeByCommit ? 0 : 1);
                    passed &= correct;
                    observations.Add(new { kind = "completed-bound", completeByCommit, successorCommit, completed,
                        transactionObjectReused = ReferenceEquals(previousTransaction, transaction), rejected, before, afterRejection, beforeEmpty,
                        emptyAfterRejection, snapshot, pending, external, active, durable, stored, commits, rollbacks, correct });
                }
            foreach (var transactionless in new[] { true, false })
            {
                var product = await NewProduct("unbound owner", 6m);
                var empty = await NewProduct("unbound empty");
                var before = await ReadState(product.Id);
                var beforeEmpty = await ReadState(empty.Id);
                var scenario = "unbound/" + transactionless;
                using var connection = Connection();
                connection.EnsureOpen();
                using var native = transactionless ? null : new UnitOfWork(connection, IsolationLevel.ReadCommitted);
                IUnitOfWork invalid = (IUnitOfWork?)native ?? new NoTransaction(connection);
                var rejected = await RejectOwner(invalid, product, empty);
                var afterRejection = ReadState(connection, product.Id);
                var emptyAfterRejection = ReadState(connection, empty.Id);
                native?.Dispose();
                using var successor = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                await UpdateFactor(successor, product.ConversionId!.Value, "8");
                var snapshot = ProductUnitSnapshots.Capture(successor, product.Id, alternate, 2m, localizer);
                Persist(successor, scenario, product.Id, snapshot);
                var pending = ReadState(connection, product.Id);
                successor.Dispose();
                var durable = await ReadState(product.Id);
                var stored = await Captured(scenario);
                var correct = rejected.Count == Entries.Length && Same(before, afterRejection) && Same(beforeEmpty, emptyAfterRejection) &&
                    snapshot == Snapshot(2m, 8m, 16m) && SameExceptFactor(before, pending, 8m) && Same(before, durable) && stored == null;
                passed &= correct;
                observations.Add(new { kind = transactionless ? "transactionless" : "unbound-native", rejected, before, afterRejection,
                    beforeEmpty, emptyAfterRejection, snapshot, pending, durable, stored, correct });
            }
            foreach (var endpoint in new[] { "Product", "CompanySettings" })
                foreach (var commit in new[] { true, false })
                {
                    var native = await NativeCompletion(endpoint, commit);
                    passed &= native.Passed;
                    observations.Add(native.Evidence);
                }
            Check("stale-uow", passed && observations.Count == 10,
                "Completed, transactionless and unbound native owners reject every Uom write entry; same-connection successors remain usable, including actual Product/Company endpoint completion callbacks", observations);
        }

        private async Task<List<object>> RejectOwner(IUnitOfWork owner, Product product, Product empty)
        {
            List<object> errors = [];
            foreach (var entry in Entries)
            {
                var target = entry is "conversion-create" or "product-base" ? empty : product;
                var error = await Ownership(async () => { await Operate(entry, owner, target, "invalid-owner/" + entry, token); });
                errors.Add(new { entry, error });
            }
            return errors;
        }

        private async Task<Observation> NativeCompletion(string kind, bool commit)
        {
            var product = await NewProduct("native " + kind + " " + commit, 6m);
            var empty = await NewProduct("native empty " + kind + " " + commit);
            var before = await ReadState(product.Id);
            var scenario = "native-callback/" + kind + "/" + commit;
            var type = kind == "Product" ? typeof(ProductEndpoint) : typeof(CompanySettingsEndpoint);
            using var requestScope = services.CreateScope();
            var descriptor = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items
                .OfType<ControllerActionDescriptor>().Single(x => x.ControllerTypeInfo.AsType() == type && x.ActionName == "Update");
            var http = new DefaultHttpContext { RequestServices = requestScope.ServiceProvider, User = actor };
            var action = new ActionContext(http, new RouteData(), descriptor);
            await using BusinessServiceEndpoint endpoint = kind == "Product" ? new ProductEndpoint() : new CompanySettingsEndpoint();
            endpoint.ControllerContext = new ControllerContext(action);
            var executing = new ActionExecutingContext(action, [], new Dictionary<string, object?>(), endpoint);
            var commits = 0;
            var rollbacks = 0;
            bool bound = false, callbackRan = false, sameConnection = false, transactionReused = false, callerPending = false, successorActive = false;
            State? pending = null, externalPending = null, callbackBefore = null, callbackAfterRejection = null, callbackPending = null, callbackRolledBack = null;
            ProductUnitSnapshot? snapshot = null;
            List<object> errors = [];
            var failure = commit ? null : new InvalidOperationException("Fixture native meaning change failed before caller completion.");
            ActionExecutedContext? executed = null;
            await endpoint.OnActionExecutionAsync(executing, async () =>
            {
                var supplied = (IUnitOfWork)executing.ActionArguments["uow"]!;
                bound = supplied is BusinessUnitOfWork;
                supplied.OnCommit += () => commits++;
                supplied.OnRollback += () => rollbacks++;
                var previousTransaction = supplied.Connection.GetCurrentActualTransaction();
                void CompleteNativeOwner()
                {
                    callbackRan = true;
                    using var successor = BusinessUnitOfWork.Begin(supplied.Connection, IsolationLevel.ReadCommitted);
                    sameConnection = ReferenceEquals(successor.Connection, supplied.Connection);
                    var transaction = successor.Connection.GetCurrentActualTransaction();
                    transactionReused = ReferenceEquals(previousTransaction, transaction);
                    callbackBefore = ReadState(supplied.Connection, product.Id);
                    errors = RejectOwner(supplied, product, empty).GetAwaiter().GetResult();
                    callbackAfterRejection = ReadState(supplied.Connection, product.Id);
                    UpdateFactor(successor, product.ConversionId!.Value, "8").GetAwaiter().GetResult();
                    snapshot = ProductUnitSnapshots.Capture(successor, product.Id, alternate, 2m, localizer);
                    Persist(successor, scenario, product.Id, snapshot);
                    callbackPending = ReadState(supplied.Connection, product.Id);
                    successorActive = ReferenceEquals(transaction, supplied.Connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                    successor.Dispose();
                    callbackRolledBack = ReadState(supplied.Connection, product.Id);
                }
                if (commit) supplied.OnCommit += CompleteNativeOwner; else supplied.OnRollback += CompleteNativeOwner;
                SaveResponse response;
                if (endpoint is ProductEndpoint productEndpoint)
                    response = await productEndpoint.Update(supplied,
                        new SaveRequest<ProductRow> { EntityId = product.Id, Entity = new() { Physical = false } }, new ProductSaveHandler(context), token);
                else
                    response = await ((CompanySettingsEndpoint)endpoint).Update(supplied,
                        new SaveRequest<CompanySettingsRow> { EntityId = 1, Entity = new() { BaseCurrency = OtherCurrency(before.Company.BaseCurrency) } },
                        new CompanySettingsSaveHandler(context), token);
                pending = ReadState(supplied.Connection, product.Id);
                externalPending = await ReadState(product.Id);
                callerPending = commits == 0 && rollbacks == 0;
                executed = new ActionExecutedContext(action, [], endpoint) { Result = new ObjectResult(response), Exception = failure };
                return executed;
            });
            var durable = await ReadState(product.Id);
            var stored = await Captured(scenario);
            var entry = kind == "Product" ? "product-physical" : "company-currency";
            var pendingCorrect = pending != null && Matches(entry, before, pending, new(null));
            var durableCorrect = commit ? Matches(entry, before, durable, new(null)) : Same(before, durable);
            var correct = bound && callerPending && pendingCorrect && externalPending != null && Same(before, externalPending) && callbackRan &&
                sameConnection && errors.Count == Entries.Length && callbackBefore != null && callbackAfterRejection != null && Same(callbackBefore, callbackAfterRejection) &&
                callbackPending != null && SameExceptFactor(callbackBefore, callbackPending, 8m) && callbackRolledBack != null && Same(callbackBefore, callbackRolledBack) &&
                snapshot == Snapshot(2m, 8m, 16m) && successorActive && durableCorrect && Same(callbackRolledBack, durable) && stored == null &&
                commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1) && ReferenceEquals(executed?.Exception, failure);
            return new(correct, new { kind = "native-endpoint", endpoint = kind, commit, bound, callerPending, pending, externalPending,
                callbackRan, sameConnection, transactionReused, errors, callbackBefore, callbackAfterRejection, callbackPending, callbackRolledBack,
                snapshot, successorActive, durable, stored, commits, rollbacks, correct });
        }

        public async Task Races()
        {
            foreach (var kind in RaceKinds)
                foreach (var commit in new[] { true, false })
                    await Race(kind, commit);
            Check("server-blocking-observed", raceBlocks.Count == 12 && raceBlocks.Select(x => x.Scenario).Distinct(StringComparer.Ordinal).Count() == 12 &&
                raceBlocks.All(x => x.Observed && x.Observer > 0 && x.Holder > 0 && x.Waiter > 0 && new[] { x.Observer, x.Holder, x.Waiter }.Distinct().Count() == 3),
                "Every one of six native lock races × holder commit/rollback has its own observed pg_blocking_pids holder edge and three independent backend identities", raceBlocks);
        }

        private async Task Race(string kind, bool commit)
        {
            var scenario = kind + "/" + (commit ? "commit" : "rollback");
            Active("PG02-05/" + scenario);
            var product = await NewProduct(scenario, kind is "base-before-conversion" or "conversion-before-base" ? null : 6m);
            var before = await ReadState(product.Id);
            var operations = kind switch
            {
                "base-before-conversion" => (Holder: "product-base", Waiter: "conversion-create"),
                "conversion-before-base" => (Holder: "conversion-create", Waiter: "product-base"),
                "capture-before-factor-edit" => (Holder: "capture", Waiter: "conversion-factor"),
                "factor-edit-before-capture" => (Holder: "conversion-factor", Waiter: "capture"),
                "capture-before-delete" => (Holder: "capture", Waiter: "conversion-delete"),
                "delete-before-capture" => (Holder: "conversion-delete", Waiter: "capture"),
                _ => throw new InvalidOperationException("Unknown required Uom race.")
            };
            using var holderConnection = Connection();
            using var owner = BusinessUnitOfWork.Begin(holderConnection, IsolationLevel.ReadCommitted);
            var transaction = holderConnection.GetCurrentActualTransaction();
            var cached = transaction?.IsolationLevel;
            var actual = Scalar(holderConnection, "SHOW transaction_isolation") as string;
            var commits = 0;
            var rollbacks = 0;
            owner.OnCommit += () => commits++;
            owner.OnRollback += () => rollbacks++;
            var first = await Operate(operations.Holder, owner, product, scenario + "/holder", token);
            receipt.Facts["uomRaceHolder"] = new { scenario, first };
            receipt.Save();
            if (first.Error != null) throw new InvalidOperationException("The native race holder was rejected: " + first.Error.Code);
            var pending = ReadState(holderConnection, product.Id);
            var pendingSnapshot = Captured(holderConnection, scenario + "/holder");
            var external = await ReadState(product.Id);
            var externalSnapshot = await Captured(scenario + "/holder");
            var callerPending = commits == 0 && rollbacks == 0 && ReferenceEquals(transaction, holderConnection.GetCurrentActualTransaction()) && transaction?.Connection != null;
            var holder = Backend(holderConnection);
            var rival = Start(operations.Waiter, product, scenario + "/waiter");
            var waiter = 0;
            var blocked = false;
            Operation second;
            try
            {
                waiter = await rival.Started.WaitAsync(TimeSpan.FromSeconds(5), token);
                blocked = await Blocked(waiter, holder, rival.Completion);
            }
            finally { second = await ReleaseAndJoin(owner, commit, rival.Completion); }
            raceBlocks.Add(new(scenario, observerPid, holder, waiter, blocked));
            var durable = await ReadState(product.Id);
            var holderSnapshot = await Captured(scenario + "/holder");
            var waiterSnapshot = await Captured(scenario + "/waiter");
            var expectedCode = commit ? kind switch
            {
                "base-before-conversion" => "BaseUnitConversion", "conversion-before-base" => "BaseUnitChange",
                "delete-before-capture" => "UnknownProductUnit", _ => null
            } : null;
            var expectedBase = kind == "base-before-conversion" && commit || kind == "conversion-before-base" && !commit ? alternate : baseUnit;
            decimal? expectedFactor = kind switch
            {
                "base-before-conversion" => commit ? null : 3m,
                "conversion-before-base" => commit ? 3m : null,
                "capture-before-factor-edit" => 8m,
                "factor-edit-before-capture" => commit ? 8m : 6m,
                "capture-before-delete" => null,
                "delete-before-capture" => commit ? null : 6m,
                _ => throw new InvalidOperationException("Missing independent race outcome.")
            };
            var expectedHolder = operations.Holder == "capture" && commit ? Snapshot(2m, 6m, 12m) : null;
            ProductUnitSnapshot? expectedWaiter = kind switch
            {
                "factor-edit-before-capture" => commit ? Snapshot(2m, 8m, 16m) : Snapshot(2m, 6m, 12m),
                "delete-before-capture" when !commit => Snapshot(2m, 6m, 12m),
                _ => null
            };
            var conversionsCorrect = expectedFactor is null ? durable.Conversions.Length == 0 : durable.Conversions.Length == 1 &&
                durable.Conversions[0].ProductId == product.Id && durable.Conversions[0].UnitMeasureId == alternate && durable.Conversions[0].Factor == expectedFactor;
            var released = await CanLock("Product", product.Id, "UPDATE");
            Check(scenario, cached == IsolationLevel.ReadCommitted && actual == "read committed" && callerPending && Matches(operations.Holder, before, pending, first) &&
                Same(before, external) && externalSnapshot == null && (operations.Holder != "capture" || pendingSnapshot == Snapshot(2m, 6m, 12m)) &&
                blocked && Distinct(holder, waiter) && (expectedCode == null ? second.Error == null : second.Error?.Code == expectedCode) &&
                durable.Product == (before.Product with { BaseUnitMeasureId = expectedBase }) &&
                durable.Company == before.Company && durable.Counters.SequenceEqual(before.Counters) && conversionsCorrect && holderSnapshot == expectedHolder &&
                waiterSnapshot == expectedWaiter && second.Snapshot == expectedWaiter && released && commits == (commit ? 1 : 0) && rollbacks == (commit ? 0 : 1),
                new { expectedBase, expectedFactor, expectedCode, expectedHolder, expectedWaiter, callerOwnsCompletion = true },
                new { scenario, observerPid, holder, waiter, blocked, cached, actual, before, first, pending, pendingSnapshot, external, externalSnapshot,
                    callerPending, second, durable, holderSnapshot, waiterSnapshot, released, commits, rollbacks });
        }

        public async Task ActiveHistory()
        {
            var product = await NewProduct("active history");
            foreach (var field in MeaningFields)
            {
                var before = await ReadState(product.Id);
                using var connection = Connection();
                using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var transaction = connection.GetCurrentActualTransaction();
                var commits = 0;
                var rollbacks = 0;
                owner.OnCommit += () => commits++;
                owner.OnRollback += () => rollbacks++;
                var startedUtc = DateTimeOffset.UtcNow;
                await SaveMeaning(owner, product.Id, field, before);
                var pending = ReadState(connection, product.Id);
                var external = await ReadState(product.Id);
                var callerPending = commits == 0 && rollbacks == 0 && ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                owner.Commit();
                var after = await ReadState(product.Id);
                var expected = ExpectedMeaning(before, field);
                receipt.Check("PG02-06", "valid-change/" + field, startedUtc >= initializedUtc && Same(expected, pending) && Same(before, external) &&
                    Same(expected, after) && callerPending && commits == 1 && rollbacks == 0,
                    "The already initialized native host permits a real history-free meaning change on the caller's current-stage transaction",
                    new { hostIdentity, initializedUtc, startedUtc, field, before, expected, pending, external, after, callerPending, commits, rollbacks });
            }

            var shapes = Shapes();
            receipt.Facts["uomHistoryObservations"] = historyObservations;
            foreach (var shape in shapes)
            {
                Active("PG02-06/" + shape.Id);
                var original = await Fingerprint();
                var originalTax = await TaxRows();
                var before = await ReadState(product.Id);
                var applied = false;
                var restored = false;
                var prefixAdmitted = shape.Id != "active-full-stage-required";
                var writerPid = 0;
                var committedUtc = DateTimeOffset.MinValue;
                string? malformed = null;
                string? afterAttempts = null;
                string? restoredFingerprint = null;
                string? restoredTax = null;
                long[] versions = [];
                object? prefixObservation = null;
                List<HistoryAttempt> attempts = [];
                try
                {
                    writerPid = await CommitStage(shape.Apply, token);
                    applied = true;
                    committedUtc = DateTimeOffset.UtcNow;
                    malformed = await Fingerprint();
                    versions = ReadVersions(observer);
                    if (shape.Id == "active-full-stage-required")
                    {
                        using var migrationInput = Connection();
                        migrationInput.EnsureOpen();
                        // Moving the complete seventh-stage table also moves its
                        // indexes/owned identity; six IDs alone are insufficient.
                        PostgresSchemaContract.ValidateMigrationInput(migrationInput);
                        var expectedPrefix = CatalogContract.SourceStages[6];
                        var expectedRelations = expectedPrefix.Tables.Select(x => "dbo|" + x.Name + "|r").Order(StringComparer.Ordinal).ToArray();
                        List<string> actualRelations = [];
                        using (var reader = SqlHelper.ExecuteReader(observer, """
                            SELECT n.nspname||'|'||c.relname||'|'||c.relkind::text FROM pg_catalog.pg_class c
                            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                            WHERE n.nspname IN ('dbo','public') AND c.relkind IN ('r','p','f','v','m')
                            """, null))
                            while (reader.Read()) actualRelations.Add(reader.GetString(0));
                        List<string> ownedObjects = [];
                        using (var reader = SqlHelper.ExecuteReader(observer, """
                            SELECT n.nspname||'|'||c.relname||'|'||c.relkind::text FROM pg_catalog.pg_class c
                            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE c.relkind IN ('i','I','S') AND c.oid IN (
                                SELECT indexrelid FROM pg_catalog.pg_index WHERE indrelid='whms_fixture."UserWarehouseGrant"'::regclass
                                UNION SELECT objid FROM pg_catalog.pg_depend WHERE refobjid='whms_fixture."UserWarehouseGrant"'::regclass
                                    AND classid='pg_catalog.pg_class'::regclass AND deptype IN ('a','i'))
                            """, null))
                            while (reader.Read()) ownedObjects.Add(reader.GetString(0));
                        prefixAdmitted = versions.SequenceEqual(expectedPrefix.Versions) && actualRelations.Order(StringComparer.Ordinal).SequenceEqual(expectedRelations) &&
                            ownedObjects.Count == 3 && ownedObjects.All(x => x.StartsWith("whms_fixture|", StringComparison.Ordinal)) &&
                            ownedObjects.Count(x => x.EndsWith("|S", StringComparison.Ordinal)) == 1;
                        prefixObservation = new { migrationInputAccepted = true, expectedPrefix.Versions, expectedRelations, actualRelations, ownedObjects };
                    }
                    foreach (var field in MeaningFields)
                    {
                        var attempt = await RejectMeaning(shape.Id, field, product, committedUtc);
                        attempts.Add(attempt);
                        historyObservations.Add(attempt);
                        receipt.Save();
                    }
                    afterAttempts = await Fingerprint();
                }
                finally
                {
                    if (applied)
                    {
                        using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                        await CommitStage(shape.Restore, cleanup.Token);
                        restoredFingerprint = await Fingerprint(cleanup.Token);
                        restoredTax = await TaxRows(cleanup.Token);
                        restored = restoredFingerprint == original && restoredTax == originalTax;
                    }
                }
                var after = await ReadState(product.Id);
                receipt.Check("PG02-06", shape.Id, committedUtc >= initializedUtc && writerPid > 0 && writerPid != observerPid &&
                    malformed != original && malformed == afterAttempts && prefixAdmitted && attempts.Count == 4 && attempts.All(x => x.Passed) &&
                    restored && Same(before, after),
                    "Committed incompatible stage reaches all four real native meaning-change guards in the same initialized host; values/counters and malformed metadata stay unchanged, then exact original stage is restored",
                    new { hostIdentity, fixtureProcessId = Environment.ProcessId, initializedUtc, committedUtc, writerPid, observerPid, versions,
                        prefixAdmitted, prefixObservation, original, malformed, afterAttempts, restoredFingerprint, originalTax, restoredTax, restored, before, after, attempts });
            }
            foreach (var field in MeaningFields)
            {
                var attempts = historyObservations.Where(x => x.Field == field).ToArray();
                receipt.Check("PG02-06", "running-process-reject/" + field,
                    attempts.Length == 8 && attempts.All(x => x.Passed) && attempts.Select(x => x.Shape).Order(StringComparer.Ordinal)
                        .SequenceEqual(shapes.Select(x => x.Id).Order(StringComparer.Ordinal)),
                    "One preexisting fixture host/context rejects this actual native field update after each independently committed unsupported stage", attempts);
            }
            receipt.Check("PG02-06", "rejection-preserves-values-and-counters", historyObservations.Count == 32 && historyObservations.All(x => x.Passed),
                "All 8 stage shapes × 4 native meaning changes preserve targeted Product/conversion/company fields and every NumberSequence row, pending and durable", historyObservations);
            await CallerRollbackAfterCompatibility(product, shapes.Single(x => x.Id == "active-later-version-no-table"));
        }

        private async Task<HistoryAttempt> RejectMeaning(string shape, string field, Product product, DateTimeOffset committedUtc)
        {
            var before = await ReadState(product.Id);
            using var connection = Connection();
            using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var transaction = connection.GetCurrentActualTransaction();
            var pid = Backend(connection);
            var commits = 0;
            var rollbacks = 0;
            owner.OnCommit += () => commits++;
            owner.OnRollback += () => rollbacks++;
            var startedUtc = DateTimeOffset.UtcNow;
            Error? error = null;
            try { await SaveMeaning(owner, product.Id, field, before); }
            catch (ValidationError failure) { error = new(failure.ErrorCode, Receipt.Failure.From(failure)); }
            var pending = ReadState(connection, product.Id);
            var usable = Scalar(connection, "SELECT 1") is 1 && ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
            var callerPending = commits == 0 && rollbacks == 0;
            var external = await ReadState(product.Id);
            owner.Dispose();
            var durable = await ReadState(product.Id);
            var passed = error?.Code == "PostgresSchemaIncompatible" && startedUtc >= committedUtc && committedUtc >= initializedUtc && pid != observerPid &&
                before.Counters.Length == 5 && usable && callerPending && Same(before, pending) && Same(before, external) && Same(before, durable) && commits == 0 && rollbacks == 1;
            return new(shape, field, passed, new { hostIdentity, fixtureProcessId = Environment.ProcessId, initializedUtc, committedUtc, startedUtc,
                pid, observerPid, error, before, pending, external, durable, usable, callerPending, commits, rollbacks, passed });
        }

        private async Task CallerRollbackAfterCompatibility(Product product, StageShape shape)
        {
            var original = await Fingerprint();
            var before = await ReadState(product.Id);
            var applied = false;
            var restored = false;
            State? pending = null, afterError = null, external = null, durable = null;
            Error? error = null;
            var usable = false;
            var callerPending = false;
            var commits = 0;
            var rollbacks = 0;
            try
            {
                await CommitStage(shape.Apply, token);
                applied = true;
                using var connection = Connection();
                using var owner = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                var transaction = connection.GetCurrentActualTransaction();
                owner.OnCommit += () => commits++;
                owner.OnRollback += () => rollbacks++;
                await UpdateProduct(owner, product.Id, new() { Description = "Pending before compatibility rejection" });
                pending = ReadState(connection, product.Id);
                error = await Validation(() => SaveMeaning(owner, product.Id, "BaseCurrency", before), "PostgresSchemaIncompatible");
                afterError = ReadState(connection, product.Id);
                external = await ReadState(product.Id);
                usable = Scalar(connection, "SELECT 1") is 1 && ReferenceEquals(transaction, connection.GetCurrentActualTransaction()) && transaction?.Connection != null;
                callerPending = commits == 0 && rollbacks == 0;
                owner.Dispose();
                durable = await ReadState(product.Id);
            }
            finally
            {
                if (applied)
                {
                    using var cleanup = new CancellationTokenSource(TimeSpan.FromSeconds(25));
                    await CommitStage(shape.Restore, cleanup.Token);
                    restored = await Fingerprint(cleanup.Token) == original;
                }
            }
            var expectedPending = before with { Product = before.Product with { Description = "Pending before compatibility rejection" } };
            receipt.Check("PG02-06", "caller-rollback-after-compatibility-error", error?.Code == "PostgresSchemaIncompatible" && pending != null &&
                Same(expectedPending, pending) && afterError != null && Same(expectedPending, afterError) && external != null && Same(before, external) &&
                durable != null && Same(before, durable) && usable && callerPending && commits == 0 && rollbacks == 1 && restored,
                "Compatibility rejection neither commits nor rolls back the caller; caller rollback removes an earlier native pending write and preserves all counters",
                new { before, expectedPending, pending, error, afterError, external, durable, usable, callerPending, commits, rollbacks, restored });
        }

        private Task<SaveResponse> SaveMeaning(IUnitOfWork owner, int product, string field, State before) => field switch
        {
            "BaseUnitMeasureId" => UpdateProduct(owner, product, new() { BaseUnitMeasureId = before.Product.BaseUnitMeasureId == baseUnit ? alternate : baseUnit }),
            "Physical" => UpdateProduct(owner, product, new() { Physical = !before.Product.Physical }),
            "BaseCurrency" => UpdateCompany(owner, new() { BaseCurrency = OtherCurrency(before.Company.BaseCurrency) }),
            "BusinessTimeZone" => UpdateCompany(owner, new() { BusinessTimeZone = OtherZone(before.Company.BusinessTimeZone) }),
            _ => throw new InvalidOperationException("Unknown closed native meaning field.")
        };

        private State ExpectedMeaning(State before, string field) => field switch
        {
            "BaseUnitMeasureId" => before with { Product = before.Product with { BaseUnitMeasureId = before.Product.BaseUnitMeasureId == baseUnit ? alternate : baseUnit } },
            "Physical" => before with { Product = before.Product with { Physical = !before.Product.Physical } },
            "BaseCurrency" => before with { Company = before.Company with { BaseCurrency = OtherCurrency(before.Company.BaseCurrency) } },
            "BusinessTimeZone" => before with { Company = before.Company with { BusinessTimeZone = OtherZone(before.Company.BusinessTimeZone) } },
            _ => throw new InvalidOperationException("Unknown independent meaning-change expectation.")
        };

        private static StageShape[] Shapes() =>
        [
            new("active-full-stage-required",
                "ALTER TABLE dbo.\"UserWarehouseGrant\" SET SCHEMA whms_fixture; DELETE FROM dbo.\"VersionInfo\" WHERE \"Version\"=20261213020000",
                "ALTER TABLE whms_fixture.\"UserWarehouseGrant\" SET SCHEMA dbo; INSERT INTO dbo.\"VersionInfo\" SELECT * FROM whms_fixture.\"CatalogVersion\""),
            new("active-later-version-no-table",
                "INSERT INTO dbo.\"VersionInfo\" (\"Version\",\"AppliedOn\",\"Description\") VALUES (20990101000000,TIMESTAMP '2020-01-01','Unsupported Uom stage probe')",
                "DELETE FROM dbo.\"VersionInfo\" WHERE \"Version\"=20990101000000"),
            new("active-later-ledger-no-version", "CREATE TABLE dbo.\"InventoryLedger\" (\"Id\" integer)", "DROP TABLE dbo.\"InventoryLedger\""),
            new("active-later-operation-no-version", "CREATE TABLE dbo.\"InventoryOperation\" (\"Id\" integer)", "DROP TABLE dbo.\"InventoryOperation\""),
            new("active-confirmed-document-no-version",
                "CREATE TABLE dbo.\"InventoryDocument\" (\"Id\" integer,\"State\" integer); CREATE TABLE dbo.\"InventoryDocumentLine\" (\"Id\" integer,\"ProductId\" integer)",
                "DROP TABLE dbo.\"InventoryDocumentLine\"; DROP TABLE dbo.\"InventoryDocument\""),
            new("active-missing-current-table", "ALTER TABLE dbo.\"Tax\" SET SCHEMA whms_fixture", "ALTER TABLE whms_fixture.\"Tax\" SET SCHEMA dbo"),
            new("active-public-shadow", "CREATE TABLE public.\"Product\" (\"Id\" integer)", "DROP TABLE public.\"Product\""),
            new("active-unexpected-relation-kind",
                "ALTER TABLE dbo.\"Tax\" SET SCHEMA whms_fixture; CREATE VIEW dbo.\"Tax\" AS SELECT \"Id\",\"Name\",\"Description\",\"Percentage\" FROM whms_fixture.\"Tax\"",
                "DROP VIEW dbo.\"Tax\"; ALTER TABLE whms_fixture.\"Tax\" SET SCHEMA dbo")
        ];

        private async Task<int> CommitStage(string sql, CancellationToken cancellation)
        {
            await using var connection = await database.Open(cancellation);
            await using var transaction = await connection.BeginTransactionAsync(IsolationLevel.ReadCommitted, cancellation);
            var pid = (int)(await PostgresDatabase.Row(connection, "SELECT pg_backend_pid()", cancellation))[0]!;
            await PostgresDatabase.Execute(connection, sql, cancellation);
            await transaction.CommitAsync(cancellation);
            return pid;
        }

        private static long[] ReadVersions(IDbConnection connection)
        {
            using var reader = SqlHelper.ExecuteReader(connection, "SELECT \"Version\" FROM dbo.\"VersionInfo\" ORDER BY \"Version\"", null);
            List<long> versions = [];
            while (reader.Read()) versions.Add(reader.GetInt64(0));
            return versions.ToArray();
        }

        private async Task<string> TaxRows(CancellationToken? cancellation = null) => (string)(await PostgresDatabase.Row(observer,
            "SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY t.\"Id\"),'[]'::jsonb)::text FROM dbo.\"Tax\" t", cancellation ?? token))[0]!;

        private async Task<string> Fingerprint(CancellationToken? cancellation = null) => (string)(await PostgresDatabase.Row(observer, """
            SELECT jsonb_build_object(
                'relations',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,c.relkind,c.relpersistence) ORDER BY n.nspname,c.relname)
                    FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname IN ('dbo','public')),
                'columns',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,a.attnum,a.attname,pg_catalog.format_type(a.atttypid,a.atttypmod),
                    a.attnotnull,a.attidentity,pg_catalog.pg_get_expr(d.adbin,d.adrelid)) ORDER BY n.nspname,c.relname,a.attnum)
                    FROM pg_catalog.pg_attribute a JOIN pg_catalog.pg_class c ON c.oid=a.attrelid JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    LEFT JOIN pg_catalog.pg_attrdef d ON d.adrelid=c.oid AND d.adnum=a.attnum WHERE n.nspname IN ('dbo','public') AND a.attnum>0 AND NOT a.attisdropped),
                'indexes',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,pg_catalog.pg_get_indexdef(i.indexrelid),i.indisvalid,i.indisunique,i.indnullsnotdistinct)
                    ORDER BY n.nspname,c.relname) FROM pg_catalog.pg_index i JOIN pg_catalog.pg_class c ON c.oid=i.indexrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname IN ('dbo','public')),
                'constraints',(SELECT jsonb_agg(jsonb_build_array(n.nspname,t.relname,c.conname,pg_catalog.pg_get_constraintdef(c.oid),c.convalidated,c.condeferrable,c.condeferred)
                    ORDER BY n.nspname,t.relname,c.conname) FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace WHERE n.nspname IN ('dbo','public')),
                'identities',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,s.seqstart,s.seqincrement,s.seqmin,s.seqmax,s.seqcache,s.seqcycle,d.refobjid,d.refobjsubid,d.deptype)
                    ORDER BY n.nspname,c.relname) FROM pg_catalog.pg_sequence s JOIN pg_catalog.pg_class c ON c.oid=s.seqrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace LEFT JOIN pg_catalog.pg_depend d ON d.objid=c.oid AND d.deptype IN ('a','i')
                    WHERE n.nspname IN ('dbo','public')),
                'functions',(SELECT jsonb_agg(jsonb_build_array(n.nspname,p.proname,pg_catalog.pg_get_functiondef(p.oid)) ORDER BY n.nspname,p.proname)
                    FROM pg_catalog.pg_proc p JOIN pg_catalog.pg_namespace n ON n.oid=p.pronamespace WHERE n.nspname IN ('dbo','public')),
                'triggers',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,t.tgname,pg_catalog.pg_get_triggerdef(t.oid)) ORDER BY n.nspname,c.relname,t.tgname)
                    FROM pg_catalog.pg_trigger t JOIN pg_catalog.pg_class c ON c.oid=t.tgrelid JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                    WHERE n.nspname IN ('dbo','public') AND NOT t.tgisinternal),
                'versions',(SELECT jsonb_agg(to_jsonb(v) ORDER BY v."Version") FROM dbo."VersionInfo" v)
            )::text
            """, cancellation ?? token))[0]!;

        private IDbConnection Connection()
        {
            var connection = connections.NewByKey("Default");
            connection.SetCommandTimeout(15);
            return connection;
        }

        private async Task<Product> NewProduct(string label, decimal? factor = null)
        {
            var number = "UOM-" + (++nextProduct).ToString("D4", CultureInfo.InvariantCulture);
            var id = (int)(await Row("""
                INSERT INTO dbo."Product" ("Number","Name","Description","Physical","UnitPrice","BaseUnitMeasureId","ProductGroupId")
                VALUES (@number,@name,'Original Uom Product',true,123.456789,@unit,@group) RETURNING "Id"
                """, P("number", number), P("name", "Uom " + label), P("unit", baseUnit), P("group", group)))[0]!;
            int? conversion = factor is null ? null : (int)(await Row("""
                INSERT INTO dbo."ProductUnitConversion" ("ProductId","UnitMeasureId","Factor") VALUES (@product,@unit,@factor) RETURNING "Id"
                """, P("product", id), P("unit", alternate), P("factor", factor.Value)))[0]!;
            return new(id, conversion);
        }

        private Task<SaveResponse> UpdateProduct(IUnitOfWork work, int product, ProductRow patch, CancellationToken? cancellation = null) =>
            new ProductSaveHandler(context).UpdateAsync(work, new SaveRequest<ProductRow> { EntityId = product, Entity = patch }, cancellation ?? token);
        private Task<SaveResponse> UpdateCompany(IUnitOfWork work, CompanySettingsRow patch, CancellationToken? cancellation = null) =>
            new CompanySettingsSaveHandler(context).UpdateAsync(work, new SaveRequest<CompanySettingsRow> { EntityId = 1, Entity = patch }, cancellation ?? token);
        private Task<SaveResponse> UpdateFactor(IUnitOfWork work, int conversion, string factor, CancellationToken? cancellation = null) =>
            new ProductUnitConversionSaveHandler(context).UpdateAsync(work,
                new SaveRequest<ProductUnitConversionRow> { EntityId = conversion, Entity = new() { FactorText = factor } }, cancellation ?? token);
        private async Task<int> CreateConversion(IUnitOfWork work, int product, int unit, string factor, CancellationToken? cancellation = null)
        {
            var result = await new ProductUnitConversionSaveHandler(context).CreateAsync(work,
                new SaveRequest<ProductUnitConversionRow> { Entity = new() { ProductId = product, UnitMeasureId = unit, FactorText = factor } }, cancellation ?? token);
            return Convert.ToInt32(result.EntityId, CultureInfo.InvariantCulture);
        }
        private async Task ChangeFactor(int conversion, string factor)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await UpdateFactor(work, conversion, factor);
            work.Commit();
        }

        private async Task<Operation> Operate(string entry, IUnitOfWork work, Product product, string scenario, CancellationToken cancellation)
        {
            try
            {
                switch (entry)
                {
                    case "capture":
                        var snapshot = ProductUnitSnapshots.Capture(work, product.Id, alternate, 2m, localizer);
                        Persist(work, scenario, product.Id, snapshot);
                        return new(null, snapshot);
                    case "conversion-create": return new(null, CreatedId: await CreateConversion(work, product.Id, alternate, "3", cancellation));
                    case "conversion-factor": await UpdateFactor(work, product.ConversionId!.Value, "8", cancellation); break;
                    case "conversion-delete":
                        await new ProductUnitConversionDeleteHandler(context).DeleteAsync(work,
                            new DeleteRequest { EntityId = product.ConversionId!.Value }, cancellation);
                        break;
                    case "product-base": await UpdateProduct(work, product.Id, new() { BaseUnitMeasureId = alternate }, cancellation); break;
                    case "product-physical": await UpdateProduct(work, product.Id, new() { Physical = false }, cancellation); break;
                    case "company-currency":
                        await UpdateCompany(work, new() { BaseCurrency = OtherCurrency(ReadCompany(work.Connection).BaseCurrency) }, cancellation);
                        break;
                    case "company-timezone":
                        await UpdateCompany(work, new() { BusinessTimeZone = OtherZone(ReadCompany(work.Connection).BusinessTimeZone) }, cancellation);
                        break;
                    case "inventory-product-capture": InventoryProduct(work.Connection, product.Id); break;
                    case "inventory-company-capture": InventoryCompany(work.Connection); break;
                    default: throw new InvalidOperationException("Unknown closed Uom operation: " + entry);
                }
                return new(null);
            }
            catch (ValidationError error) { return new(new(error.ErrorCode, Receipt.Failure.From(error))); }
        }

        private Rival Start(string entry, Product product, string scenario)
        {
            var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var completion = Task.Run(async () =>
            {
                try
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                    deadline.CancelAfter(TimeSpan.FromSeconds(20));
                    using var connection = Connection();
                    using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    started.TrySetResult(Backend(connection));
                    var result = await Operate(entry, work, product, scenario, deadline.Token);
                    if (result.Error == null) work.Commit();
                    return result;
                }
                catch (Exception error) { started.TrySetException(error); throw; }
            }, CancellationToken.None);
            return new(started.Task, completion);
        }

        private async Task<Operation> ReleaseAndJoin(BusinessUnitOfWork owner, bool commit, Task<Operation> waiter)
        {
            Exception? releaseFailure = null;
            try
            {
                try { if (commit && !token.IsCancellationRequested) owner.Commit(); }
                finally { owner.Dispose(); }
            }
            catch (Exception error) { releaseFailure = error; }
            Operation result;
            // Cleanup must observe the waiter even if the test token is cancelled.
            try { result = await waiter.WaitAsync(TimeSpan.FromSeconds(30), CancellationToken.None); }
            catch (Exception error)
            {
                if (releaseFailure != null)
                {
                    receipt.CleanupFailures.Add(Receipt.Failure.From(error));
                    ExceptionDispatchInfo.Capture(releaseFailure).Throw();
                }
                throw;
            }
            if (releaseFailure != null) ExceptionDispatchInfo.Capture(releaseFailure).Throw();
            return result;
        }

        private async Task<bool> Blocked(int waiter, int holder, Task operation)
        {
            using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
            deadline.CancelAfter(TimeSpan.FromSeconds(5));
            try
            {
                while (!operation.IsCompleted)
                {
                    if ((bool)(await PostgresDatabase.Row(observer, "SELECT @holder = ANY(pg_blocking_pids(@waiter))", deadline.Token,
                        P("holder", holder), P("waiter", waiter)))[0]!) return true;
                    await Task.Delay(25, deadline.Token);
                }
                await operation;
                return false;
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested) { return false; }
        }

        private async Task<bool> Completes(Task operation)
        {
            try { await operation.WaitAsync(TimeSpan.FromSeconds(5), token); return true; }
            catch (TimeoutException) { return false; }
        }

        private static string OtherCurrency(string value) => value == "VND" ? "USD" : "VND";
        private static string OtherZone(string value) => value == "UTC" ? "Asia/Ho_Chi_Minh" : "UTC";
        private ProductUnitSnapshot Snapshot(decimal input, decimal factor, decimal quantity) => new(input, alternate, baseUnit, factor, quantity);
        private bool Distinct(int holder, int waiter) => holder > 0 && waiter > 0 && new[] { observerPid, holder, waiter }.Distinct().Count() == 3;
        private void Active(string value) { receipt.Facts["activeUomCase"] = value; receipt.Save(); }
        private void Check(string id, bool passed, object expected, object actual) => receipt.Check("PG02-05", id, passed, expected, actual);
        private Task<object?[]> Row(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Row(observer, sql, token, parameters);
        private Task<int> Sql(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Execute(observer, sql, token, parameters);
        private Task<State> ReadState(int product) => Task.FromResult(ReadState(observer, product));

        private static State ReadState(IDbConnection connection, int product)
        {
            ProductValue value;
            using (var reader = SqlHelper.ExecuteReader(connection, """
                SELECT "Id","Number","Name","Description","Physical","UnitPrice","BaseUnitMeasureId","ProductGroupId"
                FROM dbo."Product" WHERE "Id"=@id
                """, new Dictionary<string, object?> { ["@id"] = product }))
            {
                if (!reader.Read()) throw new InvalidOperationException("The fixture Product was removed.");
                value = new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), Text(reader, 3), reader.GetBoolean(4),
                    reader.GetDecimal(5), reader.GetInt32(6), reader.GetInt32(7));
            }
            List<ConversionValue> conversions = [];
            using (var reader = SqlHelper.ExecuteReader(connection, """
                SELECT "Id","ProductId","UnitMeasureId","Factor" FROM dbo."ProductUnitConversion" WHERE "ProductId"=@id ORDER BY "Id"
                """, new Dictionary<string, object?> { ["@id"] = product }))
                while (reader.Read()) conversions.Add(new(reader.GetInt32(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetDecimal(3)));
            List<CounterValue> counters = [];
            using (var reader = SqlHelper.ExecuteReader(connection, "SELECT \"Id\",\"SequenceKey\",\"Prefix\",\"LastValue\" FROM dbo.\"NumberSequence\" ORDER BY \"Id\"", null))
                while (reader.Read()) counters.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3)));
            return new(value, conversions.ToArray(), ReadCompany(connection), counters.ToArray());
        }

        private static CompanyValue ReadCompany(IDbConnection connection)
        {
            using var reader = SqlHelper.ExecuteReader(connection, """
                SELECT "Name","Description","BaseCurrency","DisplayDecimals","BusinessTimeZone","Street","City","State","ZipCode","Country",
                    "PhoneNumber","FaxNumber","EmailAddress","Website" FROM dbo."CompanySettings" WHERE "Id"=1
                """, null);
            if (!reader.Read()) throw new InvalidOperationException("The fixture CompanySettings was removed.");
            return new(reader.GetString(0), Text(reader, 1), reader.GetString(2), reader.GetInt16(3), reader.GetString(4), Text(reader, 5),
                Text(reader, 6), Text(reader, 7), Text(reader, 8), Text(reader, 9), Text(reader, 10), Text(reader, 11), Text(reader, 12), Text(reader, 13));
        }

        private static void Persist(IUnitOfWork work, string scenario, int product, ProductUnitSnapshot snapshot)
        {
            var stored = Scalar(work.Connection, """
                INSERT INTO whms_fixture."CapturedUnit" ("Scenario","ProductId","InputQuantity","UnitMeasureId","BaseUnitMeasureId","ConversionFactor","BaseQuantity")
                VALUES (@scenario,@product,@quantity,@unit,@base,@factor,@result) RETURNING "ProductId"
                """, ("@scenario", scenario), ("@product", product), ("@quantity", snapshot.InputQuantity), ("@unit", snapshot.UnitMeasureId),
                ("@base", snapshot.BaseUnitMeasureId), ("@factor", snapshot.ConversionFactor), ("@result", snapshot.BaseQuantity));
            if (stored is not int id || id != product) throw new InvalidOperationException("The caller-owned probe snapshot was not inserted.");
        }

        private Task<ProductUnitSnapshot?> Captured(string scenario) => Task.FromResult(Captured(observer, scenario));
        private static ProductUnitSnapshot? Captured(IDbConnection connection, string scenario)
        {
            using var reader = SqlHelper.ExecuteReader(connection, """
                SELECT "InputQuantity","UnitMeasureId","BaseUnitMeasureId","ConversionFactor","BaseQuantity"
                FROM whms_fixture."CapturedUnit" WHERE "Scenario"=@scenario
                """, new Dictionary<string, object?> { ["@scenario"] = scenario });
            return reader.Read() ? new(reader.GetDecimal(0), reader.GetInt32(1), reader.GetInt32(2), reader.GetDecimal(3), reader.GetDecimal(4)) : null;
        }

        private static bool Same(State left, State right) => left.Product == right.Product && left.Conversions.SequenceEqual(right.Conversions) &&
            left.Company == right.Company && left.Counters.SequenceEqual(right.Counters);
        private static bool SameExceptFactor(State before, State after, decimal factor) => before.Product == after.Product && before.Company == after.Company &&
            before.Counters.SequenceEqual(after.Counters) && before.Conversions.Length == 1 && after.Conversions.SequenceEqual(new[] { before.Conversions[0] with { Factor = factor } });
    }

    private static NpgsqlParameter P(string name, object value) => PostgresDatabase.P(name, value);
    private static string? Text(IDataRecord reader, int column) => reader.IsDBNull(column) ? null : reader.GetString(column);
    private static object? Scalar(IDbConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
        SqlHelper.ExecuteScalar(connection, sql, parameters.ToDictionary(x => x.Name, x => x.Value));
    private static int Backend(IDbConnection connection) => Convert.ToInt32(Scalar(connection, "SELECT pg_backend_pid()"), CultureInfo.InvariantCulture);
    private static Error Validation(Action action, string code)
    {
        try { action(); }
        catch (ValidationError error) when (error.ErrorCode == code) { return new(code, Receipt.Failure.From(error)); }
        throw new InvalidOperationException("Expected native validation error: " + code);
    }
    private static async Task<Error> Validation(Func<Task> action, string code)
    {
        try { await action(); }
        catch (ValidationError error) when (error.ErrorCode == code) { return new(code, Receipt.Failure.From(error)); }
        throw new InvalidOperationException("Expected native validation error: " + code);
    }
    private static async Task<Receipt.Failure> Ownership(Func<Task> action)
    {
        try { await action(); }
        catch (InvalidOperationException error) when (error.Message == OwnershipError) { return Receipt.Failure.From(error); }
        throw new InvalidOperationException("Expected a completed/unbound business owner to be rejected.");
    }
    private sealed class ExplicitPermissions : IPermissionService
    {
        public bool HasPermission(string permission) => permission != SpecialPermissionKeys.Deny && Permissions.Contains(permission, StringComparer.Ordinal);
    }
    private sealed class ActorAccessor(ClaimsPrincipal principal) : IUserAccessor
    {
        public ClaimsPrincipal User => principal;
    }
    private sealed class NoTransaction(IDbConnection connection) : IUnitOfWork
    {
        public IDbConnection Connection => connection;
        public event Action OnCommit { add { } remove { } }
        public event Action OnRollback { add { } remove { } }
    }
}
