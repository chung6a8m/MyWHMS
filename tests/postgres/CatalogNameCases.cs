using System.Data;
using System.Globalization;
using System.Security.Claims;
using System.Text.Json;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWHMS.Common;
using MyWHMS.MasterData;
using MyWHMS.Settings;
using MyWHMS.WarehouseSecurity;
using Npgsql;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Data.Mapping;
using Serenity.Services;
using Serenity.Web;

namespace PostgresFixture;

// Independent Names134 observations through actual native handlers. The only
// pulled-forward decimal prerequisite is the Tax projection these reads select.
internal static class CatalogNameCases
{
    private const string TaxValue = "7.125001";
    private static readonly string[] Permissions = [MasterDataPermissionKeys.Read, MasterDataPermissionKeys.Manage,
        SettingsPermissionKeys.Read, SettingsPermissionKeys.Manage, WarehousePermissionKeys.View,
        WarehousePermissionKeys.Create, WarehousePermissionKeys.Update, WarehousePermissionKeys.Delete];

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        RowFieldsProvider.SetDefaultFrom(services);
        await using var observer = await database.Open(token);
        var suite = new Suite(services, database, receipt, observer, token);
        await suite.Initialize();
        // Keep the independent prerequisite failures visible even when the first
        // closed Name assertion stops this run. No extra parent IDs are emitted.
        await suite.EntryObservations();
        await suite.Keys();
        await suite.NativeCatalogs();
        await suite.Races();
        await suite.ListOperators();
        await suite.WarehouseComposition();
        await suite.SearchAndLiterals();
        await suite.LookupAndRetrieve();
        await suite.OrderedPagination();
    }

    private sealed class Suite(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        NpgsqlConnection observer, CancellationToken token)
    {
        private readonly ISqlConnections connections = services.GetRequiredService<ISqlConnections>();
        private readonly Dictionary<string, int> entryIds = new(StringComparer.Ordinal);
        private readonly Dictionary<string, (int Plain, int Accent, string PlainName, string AccentName)> lookupPairs = new(StringComparer.Ordinal);
        private readonly List<object> equalityObservations = [];
        private readonly List<TaxProjection> taxProjections = [];
        private readonly List<RaceResult> races = [];
        private readonly List<(int Id, string Name)> operatorRows = [];
        private Catalog[] catalogs = [];
        private Actor actor = null!;
        private IRequestContext context = null!;
        private Outcome<NamedList>? nativeEmptyIn;
        private Outcome<NamedList>? nativeEmptyNotIn;
        private Outcome<NamedList>? nativeUpperField;
        private int observerPid;

        public async Task Initialize()
        {
            actor = await CreateActor("pg_names_all");
            await Sql("INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"AllWarehouses\") VALUES (@user,true)", P("user", actor.Id));
            context = Context(actor);
            catalogs =
            [
                new Catalog<WarehouseRow>("Warehouse", c => new WarehouseSaveHandler(c, new WarehouseScope(c)),
                    c => new WarehouseListHandler(c, new WarehouseScope(c)), c => new WarehouseRetrieveHandler(c, new WarehouseScope(c))),
                new Catalog<UnitMeasureRow>("UnitMeasure", c => new UnitMeasureSaveHandler(c), c => new UnitMeasureListHandler(c), c => new UnitMeasureRetrieveHandler(c)),
                new Catalog<ProductGroupRow>("ProductGroup", c => new ProductGroupSaveHandler(c), c => new ProductGroupListHandler(c), c => new ProductGroupRetrieveHandler(c)),
                new Catalog<CustomerGroupRow>("CustomerGroup", c => new CustomerGroupSaveHandler(c), c => new CustomerGroupListHandler(c), c => new CustomerGroupRetrieveHandler(c)),
                new Catalog<CustomerCategoryRow>("CustomerCategory", c => new CustomerCategorySaveHandler(c), c => new CustomerCategoryListHandler(c), c => new CustomerCategoryRetrieveHandler(c)),
                new Catalog<VendorGroupRow>("VendorGroup", c => new VendorGroupSaveHandler(c), c => new VendorGroupListHandler(c), c => new VendorGroupRetrieveHandler(c)),
                new Catalog<VendorCategoryRow>("VendorCategory", c => new VendorCategorySaveHandler(c), c => new VendorCategoryListHandler(c), c => new VendorCategoryRetrieveHandler(c)),
                new Catalog<TaxRow>("Tax", c => new TaxSaveHandler(c), c => new TaxListHandler(c), c => new TaxRetrieveHandler(c))
            ];
            observerPid = (int)(await Row("SELECT pg_backend_pid()"))[0]!;
            receipt.Facts["namesFixture"] = new { actor.Id, actor.Name, observerPid, tables = catalogs.Select(x => x.Table).ToArray(),
                nativeBehaviors = context.Behaviors.GetType().FullName, permissionContext = "Explicit fixture permissions; HTTP admission belongs to Task7",
                keyOracle = "CatalogContract's independent Unicode16 literals", taxProjectionOnly = true };
            var syncMap = typeof(CatalogNameUniqueBehavior).GetInterfaceMap(typeof(ISaveBehaviorSync));
            receipt.Facts["nameSyncInterfaceMap"] = syncMap.InterfaceMethods.Select((method, index) => new
            {
                interfaceType = method.DeclaringType?.FullName, method = method.Name,
                targetType = syncMap.TargetMethods[index].DeclaringType?.FullName,
                targetMethod = syncMap.TargetMethods[index].Name,
                targetVirtual = syncMap.TargetMethods[index].IsVirtual
            }).ToArray();
            receipt.Save();
        }

        public async Task EntryObservations()
        {
            var equalityPassed = true;
            foreach (var catalog in catalogs)
            {
                var stored = "Names Entry " + catalog.Table + " EA";
                var supplied = "names entry " + catalog.Table + " ea";
                var id = await Insert(catalog.Table, stored);
                entryIds.Add(catalog.Table, id);
                var scalar = await Observe(() => List(catalog, new ListRequest { EqualityFilter = new() { ["Name"] = supplied } }, capture: true));
                var array = await Observe(() => List(catalog, new ListRequest { EqualityFilter = new() { ["Name"] = new[] { "Absent entry name", supplied } } }, capture: true));
                var exact = scalar.Value is { } first && first.Ids.SequenceEqual(new[] { id }) && first.Rows.Single().Name == stored &&
                    array.Value is { } second && second.Ids.SequenceEqual(new[] { id }) && second.Rows.Single().Name == stored;
                equalityPassed &= exact;
                equalityObservations.Add(new { table = catalog.Table, id, stored, supplied, scalar, array, passed = exact });
            }
            var tax = Catalog("Tax");
            foreach (var value in new[] { "0.000000", "0.000001", TaxValue, "100.000000" })
            {
                var name = "Tax projection " + value;
                var id = await Insert("Tax", name, value);
                var list = await Observe(() => List(tax, ByIds([id])));
                var retrieve = await Observe(() => Retrieve(tax, id));
                var stored = (decimal)(await Row("SELECT \"Percentage\" FROM dbo.\"Tax\" WHERE \"Id\"=@id", P("id", id)))[0]!;
                taxProjections.Add(new(id, name, value, stored.ToString("0.000000", CultureInfo.InvariantCulture), list, retrieve));
            }
            var unitId = entryIds["UnitMeasure"];
            nativeEmptyIn = await Observe(() => NativeReference(new ListRequest
            {
                Criteria = Domain([unitId]) & new BinaryCriteria(new Criteria("Name"), CriteriaOperator.In, new ValueCriteria(Array.Empty<string>()))
            }));
            nativeEmptyNotIn = await Observe(() => NativeReference(new ListRequest
            {
                Criteria = Domain([unitId]) & new BinaryCriteria(new Criteria("Name"), CriteriaOperator.NotIn, new ValueCriteria(Array.Empty<string>()))
            }));
            nativeUpperField = await Observe(() => NativeReference(new ListRequest
            {
                Criteria = Domain([unitId]) & (new UpperFunctionCriteria(new Criteria("Name")) == new ValueCriteria("NAMES ENTRY UNITMEASURE EA"))
            }));
            var currentUpperField = await Observe(() => List(Catalog("UnitMeasure"), new ListRequest
            {
                Criteria = Domain([unitId]) & (new UpperFunctionCriteria(new Criteria("Name")) == new ValueCriteria("NAMES ENTRY UNITMEASURE EA"))
            }));
            receipt.Facts["nameEntryEquality"] = equalityObservations;
            receipt.Facts["taxProjectionPrerequisite"] = taxProjections;
            receipt.Facts["nativeNameEdgeObservations"] = new { nativeEmptyIn, nativeEmptyNotIn, nativeUpperField, currentUpperField };
            receipt.Save();
            Check("equality-filter", equalityObservations.Count == 8 && equalityPassed,
                "All eight actual native scalar and array Name filters return the independent equivalent Id and original spelling", equalityObservations);
        }

        public async Task Keys()
        {
            var unit = Catalog("UnitMeasure");
            foreach (var pair in CatalogContract.NameCases)
            {
                var values = await Row("SELECT dbo.\"CatalogNameKey\"(@left),dbo.\"CatalogNameKey\"(@right)," +
                    "dbo.\"CatalogNameKey\"(@left) COLLATE pg_catalog.\"C\"=dbo.\"CatalogNameKey\"(@right) COLLATE pg_catalog.\"C\"",
                    P("left", pair.Left), P("right", pair.Right));
                var id = await Insert("UnitMeasure", pair.Left);
                int? otherId = null;
                RejectedSave? duplicate = null;
                Outcome<NamedList>? listed = null;
                NamedRow? other = null;
                NativeError? required = null;
                try
                {
                    listed = await Observe(() => List(unit, new ListRequest
                    {
                        Criteria = Domain([id]) & (new Criteria("Name") == new ValueCriteria(pair.Right))
                    }));
                    if (pair.Id == "empty-whitespace")
                        required = (await Rejected(unit, pair.Right)).Error;
                    else if (pair.Equal)
                        duplicate = await Rejected(unit, pair.Right);
                    else
                    {
                        otherId = await Create(unit, pair.Right);
                        other = await Retrieve(unit, otherId.Value);
                    }
                    var durable = await StoredName("UnitMeasure", id);
                    var passed = (string)values[0]! == pair.LeftKey && (string)values[1]! == pair.RightKey && (bool)values[2]! == pair.Equal &&
                        listed.Value is { } rows && rows.Ids.SequenceEqual(pair.Equal ? new[] { id } : []) &&
                        durable == pair.Left &&
                        (pair.Id == "empty-whitespace" ? required?.Code == "Required" : pair.Equal ? duplicate?.Precheck == true : other?.Name == pair.Right);
                    Check("key/" + pair.Id, passed, pair,
                        new { keyLeft = values[0], keyRight = values[1], equal = values[2], id, durable, listed, duplicate, otherId, other, required });
                }
                finally
                {
                    await Sql("DELETE FROM dbo.\"UnitMeasure\" WHERE \"Id\"=ANY(@ids)", P("ids", otherId.HasValue ? new[] { id, otherId.Value } : new[] { id }));
                }
            }
            var runtime = Enumerable.Range(0, 65536).Where(cp => char.IsWhiteSpace((char)cp)).ToArray();
            var trimmed = CatalogContract.TrimCodePoints.Select(cp => new { codePoint = cp, value = (char.ConvertFromUtf32(cp) + "EA" + char.ConvertFromUtf32(cp)).Trim() }).ToArray();
            Check("runtime-trim-vector", runtime.SequenceEqual(CatalogContract.TrimCodePoints) && trimmed.All(x => x.value == "EA") &&
                "\u200BEA\u200B".Trim() == "\u200BEA\u200B" && "\uFEFFEA\uFEFF".Trim() == "\uFEFFEA\uFEFF",
                new { codePoints = CatalogContract.TrimCodePoints, zeroWidthAndBomSignificant = true }, new { runtime, trimmed });
        }

        public async Task NativeCatalogs()
        {
            foreach (var catalog in catalogs)
            {
                var stored = "Native " + catalog.Table + " \u1EAF EA";
                var equivalent = "native " + catalog.Table + " a\u0306\u0301 ea";
                var id = await Create(catalog, stored);
                var before = await Snapshot(catalog.Table);
                var createError = await Rejected(catalog, equivalent);
                var after = await Snapshot(catalog.Table);
                var syncCreateError = catalog.Table == "UnitMeasure" ? RejectedSync(equivalent) : null;
                var afterSyncCreate = catalog.Table == "UnitMeasure" ? await Snapshot(catalog.Table) : null;
                Check(catalog.Table + "/create-duplicate", createError.Precheck && before == after &&
                    (catalog.Table != "UnitMeasure" || syncCreateError?.Precheck == true && before == afterSyncCreate),
                    "Actual async handlers and native UnitMeasure sync handler dispatch require UniqueViolation(Name), no provider cause, usable caller transaction and unchanged rows",
                    new { id, before, after, createError, syncCreateError, afterSyncCreate });

                var otherName = "Other " + catalog.Table;
                var other = await Create(catalog, otherName);
                before = await Snapshot(catalog.Table);
                var updateError = await Rejected(catalog, equivalent, other);
                after = await Snapshot(catalog.Table);
                var otherDurable = await StoredName(catalog.Table, other);
                var syncUpdateError = catalog.Table == "UnitMeasure" ? RejectedSync(equivalent, other) : null;
                var afterSyncUpdate = catalog.Table == "UnitMeasure" ? await Snapshot(catalog.Table) : null;
                Check(catalog.Table + "/update-duplicate", updateError.Precheck && before == after && otherDurable == otherName &&
                    (catalog.Table != "UnitMeasure" || syncUpdateError?.Precheck == true && before == afterSyncUpdate),
                    "Updating another Id to an equivalent key is rejected before mutation in actual async and native UnitMeasure sync paths",
                    new { id, other, before, after, otherDurable, updateError, syncUpdateError, afterSyncUpdate });

                await Update(catalog, id, "\t " + equivalent + "\u3000");
                var self = await Retrieve(catalog, id);
                await Update(catalog, id, equivalent);
                var unchanged = await Retrieve(catalog, id);
                var selfDurable = await StoredName(catalog.Table, id);
                NamedRow? syncSelf = null;
                NamedRow? syncUnchanged = null;
                string? syncDurable = null;
                if (catalog.Table == "UnitMeasure")
                {
                    UpdateSync(id, "\t " + stored + "\u3000");
                    syncSelf = await Retrieve(catalog, id);
                    UpdateSync(id, stored);
                    syncUnchanged = await Retrieve(catalog, id);
                    syncDurable = await StoredName(catalog.Table, id);
                }
                Check(catalog.Table + "/self-update", self.Id == id && self.Name == equivalent && unchanged == self && selfDurable == equivalent &&
                    (catalog.Table != "UnitMeasure" || syncSelf is { } syncRow && syncRow.Id == id && syncRow.Name == stored &&
                        syncUnchanged == syncRow && syncDurable == stored),
                    "Async and native UnitMeasure sync same-Id case/NFC edits and unchanged edits succeed with native trimming and submitted spelling",
                    new { id, self, unchanged, selfDurable, syncSelf, syncUnchanged, syncDurable });

                var display = "Display " + catalog.Table + " a\u0306\u0301 EA";
                var displayId = await Create(catalog, "\u00A0" + display + "\u2003");
                var retrieved = await Retrieve(catalog, displayId);
                var selected = await List(catalog, ByIds([displayId]));
                var durable = await StoredName(catalog.Table, displayId);
                Check(catalog.Table + "/display-spelling", durable == display && retrieved.Name == display && selected.Rows.Single().Name == display &&
                    (catalog.Table != "Tax" || retrieved.DecimalText == TaxValue && selected.Rows.Single().DecimalText == TaxValue),
                    "Raw selected/retrieved Name retains submitted case, accents and decomposed Unicode; Tax text stays exact", new { display, durable, retrieved, selected });

                var raw = " \tDirect " + catalog.Table + " EA\u00A0";
                var rawId = await Insert(catalog.Table, raw);
                before = await Snapshot(catalog.Table);
                var insertError = await DirectRejected(catalog.Table, "direct " + catalog.Table + " ea");
                after = await Snapshot(catalog.Table);
                var rawDurable = await StoredName(catalog.Table, rawId);
                Check(catalog.Table + "/direct-insert", insertError?.SqlState == "23505" && insertError.Constraint == "UX_" + catalog.Table + "_Name" &&
                    before == after && rawDurable == raw,
                    "Database expression index rejects equivalent direct insert and preserves raw stored outer whitespace", new { rawId, raw, rawDurable, before, after, insertError });
                var updateDirect = await DirectRejected(catalog.Table, "direct " + catalog.Table + " ea", other);
                var afterDirectUpdate = await Snapshot(catalog.Table);
                var afterOther = await StoredName(catalog.Table, other);
                Check(catalog.Table + "/direct-update", updateDirect?.SqlState == "23505" && updateDirect.Constraint == "UX_" + catalog.Table + "_Name" &&
                    after == afterDirectUpdate && afterOther == otherName,
                    "Database expression index rejects equivalent direct update without partial effects", new { other, updateDirect, afterDirectUpdate, afterOther });
            }
        }

        public async Task Races()
        {
            foreach (var operation in new[] { "insert", "update" })
            {
                var result = await Race(operation);
                races.Add(result);
                Check("concurrent-equivalent-" + (operation == "insert" ? "inserts" : "updates"), result.Passed,
                    "Actual native writers overlap at the unique index; observed blocker commits, loser rolls back and exactly one durable equivalent key remains", result);
            }
            Check("race-native-humanized-error", races.Count == 2 && races.All(x => x.Loser.Error?.Code == "UniqueViolation" &&
                x.Loser.Error.SqlState == "23505" && x.Loser.Error.Constraint == "UX_UnitMeasure_Name" &&
                x.Loser.Error.Cause.Inner != null && !string.IsNullOrWhiteSpace(x.Loser.Error.Message)),
                "Native HumanizeSqlExceptionBehavior preserves both original expression-index 23505 exceptions with localized UniqueViolation", races);
        }

        private async Task<RaceResult> Race(string operation)
        {
            var catalog = Catalog("UnitMeasure");
            var firstName = "Native race " + operation + " Stra\u00DFe";
            var secondName = "native race " + operation + " STRASSE";
            int? firstId = operation == "update" ? await Create(catalog, "Race first original") : null;
            int? secondId = operation == "update" ? await Create(catalog, "Race second original") : null;
            using var firstConnection = Connection();
            using var first = BusinessUnitOfWork.Begin(firstConnection, IsolationLevel.ReadCommitted);
            if (firstId.HasValue) await catalog.Update(context, first, firstId.Value, firstName, token);
            else firstId = await catalog.Create(context, first, firstName, token);
            var holder = Backend(firstConnection);
            var started = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
            var second = Task.Run(async () =>
            {
                try
                {
                    using var connection = Connection();
                    using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
                    started.SetResult(Backend(connection));
                    try
                    {
                        if (secondId.HasValue) await catalog.Update(context, work, secondId.Value, secondName, token);
                        else await catalog.Create(context, work, secondName, token);
                        // Unexpected success remains uncommitted and is rolled back.
                        return new RaceLoser(null, false);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        return new RaceLoser(Error(ex), false);
                    }
                }
                catch (Exception ex) { started.TrySetException(ex); throw; }
            }, token);
            var blocked = false;
            var waiter = 0;
            RaceLoser loser;
            try
            {
                waiter = await started.Task.WaitAsync(TimeSpan.FromSeconds(5), token);
                using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
                deadline.CancelAfter(TimeSpan.FromSeconds(5));
                while (!second.IsCompleted)
                {
                    var row = await PostgresDatabase.Row(observer, "SELECT @holder=ANY(pg_catalog.pg_blocking_pids(@waiter))", deadline.Token,
                        P("holder", holder), P("waiter", waiter));
                    if ((bool)row[0]!) { blocked = true; break; }
                    await Task.Delay(25, deadline.Token);
                }
            }
            finally
            {
                first.Commit();
                loser = await second.WaitAsync(TimeSpan.FromSeconds(20), CancellationToken.None);
            }
            var count = (long)(await Row("SELECT count(*) FROM dbo.\"UnitMeasure\" WHERE dbo.\"CatalogNameKey\"(\"Name\") COLLATE pg_catalog.\"C\"=" +
                "dbo.\"CatalogNameKey\"(@name) COLLATE pg_catalog.\"C\"", P("name", firstName)))[0]!;
            var firstDurable = await StoredName("UnitMeasure", firstId.Value);
            var secondDurable = secondId.HasValue ? await StoredName("UnitMeasure", secondId.Value) : null;
            var passed = blocked && new[] { observerPid, holder, waiter }.Distinct().Count() == 3 && count == 1 && firstDurable == firstName &&
                (!secondId.HasValue || secondDurable == "Race second original") && loser.Error?.Code == "UniqueViolation" &&
                loser.Error.SqlState == "23505" && loser.Error.Constraint == "UX_UnitMeasure_Name" && !loser.Committed;
            return new(operation, passed, observerPid, holder, waiter, blocked, firstId.Value, secondId, firstDurable, secondDurable, count, loser);
        }

        public async Task ListOperators()
        {
            var unit = Catalog("UnitMeasure");
            foreach (var name in new[] { "Filter EA", "Filter a", "Filter \u00E1", "Filter a\u0306\u0301", "Filter Stra\u00DFe" })
                operatorRows.Add((await Create(unit, name), name));
            var ids = operatorRows.Select(x => x.Id).ToArray();
            var ea = ids[0];
            var sharp = ids[4];
            var domain = Domain(ids);
            async Task AssertList(string id, BaseCriteria criteria, int[] expected)
            {
                var actual = await List(unit, new ListRequest { Criteria = domain & criteria }, capture: true);
                Check(id, actual.Ids.Order().SequenceEqual(expected.Order()) && actual.TotalCount == expected.Length,
                    expected, actual);
            }
            await AssertList("criteria-eq", new Criteria("Name") == new ValueCriteria("filter ea"), [ea]);
            await AssertList("criteria-ne", new Criteria("Name") != new ValueCriteria("filter ea"), ids.Where(x => x != ea).ToArray());
            await AssertList("criteria-in", new Criteria("Name").In(new[] { "filter ea", "FILTER STRASSE" }), [ea, sharp]);
            await AssertList("criteria-not-in", new Criteria("Name").NotIn(new[] { "filter ea", "FILTER STRASSE" }), ids.Where(x => x != ea && x != sharp).ToArray());
            await AssertList("nested-criteria", ((new Criteria("Name") == new ValueCriteria("filter ea")) |
                new Criteria("Name").In(new[] { "FILTER STRASSE" })) & (new Criteria("Name") != new ValueCriteria("FILTER \u00C1")), [ea, sharp]);

            List<object> nulls = [];
            var nullPassed = true;
            foreach (var (label, clause, expected) in new (string, BaseCriteria, int[])[]
            {
                ("eq-null", new Criteria("Name") == new ValueCriteria(null), []),
                ("ne-null", new Criteria("Name") != new ValueCriteria(null), []),
                ("in-null-and-value", new Criteria("Name").In(new string?[] { null, "filter ea" }), [ea]),
                ("not-in-null-and-value", new Criteria("Name").NotIn(new string?[] { null, "filter ea" }), []),
                ("is-null", new Criteria("Name").IsNull(), []),
                ("is-not-null", new Criteria("Name").IsNotNull(), ids)
            })
            {
                var actual = await List(unit, new ListRequest { Criteria = domain & clause });
                var passed = actual.Ids.Order().SequenceEqual(expected.Order());
                nullPassed &= passed;
                nulls.Add(new { label, expected, actual, passed });
            }
            foreach (var (label, value) in new (string, object?)[] { ("null-filter", null), ("empty-string-filter", ""), ("empty-array-filter", Array.Empty<string>()) })
            {
                var actual = await List(unit, new ListRequest { Criteria = domain, EqualityFilter = new() { ["Name"] = value } });
                var passed = actual.Ids.Order().SequenceEqual(ids.Order());
                nullPassed &= passed;
                nulls.Add(new { label, actual, passed });
            }
            var emptyIn = await Observe(() => List(unit, new ListRequest { Criteria = domain &
                new BinaryCriteria(new Criteria("Name"), CriteriaOperator.In, new ValueCriteria(Array.Empty<string>())) }));
            var emptyNotIn = await Observe(() => List(unit, new ListRequest { Criteria = domain &
                new BinaryCriteria(new Criteria("Name"), CriteriaOperator.NotIn, new ValueCriteria(Array.Empty<string>())) }));
            var referenceEmptyIn = await Observe(() => NativeReference(new ListRequest { Criteria = domain &
                new BinaryCriteria(new Criteria("Name"), CriteriaOperator.In, new ValueCriteria(Array.Empty<string>())) }));
            var referenceEmptyNotIn = await Observe(() => NativeReference(new ListRequest { Criteria = domain &
                new BinaryCriteria(new Criteria("Name"), CriteriaOperator.NotIn, new ValueCriteria(Array.Empty<string>())) }));
            Check("null-and-empty-array", nullPassed && SameNativeOutcome(referenceEmptyIn, emptyIn) && SameNativeOutcome(referenceEmptyNotIn, emptyNotIn),
                "SQL three-valued NULL behavior; native empty EqualityFilter is ignored; raw empty IN/NOT IN preserves the separately observed native outcome",
                new { nulls, nativeEmptyIn, nativeEmptyNotIn, referenceEmptyIn, referenceEmptyNotIn, emptyIn, emptyNotIn });

            await InvalidCriteria(ids);
            var upperField = await Observe(() => List(unit, new ListRequest { Criteria = domain &
                (new UpperFunctionCriteria(new Criteria("Name")) == new ValueCriteria("FILTER EA")) }, capture: true));
            var upperValue = await Observe(() => List(unit, new ListRequest { Criteria = domain &
                (new Criteria("Name") == new UpperFunctionCriteria(new ValueCriteria("filter ea"))) }, capture: true));
            receipt.Facts["explicitNameTransforms"] = new { nativeUpperField, upperField, upperValue };
            receipt.Save();
            var nativeUpperSql = upperField.Value is { Query: { } fieldQuery } fieldResult &&
                upperValue.Value is { Query: { } valueQuery } valueResult && fieldResult.Ids.SequenceEqual(new[] { ea }) && valueResult.Ids.Length == 0 &&
                new[] { fieldQuery, valueQuery }.All(query => query.Sql.Contains("UPPER(", StringComparison.Ordinal) &&
                    !query.Sql.Contains("CatalogNameKey", StringComparison.Ordinal)) &&
                fieldQuery.Parameters.Any(x => x.Value == "FILTER EA") && valueQuery.Parameters.Any(x => x.Value == "filter ea");
            Check("explicit-transform-native", nativeUpperSql,
                "Explicit UPPER remains a native case transformation, not the canonical Name key; both field and bound-value forms retain valid mapped SQL",
                new { nativeUpperField, upperField, upperValue });

            using var connection = Connection();
            var equals = await new SearchModeHandler(context, SearchType.Equals).ListAsync(connection,
                new ListRequest { Criteria = domain, ContainsField = "Name", ContainsText = "FILTER STRASSE", Sort = [new("Id")] }, token);
            Check("equals-quick-search", equals.Entities.Select(x => x.Id!.Value).SequenceEqual(new[] { sharp }),
                "Server-selected Name Equals uses the same canonical key without changing the production Contains default", equals.Entities.Select(ToNamed).ToArray());
        }

        private async Task InvalidCriteria(int[] ids)
        {
            var unit = Catalog("UnitMeasure");
            List<object> rejected = [];
            var passed = true;
            foreach (var (label, criteria, code, arguments) in new (string, BaseCriteria, string, string?)[]
            {
                ("unknown", new Criteria("MissingName") == new ValueCriteria("ea"), "InvalidCriteriaField", "MissingName"),
                ("alias", new Criteria("T0.Name") == new ValueCriteria("ea"), "InvalidCriteriaField", null),
                ("sql", new Criteria("Name); DROP TABLE UnitMeasure;--") == new ValueCriteria("ea"), "InvalidCriteriaField", null),
                // In<T> unwraps a lone criteria or enumerable; preserve these value-array nodes explicitly.
                ("nested-criteria-value", new BinaryCriteria(new Criteria("Name"), CriteriaOperator.In,
                    new ValueCriteria(new object[] { new Criteria("Name") })), "UnsupportedCriteriaType", null),
                ("nested-array-criteria", new BinaryCriteria(new Criteria("Name"), CriteriaOperator.In,
                    new ValueCriteria(new object[] { new object[] { new Criteria("Name") } })), "UnsupportedCriteriaType", null),
                ("parameter", new Criteria("Name") == new ParamCriteria("@unbound"), "UnsupportedCriteriaType", null),
                ("upper-alias", new UpperFunctionCriteria(new Criteria("T0.Name")) == new ValueCriteria("EA"), "InvalidCriteriaField", null),
                ("upper-unknown", new UpperFunctionCriteria(new Criteria("MissingName")) == new ValueCriteria("EA"), "InvalidCriteriaField", "MissingName"),
                ("upper-sql", new UpperFunctionCriteria(new Criteria("Name); DROP TABLE UnitMeasure;--")) == new ValueCriteria("EA"), "InvalidCriteriaField", null),
                ("upper-nested-value", new UpperFunctionCriteria(new ValueCriteria(new object[] { new Criteria("Name") })) == new ValueCriteria("EA"), "UnsupportedCriteriaType", null),
                ("upper-nested-function", new UpperFunctionCriteria(new UpperFunctionCriteria(new Criteria("Name"))) == new ValueCriteria("EA"), "UnsupportedCriteriaType", null),
                ("upper-nonstring-value", new UpperFunctionCriteria(new ValueCriteria(7)) == new ValueCriteria("EA"), "UnsupportedCriteriaType", null)
            })
            {
                var input = InputShape(criteria);
                var actual = await Observe(() => List(unit, new ListRequest { Criteria = Domain(ids) & criteria }));
                var correct = actual.Error?.Code == code && actual.Error.Arguments == arguments;
                passed &= correct;
                rejected.Add(new { label, input, code, arguments, actual, correct });
            }
            var tax = Catalog("Tax");
            var hiddenCriteria = await Observe(() => List(tax, new ListRequest { Criteria = new Criteria("Percentage") == new ValueCriteria(7m) }));
            var hiddenUpper = await Observe(() => List(tax, new ListRequest { Criteria = new UpperFunctionCriteria(new Criteria("Percentage")) == new ValueCriteria("7") }));
            var hiddenEquality = await Observe(() => List(tax, new ListRequest { EqualityFilter = new() { ["Percentage"] = 7m } }));
            Outcome<NamedList> deniedNameCriteria;
            Outcome<NamedList> deniedNameEquality;
            Outcome<NamedList> deniedNameUpper;
            using (var connection = Connection())
            {
                deniedNameCriteria = await Observe(async () => From(await new DeniedNameHandler(context).ListAsync(connection,
                    new ListRequest { Criteria = new Criteria("Name") == new ValueCriteria("filter ea") }, token)));
                deniedNameEquality = await Observe(async () => From(await new DeniedNameHandler(context).ListAsync(connection,
                    new ListRequest { EqualityFilter = new() { ["Name"] = "filter ea" } }, token)));
                deniedNameUpper = await Observe(async () => From(await new DeniedNameHandler(context).ListAsync(connection,
                    new ListRequest { Criteria = new UpperFunctionCriteria(new Criteria("Name")) == new ValueCriteria("FILTER EA") }, token)));
            }
            var nonName = await List(unit, new ListRequest { Criteria = new Criteria("Id") == new ValueCriteria(ids[0].ToString(CultureInfo.InvariantCulture)) });
            Check("unreadable-field-rejected", passed && hiddenCriteria.Error?.Code == "CantFilterField" && hiddenCriteria.Error.Arguments == "Percentage" &&
                hiddenUpper.Error?.Code == "CantFilterField" && hiddenUpper.Error.Arguments == "Percentage" &&
                hiddenEquality.Error?.Type == typeof(ArgumentOutOfRangeException).FullName && deniedNameCriteria.Error?.Code == "CantFilterField" &&
                deniedNameUpper.Error?.Code == "CantFilterField" && deniedNameUpper.Error.Arguments == "Name" &&
                deniedNameEquality.Error?.Type == typeof(ArgumentOutOfRangeException).FullName && nonName.Ids.SequenceEqual(new[] { ids[0] }),
                "Original field syntax, nested-value safety, real nonfilterable Tax field, handler filter policy and non-Name native conversion stay enforced",
                new { rejected, hiddenCriteria, hiddenUpper, hiddenEquality, deniedNameCriteria, deniedNameEquality, deniedNameUpper, nonName });
        }

        public async Task WarehouseComposition()
        {
            var warehouse = Catalog("Warehouse");
            var visibleName = "Scope Name \u1EAF";
            var hiddenName = "Scope Name hidden EA";
            var visible = await Create(warehouse, visibleName);
            var hidden = await Create(warehouse, hiddenName);
            var specific = await CreateActor("pg_names_specific");
            await Sql("INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"WarehouseId\",\"AllWarehouses\") VALUES (@user,@warehouse,false)",
                P("user", specific.Id), P("warehouse", visible));
            var restricted = Context(specific);
            var visibleResult = await List(warehouse, new ListRequest { EqualityFilter = new() { ["Name"] = "scope name a\u0306\u0301" } }, requestContext: restricted);
            var hiddenResult = await List(warehouse, new ListRequest { Criteria = new Criteria("Name") == new ValueCriteria("scope name hidden ea") }, requestContext: restricted);
            var bothResult = await List(warehouse, new ListRequest { Criteria = new Criteria("Name").In(new[] { "scope name a\u0306\u0301", "scope name hidden ea" }), ColumnSelection = ColumnSelection.Lookup }, requestContext: restricted);
            var forbiddenRetrieve = await Observe(() => Retrieve(warehouse, hidden, restricted));
            var before = await Snapshot("Warehouse");
            var duplicate = await Rejected(warehouse, "scope name hidden ea", visible, restricted);
            var after = await Snapshot("Warehouse");
            Check("warehouse-scope-composition", visibleResult.Ids.SequenceEqual(new[] { visible }) && hiddenResult.Ids.Length == 0 &&
                bothResult.Ids.SequenceEqual(new[] { visible }) && forbiddenRetrieve.Error?.Code == "EntityNotFound" && duplicate.Precheck && before == after,
                "Exact Name predicates intersect native scope; hidden Id retrieval stays denied; global Name uniqueness still sees the hidden warehouse",
                new { visible, hidden, specific.Id, visibleResult, hiddenResult, bothResult, forbiddenRetrieve, duplicate, before, after });
        }

        public async Task SearchAndLiterals()
        {
            var unit = Catalog("UnitMeasure");
            var names = new[] { "Search A%B", "Search A_B", "Search A\\B", "Search A!B", "Search A[B", "Search AxB", "Search Alpha", "Search \u00C1lpha", "Search O'EA" };
            var ids = new int[names.Length];
            for (var index = 0; index < names.Length; index++) ids[index] = await Create(unit, names[index]);
            var domain = Domain(ids);
            var backslashNames = new[] { "Slash \\A", "Slash \\\\A", "Slash \\%A", "Slash \\_A", "Slash \\!A", "Slash \\[A",
                "Slash \\\\%_!A", "Slash Tail\\", "Slash XA", "Slash %_!A", "Slash TailX", "Slash !\\A" };
            var backslashIds = new int[backslashNames.Length];
            for (var index = 0; index < backslashNames.Length; index++) backslashIds[index] = await Create(unit, backslashNames[index]);
            var backslashDomain = Domain(backslashIds);
            static bool LiteralSearch(NamedList actual, string input, int[] expected) => actual.Ids.SequenceEqual(expected) &&
                actual.TotalCount == expected.Length && actual.Query is { } query && query.Sql.Contains("ESCAPE '!'", StringComparison.Ordinal) &&
                query.Sql.Contains("UPPER(", StringComparison.Ordinal) && !query.Sql.Contains("CatalogNameKey", StringComparison.Ordinal) &&
                !query.Sql.Contains(input, StringComparison.Ordinal) && query.Parameters.Count(x => x.Type == typeof(string).FullName) == 1;
            async Task<NamedList> StartsWith(string input)
            {
                using var read = Connection();
                var request = new ListRequest { Criteria = backslashDomain, ContainsField = "Name", ContainsText = input, Sort = [new("Id")] };
                var actual = From(await new SearchModeHandler(context, SearchType.StartsWith).ListAsync(read, request, token));
                var query = await ((IListQueryCaptureAsync)new SearchModeHandler(context, SearchType.StartsWith)).CaptureQueryAsync(read, request, token);
                var sql = query.ToString();
                var parameters = query.Params?.Select(x => new BoundParameter(x.Key, x.Value?.GetType().FullName,
                    Convert.ToString(x.Value, CultureInfo.InvariantCulture))).ToArray() ?? [];
                return actual with { Query = new(sql, parameters) };
            }
            var contains = await List(unit, new ListRequest { Criteria = domain, ContainsField = "Name", ContainsText = "search al" });
            Check("native-contains", contains.Ids.SequenceEqual(new[] { ids[6] }), "Native case-insensitive Contains keeps accents distinct in this server query", contains);
            using var connection = Connection();
            var starts = From(await new SearchModeHandler(context, SearchType.StartsWith).ListAsync(connection,
                new ListRequest { Criteria = domain, ContainsField = "Name", ContainsText = "search a", Sort = [new("Id")] }, token));
            List<object> backslashStarts = [];
            var startsPassed = true;
            foreach (var (input, indices) in new (string, int[])[]
            {
                ("slash \\", [0, 1, 2, 3, 4, 5, 6]), ("slash \\\\", [1, 6]), ("slash \\%", [2]),
                ("slash \\_", [3]), ("slash \\!", [4]), ("slash \\[", [5]), ("slash \\\\%_!", [6]),
                ("slash tail\\", [7]), ("slash !\\", [11])
            })
            {
                var expected = indices.Select(index => backslashIds[index]).ToArray();
                var actual = await StartsWith(input);
                var correct = LiteralSearch(actual, input, expected);
                startsPassed &= correct;
                backslashStarts.Add(new { input, expected, names = indices.Select(index => backslashNames[index]).ToArray(), actual, correct });
            }
            Check("native-startswith", starts.Ids.SequenceEqual(ids.Take(7)) && startsPassed && backslashStarts.Count == 9,
                "Native StartsWith preserves literal backslashes, repeats and combinations with wildcard/escape characters", new { starts, backslashStarts });
            var like = await List(unit, new ListRequest { Criteria = domain & new Criteria("Name").Like("search a%b") }, capture: true);
            var rawBackslashLike = await List(unit, new ListRequest { Criteria = backslashDomain & new Criteria("Name").Like("slash \\\\a") }, capture: true);
            Check("native-like", like.Ids.SequenceEqual(ids.Take(6)) && rawBackslashLike.Ids.SequenceEqual(new[] { backslashIds[0] }),
                "Explicit LIKE patterns retain native wildcard and backslash-escape semantics without exact-key rewriting", new { like, rawBackslashLike });
            List<object> literals = [];
            var literalPassed = true;
            foreach (var (text, index) in new[] { ("%", 0), ("_", 1), ("\\", 2), ("!", 3), ("[", 4), ("O'EA", 8) })
            {
                var actual = await List(unit, new ListRequest { Criteria = domain, ContainsField = "Name", ContainsText = text }, capture: true);
                var correct = actual.Ids.SequenceEqual(new[] { ids[index] });
                literalPassed &= correct;
                literals.Add(new { text, expected = ids[index], actual, correct });
            }
            List<object> backslashContains = [];
            foreach (var (input, indices) in new (string, int[])[]
            {
                ("\\", [0, 1, 2, 3, 4, 5, 6, 7, 11]), ("\\\\", [1, 6]), ("\\%", [2, 6]),
                ("\\_", [3]), ("\\!", [4]), ("\\[", [5]), ("\\\\%_!", [6]), ("tail\\", [7]), ("!\\", [11])
            })
            {
                var expected = indices.Select(index => backslashIds[index]).ToArray();
                var actual = await List(unit, new ListRequest { Criteria = backslashDomain, ContainsField = "Name", ContainsText = input }, capture: true);
                var correct = LiteralSearch(actual, input, expected);
                literalPassed &= correct;
                backslashContains.Add(new { input, expected, names = indices.Select(index => backslashNames[index]).ToArray(), actual, correct });
            }
            var escapedLike = await List(unit, new ListRequest { Criteria = domain & new Criteria("Name").LikeEscaped("search a!%b") }, capture: true);
            Check("literal-wildcards-and-escape", literalPassed && backslashContains.Count == 9 && escapedLike.Ids.SequenceEqual(new[] { ids[0] }),
                "Literal Contains and explicit ESCAPE preserve %, _, backslashes, repeats, combinations, brackets and apostrophes",
                new { literals, backslashContains, escapedLike });

            List<object> bound = [];
            var boundPassed = true;
            foreach (var (stored, value) in new[] { ("Bound O'EA", "bound o'ea"), ("Bound A%B", "bound a%b"), ("Bound A_B", "bound a_b"),
                ("Bound A\\B", "bound a\\b"), ("Bound x'); DROP TABLE UnitMeasure;--", "bound x'); DROP TABLE UnitMeasure;--") })
            {
                var id = await Create(unit, stored);
                var before = await Snapshot("UnitMeasure");
                var actual = await List(unit, new ListRequest { Criteria = new Criteria("Name") == new ValueCriteria(value) }, capture: true);
                var array = await List(unit, new ListRequest { Criteria = new Criteria("Name").In(new[] { value, "Absent bound item" }) }, capture: true);
                var after = await Snapshot("UnitMeasure");
                var correct = actual.Ids.SequenceEqual(new[] { id }) && array.Ids.SequenceEqual(new[] { id }) &&
                    actual.Query != null && array.Query != null && !actual.Query.Sql.Contains(value, StringComparison.Ordinal) &&
                    !array.Query.Sql.Contains(value, StringComparison.Ordinal) && actual.Query.Parameters.Any(x => x.Value == value) &&
                    array.Query.Parameters.Any(x => x.Value == value) && before == after;
                boundPassed &= correct;
                bound.Add(new { id, stored, value, actual, array, before, after, correct });
            }
            Check("literal-bound-values", bound.Count == 5 && boundPassed,
                "Each scalar/list literal remains a native bound value; actual results and independent row snapshots exclude SQL interpolation effects", bound);
        }

        public async Task LookupAndRetrieve()
        {
            foreach (var catalog in catalogs)
            {
                var plain = "Lookup " + catalog.Table + " a";
                var accent = "Lookup " + catalog.Table + " \u00E1";
                lookupPairs[catalog.Table] = (await Create(catalog, plain), await Create(catalog, accent), plain, accent);
            }
            var permissions = new ExplicitPermissions(Permissions);
            var scripts = new DynamicScriptManager(services.GetRequiredService<ITwoLevelCache>(), permissions, services.GetRequiredService<ITextLocalizer>());
            LookupScriptRegistration.RegisterLookupScripts(scripts, new LookupTypes(), services);
            List<object> lookups = [];
            var idsPassed = true;
            var namesPassed = true;
            foreach (var catalog in catalogs)
            {
                var pair = lookupPairs[catalog.Table];
                NamedRow[] selected;
                string transport;
                if (catalog.Table is "Warehouse" or "Tax")
                {
                    selected = (await List(catalog, new ListRequest { ColumnSelection = ColumnSelection.Lookup,
                        Criteria = Domain([pair.Plain, pair.Accent]) })).Rows;
                    transport = "Existing native List with ColumnSelection.Lookup";
                }
                else
                {
                    var key = "Lookup.MasterData." + catalog.Table;
                    using var document = JsonDocument.Parse(scripts.ReadScriptContent(key, json: true)!.Content);
                    selected = Property(document.RootElement, "items").EnumerateArray()
                        .Select(x => new NamedRow(Property(x, "Id").GetInt32(), Property(x, "Name").GetString()!, null))
                        .Where(x => x.Id == pair.Plain || x.Id == pair.Accent).ToArray();
                    transport = key;
                }
                var correctIds = selected.Length == 2 && selected.Select(x => x.Id).Order().SequenceEqual(new[] { pair.Plain, pair.Accent }.Order()) && pair.Plain != pair.Accent;
                var correctNames = selected.SingleOrDefault(x => x.Id == pair.Plain)?.Name == pair.PlainName && selected.SingleOrDefault(x => x.Id == pair.Accent)?.Name == pair.AccentName;
                idsPassed &= correctIds;
                namesPassed &= correctNames;
                lookups.Add(new { table = catalog.Table, pair.Plain, pair.Accent, pair.PlainName, pair.AccentName, transport, selected, correctIds, correctNames });
            }
            Check("lookup-distinct-ids", lookups.Count == 8 && idsPassed,
                "Existing native lookup/service-selection payloads retain both accent-distinct Ids; no browser selection claim", lookups);
            Check("lookup-correct-spelling", namesPassed, "Every native lookup Id retains its own stored display spelling", lookups);
            List<object> retrieved = [];
            var retrievedPassed = true;
            foreach (var catalog in catalogs)
            {
                var pair = lookupPairs[catalog.Table];
                var plain = await Retrieve(catalog, pair.Plain);
                var accent = await Retrieve(catalog, pair.Accent);
                var correct = plain.Id == pair.Plain && plain.Name == pair.PlainName && accent.Id == pair.Accent && accent.Name == pair.AccentName &&
                    (catalog.Table != "Tax" || plain.DecimalText == TaxValue && accent.DecimalText == TaxValue);
                retrievedPassed &= correct;
                retrieved.Add(new { table = catalog.Table, plain, accent, correct });
            }
            Check("retrieve-by-id", retrievedPassed && taxProjections.Count == 4 && taxProjections.All(x => x.Passed),
                "Actual native Id retrieval preserves Name; Tax List/Retrieve exposes the four independent exact decimal literals through its PostgreSQL projection",
                new { retrieved, taxProjectionPrerequisite = taxProjections });
        }

        public async Task OrderedPagination()
        {
            List<object> observations = [];
            var passed = true;
            foreach (var catalog in catalogs)
            {
                var pair = lookupPairs[catalog.Table];
                var ids = new[] { pair.Plain, pair.Accent, entryIds[catalog.Table] };
                var expected = (int[])(await Row("SELECT ARRAY(SELECT \"Id\" FROM " + Table(catalog.Table) + " WHERE \"Id\"=ANY(@ids) ORDER BY \"Name\",\"Id\")", P("ids", ids)))[0]!;
                List<int> actualIds = [];
                List<NamedList> pages = [];
                for (var skip = 0; skip < ids.Length; skip += 2)
                {
                    var page = await List(catalog, new ListRequest { Criteria = Domain(ids), Sort = [new("Name"), new("Id")], Skip = skip, Take = 2 });
                    actualIds.AddRange(page.Ids);
                    pages.Add(page);
                }
                var correct = actualIds.SequenceEqual(expected) && pages.All(x => x.TotalCount == 3) && actualIds.Distinct().Count() == 3;
                passed &= correct;
                observations.Add(new { table = catalog.Table, expected, pages, actualIds, correct });
            }
            Check("ordered-pagination", observations.Count == 8 && passed,
                "Explicit raw Name/Id native pagination equals an independent database ORDER BY for the same permitted Ids; no cross-provider linguistic order claim", observations);
        }

        private Catalog Catalog(string table) => catalogs.Single(x => x.Table == table);
        private IRequestContext Context(Actor value) => new DefaultRequestContext(services.GetRequiredService<IBehaviorProvider>(),
            services.GetRequiredService<ITwoLevelCache>(), services.GetRequiredService<ITextLocalizer>(), new ExplicitPermissions(Permissions), new ActorAccessor(value),
            services.GetService<IOptions<RequestHandlerSettings>>(), new DefaultServiceProviderAccessor(services));
        private IDbConnection Connection()
        {
            var connection = connections.NewByKey("Default");
            connection.SetCommandTimeout(15);
            return connection;
        }
        private async Task<Actor> CreateActor(string name)
        {
            var row = await Row("""
                INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                SELECT @name,@name,'site','fixture','fixture',TIMESTAMP '2020-01-02',"UserId",1,@normalized
                FROM dbo."Users" WHERE "Username"='admin' RETURNING "UserId"
                """, P("name", name), P("normalized", name.ToUpperInvariant()));
            return new((int)row[0]!, name);
        }
        private async Task<int> Create(Catalog catalog, string name)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var id = await catalog.Create(context, work, name, token);
            work.Commit();
            return id;
        }
        private async Task Update(Catalog catalog, int id, string name)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            await catalog.Update(context, work, id, name, token);
            work.Commit();
        }
        private async Task<NamedList> List(Catalog catalog, ListRequest request, bool capture = false, IRequestContext? requestContext = null)
        {
            request.Sort ??= [new("Id")];
            using var connection = Connection();
            return await catalog.List(requestContext ?? context, connection, request, capture, token);
        }
        private async Task<NamedRow> Retrieve(Catalog catalog, int id, IRequestContext? requestContext = null)
        {
            using var connection = Connection();
            return await catalog.Retrieve(requestContext ?? context, connection, id, token);
        }
        private async Task<NamedList> NativeReference(ListRequest request)
        {
            using var connection = Connection();
            request.Sort ??= [new("Id")];
            return From(await new ListRequestHandlerAsync<UnitMeasureRow, ListRequest, ListResponse<UnitMeasureRow>>(context).ListAsync(connection, request, token));
        }
        private async Task<RejectedSave> Rejected(Catalog catalog, string name, int? id = null, IRequestContext? requestContext = null)
        {
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            NativeError? error = null;
            NativeError? probeError = null;
            try
            {
                if (id.HasValue) await catalog.Update(requestContext ?? context, work, id.Value, name, token);
                else await catalog.Create(requestContext ?? context, work, name, token);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { error = Error(ex); }
            var usable = false;
            try { usable = Scalar(connection, "SELECT 1") is 1; }
            catch (Exception ex) when (ex is not OperationCanceledException) { probeError = Error(ex); }
            return new(error, usable, probeError);
        }
        private RejectedSave RejectedSync(string name, int? id = null)
        {
            token.ThrowIfCancellationRequested();
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            var handler = new SaveRequestHandler<UnitMeasureRow>(context);
            var request = new SaveRequest<UnitMeasureRow> { Entity = new UnitMeasureRow { Name = name }, EntityId = id };
            NativeError? error = null;
            NativeError? probeError = null;
            try
            {
                if (id.HasValue) handler.Update(work, request);
                else handler.Create(work, request);
            }
            catch (Exception ex) when (ex is not OperationCanceledException) { error = Error(ex); }
            var usable = false;
            try { usable = Scalar(connection, "SELECT 1") is 1; }
            catch (Exception ex) when (ex is not OperationCanceledException) { probeError = Error(ex); }
            return new(error, usable, probeError);
        }
        private void UpdateSync(int id, string name)
        {
            token.ThrowIfCancellationRequested();
            using var connection = Connection();
            using var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted);
            new SaveRequestHandler<UnitMeasureRow>(context).Update(work,
                new SaveRequest<UnitMeasureRow> { EntityId = id, Entity = new UnitMeasureRow { Name = name } });
            work.Commit();
        }
        private async Task<NativeError?> DirectRejected(string table, string name, int? id = null)
        {
            await using var connection = await database.Open(token);
            await using var work = await connection.BeginTransactionAsync(token);
            try
            {
                var sql = id.HasValue ? "UPDATE " + Table(table) + " SET \"Name\"=@name WHERE \"Id\"=@id" :
                    "INSERT INTO " + Table(table) + " (\"Name\"" + (table == "Tax" ? ",\"Percentage\"" : "") + ") VALUES (@name" + (table == "Tax" ? ",7.125001" : "") + ")";
                await PostgresDatabase.Execute(connection, sql, token, id.HasValue ? [P("name", name), P("id", id.Value)] : [P("name", name)]);
                return null;
            }
            catch (PostgresException ex) { return Error(ex); }
        }
        private async Task<int> Insert(string table, string name, string percentage = TaxValue)
        {
            var sql = "INSERT INTO " + Table(table) + " (\"Name\"" + (table == "Tax" ? ",\"Percentage\"" : "") + ") VALUES (@name" +
                (table == "Tax" ? ",@percentage" : "") + ") RETURNING \"Id\"";
            var parameters = table == "Tax" ? new[] { P("name", name), P("percentage", decimal.Parse(percentage, CultureInfo.InvariantCulture)) } : [P("name", name)];
            return (int)(await Row(sql, parameters))[0]!;
        }
        private async Task<string> StoredName(string table, int id) => (string)(await Row("SELECT \"Name\" FROM " + Table(table) + " WHERE \"Id\"=@id", P("id", id)))[0]!;
        private async Task<string> Snapshot(string table) => (string)(await Row("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY t.\"Id\")::text,'[]') FROM " + Table(table) + " AS t"))[0]!;
        private Task<object?[]> Row(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Row(observer, sql, token, parameters);
        private Task<int> Sql(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Execute(observer, sql, token, parameters);
        private void Check(string id, bool passed, object expected, object actual) => receipt.Check("PG02-09", id, passed, expected, actual);
    }

    private abstract class Catalog(string table)
    {
        public string Table { get; } = table;
        public abstract Task<int> Create(IRequestContext context, IUnitOfWork work, string name, CancellationToken token);
        public abstract Task Update(IRequestContext context, IUnitOfWork work, int id, string name, CancellationToken token);
        public abstract Task<NamedList> List(IRequestContext context, IDbConnection connection, ListRequest request, bool capture, CancellationToken token);
        public abstract Task<NamedRow> Retrieve(IRequestContext context, IDbConnection connection, int id, CancellationToken token);
    }
    private sealed class Catalog<TRow>(string table,
        Func<IRequestContext, ISaveHandlerAsync<TRow, SaveRequest<TRow>, SaveResponse>> save,
        Func<IRequestContext, IListHandlerAsync<TRow, ListRequest, ListResponse<TRow>>> list,
        Func<IRequestContext, IRetrieveHandlerAsync<TRow, RetrieveRequest, RetrieveResponse<TRow>>> retrieve) : Catalog(table)
        where TRow : class, IRow, IIdRow, INameRow, new()
    {
        private static TRow Entity(string name, bool create)
        {
            var row = new TRow();
            ((StringField)row.NameField!)[row] = name;
            if (create && row is TaxRow tax) tax.PercentageText = TaxValue;
            return row;
        }
        public override async Task<int> Create(IRequestContext context, IUnitOfWork work, string name, CancellationToken token) =>
            Convert.ToInt32((await save(context).CreateAsync(work, new SaveRequest<TRow> { Entity = Entity(name, true) }, token)).EntityId, CultureInfo.InvariantCulture);
        public override async Task Update(IRequestContext context, IUnitOfWork work, int id, string name, CancellationToken token) =>
            await save(context).UpdateAsync(work, new SaveRequest<TRow> { EntityId = id, Entity = Entity(name, false) }, token);
        public override async Task<NamedList> List(IRequestContext context, IDbConnection connection, ListRequest request, bool capture, CancellationToken token)
        {
            var actual = From(await list(context).ListAsync(connection, request, token));
            if (!capture) return actual;
            var query = await ((IListQueryCaptureAsync)list(context)).CaptureQueryAsync(connection, request, token);
            var sql = query.ToString();
            var parameters = query.Params?.Select(x => new BoundParameter(x.Key, x.Value?.GetType().FullName, Convert.ToString(x.Value, CultureInfo.InvariantCulture))).ToArray() ?? [];
            return actual with { Query = new(sql, parameters) };
        }
        public override async Task<NamedRow> Retrieve(IRequestContext context, IDbConnection connection, int id, CancellationToken token)
        {
            var response = await retrieve(context).RetrieveAsync(connection, new RetrieveRequest { EntityId = id }, token);
            return ToNamed(response.Entity ?? throw new InvalidOperationException($"Native {Table} Retrieve returned no entity for Id {id}."));
        }
    }
    private sealed class SearchModeHandler(IRequestContext context, SearchType mode) : UnitMeasureListHandler(context)
    {
        protected override void AddFieldContainsCriteria(Field field, string text, long? id, SearchType searchType,
            bool numericOnly, ref BaseCriteria criteria, ref bool orFalse) =>
            base.AddFieldContainsCriteria(field, text, id, ReferenceEquals(field, UnitMeasureRow.Fields.Name) ? mode : searchType, numericOnly, ref criteria, ref orFalse);
    }
    private sealed class DeniedNameHandler(IRequestContext context) : UnitMeasureListHandler(context)
    {
        protected override bool AllowFilterField(Field field) => !ReferenceEquals(field, UnitMeasureRow.Fields.Name) && base.AllowFilterField(field);
    }
    private sealed class ExplicitPermissions(IEnumerable<string> keys) : IPermissionService
    {
        private readonly HashSet<string> allowed = new(keys, StringComparer.Ordinal);
        public bool HasPermission(string permission) => allowed.Contains(permission);
    }
    private sealed class ActorAccessor(Actor actor) : IUserAccessor
    {
        public ClaimsPrincipal User { get; } = new(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, actor.Id.ToString(CultureInfo.InvariantCulture)),
            new Claim(ClaimTypes.Name, actor.Name)], "PostgresNamesFixture"));
    }
    private sealed class LookupTypes : ITypeSource
    {
        private static readonly Type[] Types = [typeof(UnitMeasureRow), typeof(ProductGroupRow), typeof(CustomerGroupRow), typeof(CustomerCategoryRow), typeof(VendorGroupRow), typeof(VendorCategoryRow)];
        public IEnumerable<Attribute> GetAssemblyAttributes(Type attributeType) => [];
        public IEnumerable<Type> GetTypes() => Types;
        public IEnumerable<Type> GetTypesWithAttribute(Type attributeType) => Types.Where(type => type.IsDefined(attributeType, true));
        public IEnumerable<Type> GetTypesWithInterface(Type interfaceType) => Types.Where(interfaceType.IsAssignableFrom);
    }
    private static NamedRow ToNamed(IRow row) => new(Convert.ToInt32(row.GetIdField().AsSqlValue(row), CultureInfo.InvariantCulture),
        (string)row.NameField!.AsSqlValue(row)!, row is TaxRow tax && row.IsAssigned(TaxRow.Fields.PercentageText) ? tax.PercentageText : null);
    private static NamedList From<TRow>(ListResponse<TRow> response) where TRow : class, IRow =>
        new(response.Entities.Select(ToNamed).ToArray(), response.TotalCount);
    private static BaseCriteria Domain(int[] ids) => new Criteria("Id").In(ids);
    private static ListRequest ByIds(int[] ids) => new() { Criteria = Domain(ids), Sort = [new("Id")] };
    private static NpgsqlParameter P(string name, object value) => PostgresDatabase.P(name, value);
    private static string Table(string name) => CatalogContract.NamedTables.Contains(name, StringComparer.Ordinal) ? "dbo.\"" + name + "\"" : throw new InvalidOperationException("Table is outside the fixed Name vector.");
    private static object? Scalar(IDbConnection connection, string sql) => SqlHelper.ExecuteScalar(connection, sql);
    private static int Backend(IDbConnection connection) => Convert.ToInt32(Scalar(connection, "SELECT pg_backend_pid()"), CultureInfo.InvariantCulture);
    private static JsonElement Property(JsonElement element, string name) => element.EnumerateObject().Single(x => string.Equals(x.Name, name, StringComparison.OrdinalIgnoreCase)).Value;
    private static object InputShape(object? value) => value switch
    {
        BinaryCriteria binary => new { type = nameof(BinaryCriteria), operation = binary.Operator.ToString(),
            left = InputShape(binary.LeftOperand), right = InputShape(binary.RightOperand) },
        ValueCriteria literal => new { type = nameof(ValueCriteria), value = InputShape(literal.Value) },
        FunctionCallCriteria function => new { type = function.GetType().Name, arguments = function.Arguments.Select(InputShape).ToArray() },
        Criteria field => new { type = nameof(Criteria), field.Expression },
        System.Collections.IEnumerable items when value is not string => new { type = value.GetType().FullName,
            items = items.Cast<object?>().Select(InputShape).ToArray() },
        _ => new { type = value?.GetType().FullName }
    };
    private static bool SameNativeOutcome(Outcome<NamedList> expected, Outcome<NamedList> actual) =>
        expected.Error is { } error ? actual.Error is { } observed && error.Type == observed.Type && error.Code == observed.Code &&
            error.Arguments == observed.Arguments && error.SqlState == observed.SqlState :
        expected.Value is { } value && actual.Value is { } selected && value.Ids.SequenceEqual(selected.Ids) && value.TotalCount == selected.TotalCount;
    private static async Task<Outcome<T>> Observe<T>(Func<Task<T>> run) where T : class
    {
        try { return new(await run(), null); }
        catch (Exception ex) when (ex is not OperationCanceledException) { return new(null, Error(ex)); }
    }
    private static NativeError Error(Exception exception)
    {
        var validation = exception as ValidationError;
        PostgresException? postgres = null;
        for (Exception? current = exception; current != null; current = current.InnerException)
            if (current is PostgresException provider) { postgres = provider; break; }
        return new(exception.GetType().FullName!, validation?.ErrorCode, validation?.Arguments, exception.Message,
            postgres?.SqlState, postgres?.ConstraintName, Receipt.Failure.From(exception));
    }
    private sealed record Actor(int Id, string Name);
    private sealed record NamedRow(int Id, string Name, string? DecimalText);
    private sealed record NamedList(NamedRow[] Rows, int TotalCount, QueryEvidence? Query = null)
    {
        public int[] Ids => Rows.Select(x => x.Id).ToArray();
    }
    private sealed record BoundParameter(string Name, string? Type, string? Value);
    private sealed record QueryEvidence(string Sql, BoundParameter[] Parameters);
    private sealed record Outcome<T>(T? Value, NativeError? Error) where T : class;
    private sealed record NativeError(string Type, string? Code, string? Arguments, string Message, string? SqlState, string? Constraint, Receipt.Failure Cause);
    private sealed record RejectedSave(NativeError? Error, bool TransactionUsable, NativeError? ProbeError)
    {
        public bool Precheck => Error?.Code == "UniqueViolation" && Error.Arguments == "Name" && Error.SqlState == null &&
            Error.Cause.Inner == null && TransactionUsable && ProbeError == null && !string.IsNullOrWhiteSpace(Error.Message);
    }
    private sealed record RaceLoser(NativeError? Error, bool Committed);
    private sealed record RaceResult(string Operation, bool Passed, int Observer, int Holder, int Waiter, bool Blocked, int FirstId, int? SecondId,
        string FirstDurable, string? SecondDurable, long EquivalentCount, RaceLoser Loser);
    private sealed record TaxProjection(int Id, string Name, string Expected, string Storage, Outcome<NamedList> List, Outcome<NamedRow> Retrieve)
    {
        public bool Passed => Storage == Expected && List.Value is { } list && list.Ids.SequenceEqual(new[] { Id }) &&
            list.Rows.Single().Name == Name && list.Rows.Single().DecimalText == Expected && Retrieve.Value is { } row &&
            row.Id == Id && row.Name == Name && row.DecimalText == Expected;
    }
}
