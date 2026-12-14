using System.Data;
using System.Globalization;
using System.Security.Claims;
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
using Serenity.Services;

namespace PostgresFixture;

// Native component/persistence proof. The explicit permission context does not
// replace the separately required authenticated HTTP/capability qualification.
internal static class CatalogCrudCases
{
    private static readonly string[] CrudTables = ["Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory",
        "VendorGroup", "VendorCategory", "Product", "ProductUnitConversion", "Customer", "CustomerContact", "Vendor", "VendorContact", "Tax", "UserWarehouseGrant"];
    private static readonly string[] ProductLiterals = ["0.000000", "0.000001", "9999999999999.123456", "9999999999999.999999"];
    private static readonly string[] FactorLiterals = ["0.000000001", "12.345678901", "9999999999.999999999"];
    private static readonly string[] TaxLiterals = ["0.000000", "0.000001", "7.125001", "100.000000"];
    private static readonly string[] ProductInvalid = ["0.0000001", "9999999999999.9999991", "10000000000000", "1,25", "-1"];
    private static readonly string[] FactorInvalid = ["0", "0.0000000001", "9999999999.9999999991", "10000000000", "1,25", "-1"];
    private static readonly string[] TaxInvalid = ["0.0000001", "100.000001", "1,25", "-1"];

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var fixture = await CatalogFixture.Create(services, database, receipt, "crud", token);
        var suite = new Suite(fixture);
        await suite.EntryObservations();
        await suite.DecimalProjections();
        await suite.Crud();
    }

    private sealed record ProjectionSeed(string Table, int Id, string Field, string StoredField, string Literal);
    private sealed record ProjectionRead(ProjectionSeed Seed, CatalogFixture.Outcome<CatalogFixture.NativeRow> Retrieve,
        CatalogFixture.Outcome<CatalogFixture.NativeList> List, string Storage, string StorageType)
    {
        public bool Passed => Storage == Seed.Literal && StorageType == typeof(decimal).FullName &&
            Retrieve.Value is { } row && row.Id == Seed.Id && Equals(row.Fields[Seed.Field], Seed.Literal) &&
            List.Value is { TotalCount: 1 } list && list.Rows.Length == 1 && list.Rows[0].Id == row.Id &&
            list.Rows[0].Matches(row.Fields);
    }
    private sealed record CrudState(CatalogFixture.NativeAdapter Adapter, int Id, Dictionary<string, object?> Created,
        Dictionary<string, object?> Updated, object CreateEvidence, object UpdateEvidence, bool Passed);

    private sealed class Suite(CatalogFixture fixture)
    {
        private readonly List<ProjectionSeed> projections = [];
        private readonly List<ProjectionRead> entryReads = [];
        private readonly List<CrudState> completed = [];
        private readonly Dictionary<string, int> ids = new(StringComparer.Ordinal);
        private int projectionBase;
        private int projectionAlternate;
        private int projectionGroup;
        private int targetUser;

        public async Task EntryObservations()
        {
            // Only bootstrap/oracle SQL: none of these setup writes satisfies a
            // native CRUD parent or consumes a business number.
            projectionBase = await fixture.InsertId("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Catalog projection base') RETURNING \"Id\"");
            projectionAlternate = await fixture.InsertId("INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Catalog projection alternate') RETURNING \"Id\"");
            projectionGroup = await fixture.InsertId("INSERT INTO dbo.\"ProductGroup\" (\"Name\") VALUES ('Catalog projection group') RETURNING \"Id\"");
            for (var i = 0; i < ProductLiterals.Length; i++)
            {
                var value = ProductLiterals[i];
                var priceColumn = i == 0 ? "" : ",\"UnitPrice\"";
                var priceValue = i == 0 ? "" : ",@price";
                var id = await fixture.InsertId("INSERT INTO dbo.\"Product\" (\"Number\",\"Name\",\"BaseUnitMeasureId\",\"ProductGroupId\"" + priceColumn + ") " +
                    "VALUES (@number,@name,@unit,@group" + priceValue + ") RETURNING \"Id\"",
                    CatalogFixture.P("number", "PROJECTION-" + i), CatalogFixture.P("name", "Catalog projection " + i),
                    CatalogFixture.P("unit", projectionBase), CatalogFixture.P("group", projectionGroup),
                    CatalogFixture.P("price", decimal.Parse(value, CultureInfo.InvariantCulture)));
                projections.Add(new("Product", id, "UnitPriceText", "UnitPrice", value));
            }
            for (var i = 0; i < FactorLiterals.Length; i++)
            {
                var value = FactorLiterals[i];
                var id = await fixture.InsertId("INSERT INTO dbo.\"ProductUnitConversion\" (\"ProductId\",\"UnitMeasureId\",\"Factor\") VALUES (@product,@unit,@factor) RETURNING \"Id\"",
                    CatalogFixture.P("product", projections[i].Id), CatalogFixture.P("unit", projectionAlternate),
                    CatalogFixture.P("factor", decimal.Parse(value, CultureInfo.InvariantCulture)));
                projections.Add(new("ProductUnitConversion", id, "FactorText", "Factor", value));
            }
            for (var i = 0; i < TaxLiterals.Length; i++)
            {
                var value = TaxLiterals[i];
                var id = await fixture.InsertId("INSERT INTO dbo.\"Tax\" (\"Name\",\"Percentage\") VALUES (@name,@percentage) RETURNING \"Id\"",
                    CatalogFixture.P("name", "Catalog projection tax " + i), CatalogFixture.P("percentage", decimal.Parse(value, CultureInfo.InvariantCulture)));
                projections.Add(new("Tax", id, "PercentageText", "Percentage", value));
            }
            foreach (var seed in projections) entryReads.Add(await ReadProjection(seed));
            // Both independent missing behaviors must survive the first RED.
            // This real allocation is always caller-rolled-back and emits no parent.
            var allocator = await CatalogNumberCases.ObserveEntry(fixture);
            fixture.Receipt.Facts["catalogEntryObservations"] = new
            {
                nativeProjectionReads = entryReads, allocator,
                expectedProduct = ProductLiterals, expectedFactor = FactorLiterals, expectedTax = TaxLiterals,
                nativeCrudTables = CrudTables,
                contract = "All three native List/Retrieve projections and a real bound allocator call observed before the first stopping assertion",
                setup = "Independent literal SQL bootstrap only; no native CRUD assertion is satisfied by setup"
            };
            fixture.Receipt.Save();
        }

        private async Task<ProjectionRead> ReadProjection(ProjectionSeed seed)
        {
            var adapter = fixture.Adapter(seed.Table);
            var retrieve = await CatalogFixture.Observe(async () =>
            {
                using var connection = fixture.Connection();
                return await adapter.Retrieve(fixture.Context, connection, seed.Id, [seed.Field], fixture.Token);
            });
            var list = await CatalogFixture.Observe(async () =>
            {
                using var connection = fixture.Connection();
                return await adapter.List(fixture.Context, connection, CatalogFixture.ById(seed.Id), [seed.Field], fixture.Token);
            });
            var raw = await fixture.Row("SELECT \"" + seed.StoredField + "\" FROM dbo.\"" + seed.Table + "\" WHERE \"Id\"=@id", CatalogFixture.P("id", seed.Id));
            var scale = seed.Table == "ProductUnitConversion" ? 9 : 6;
            var storage = ((decimal)raw[0]!).ToString("F" + scale, CultureInfo.InvariantCulture);
            return new(seed, retrieve, list, storage, raw[0]!.GetType().FullName!);
        }

        public async Task DecimalProjections()
        {
            foreach (var table in new[] { "Product", "ProductUnitConversion", "Tax" })
            {
                var seeds = projections.Where(x => x.Table == table).ToArray();
                var adapter = fixture.Adapter(table);
                List<object> writes = [];
                var positive = true;
                foreach (var seed in seeds)
                {
                    using (var connection = fixture.Connection())
                    using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                    {
                        await adapter.Update(fixture.Context, work, seed.Id, CatalogFixture.E((seed.Field, seed.Literal)), fixture.Token);
                        work.Commit();
                    }
                    var read = await ReadProjection(seed);
                    positive &= read.Passed;
                    writes.Add(new { input = seed.Literal, nativeWriteThenRead = read });
                }
                var invalid = table switch { "Product" => ProductInvalid, "ProductUnitConversion" => FactorInvalid, _ => TaxInvalid };
                List<object> rejected = [];
                var negative = true;
                foreach (var value in invalid)
                {
                    var before = await fixture.Snapshot(table);
                    var counters = CatalogFixture.ReadCounters(fixture.Observer);
                    CatalogFixture.NativeError? error;
                    bool usable;
                    using (var connection = fixture.Connection())
                    using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                    {
                        error = await CatalogFixture.ErrorOf(() => adapter.Update(fixture.Context, work, seeds[0].Id,
                            CatalogFixture.E((seeds[0].Field, value)), fixture.Token));
                        usable = CatalogFixture.Scalar(connection, "SELECT 1") is int one && one == 1;
                    }
                    var after = await fixture.Snapshot(table);
                    var afterCounters = CatalogFixture.ReadCounters(fixture.Observer);
                    var passed = error?.Code == "InvalidDecimal" && error.Arguments == seeds[0].Field && error.SqlState == null &&
                        usable && before == after && counters.SequenceEqual(afterCounters);
                    negative &= passed;
                    rejected.Add(new { value, error, usable, before, after, counters, afterCounters, passed });
                }
                var entry = entryReads.Where(x => x.Seed.Table == table).ToArray();
                var check = table switch { "Product" => "product-decimal-text", "ProductUnitConversion" => "factor-decimal-text", _ => "tax-decimal-text" };
                fixture.Check("PG02-03", check, entry.All(x => x.Passed) && positive && negative && seeds.Length == (table == "ProductUnitConversion" ? 3 : 4),
                    new { exactStorageScaleAndNativeStrings = seeds.Select(x => x.Literal), rejectedInputs = invalid, nativeError = "InvalidDecimal", unchangedOnRejection = true },
                    new { entry, writes, rejected });
            }
        }

        public async Task Crud()
        {
            targetUser = await fixture.CreateUser("pg_catalog_grant_target");
            foreach (var table in new[] { "Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory" })
                await CreateAndUpdate(table, CatalogFixture.E(("Name", "Catalog " + table), ("Description", "Created " + table)),
                    CatalogFixture.E(("Name", "Catalog " + table + " Updated"), ("Description", "Updated " + table)));

            await CreateAndUpdate("Product", CatalogFixture.E(("Name", "Catalog Product"), ("BaseUnitMeasureId", ids["UnitMeasure"]), ("ProductGroupId", ids["ProductGroup"])),
                CatalogFixture.E(("Name", "Catalog Product Updated"), ("UnitPriceText", "1234567890123.123456")),
                CatalogFixture.E(("Number", "PRD-000001"), ("UnitPriceText", "0.000000"), ("Physical", true),
                    ("BaseUnitMeasureName", "Catalog UnitMeasure Updated"), ("ProductGroupName", "Catalog ProductGroup Updated")),
                CatalogFixture.E(("Number", "PRD-000001")));
            await CreateAndUpdate("ProductUnitConversion", CatalogFixture.E(("ProductId", ids["Product"]), ("UnitMeasureId", projectionAlternate), ("FactorText", "12.345678901")),
                CatalogFixture.E(("FactorText", "1.000000001")),
                CatalogFixture.E(("ProductNumber", "PRD-000001"), ("UnitMeasureName", "Catalog projection alternate")));

            foreach (var party in new[] { "Customer", "Vendor" })
            {
                var prefix = party == "Customer" ? "CST" : "VND";
                await CreateAndUpdate(party, Party(party), CatalogFixture.E(("Name", "Catalog " + party + " Updated"), ("City", "Updated City")),
                    CatalogFixture.E(("Number", prefix + "-000001"), (party + "GroupName", "Catalog " + party + "Group Updated"),
                        (party + "CategoryName", "Catalog " + party + "Category Updated")), CatalogFixture.E(("Number", prefix + "-000001")));
                var contact = party + "Contact";
                await CreateAndUpdate(contact, Contact(party, ids[party]), CatalogFixture.E(("Name", "Catalog " + contact + " Updated"), ("JobTitle", "Updated contact role")),
                    CatalogFixture.E(("Number", (party == "Customer" ? "CC" : "VC") + "-000001"), (party + "Number", prefix + "-000001")),
                    CatalogFixture.E(("Number", (party == "Customer" ? "CC" : "VC") + "-000001")));
            }
            await CreateAndUpdate("Tax", CatalogFixture.E(("Name", "Catalog Tax"), ("PercentageText", "7.125001")),
                CatalogFixture.E(("Name", "Catalog Tax Updated"), ("PercentageText", "100.000000")));
            await CreateAndUpdate("UserWarehouseGrant", CatalogFixture.E(("UserId", targetUser), ("WarehouseId", ids["Warehouse"]), ("AllWarehouses", false)),
                CatalogFixture.E(("WarehouseId", null), ("AllWarehouses", true)),
                CatalogFixture.E(("Username", "pg_catalog_grant_target"), ("WarehouseName", "Catalog Warehouse Updated")),
                CatalogFixture.E(("WarehouseName", null)));

            await Joins();
            await NullableContacts();
            await SingletonAndCounters();
            await ValidationErrors();
            await ForeignKeys();
            if (!completed.Select(x => x.Adapter.Table).SequenceEqual(CrudTables))
                throw new InvalidOperationException("The native Catalog CRUD table vector differs from the frozen fifteen-table contract.");
            // Dependency order is reversed: no SQL delete substitutes for native CRUD.
            foreach (var state in completed.AsEnumerable().Reverse()) await DeleteAndCheck(state);
        }

        private Dictionary<string, object?> Party(string party) => CatalogFixture.E(("Name", "Catalog " + party), ("Street", "1 Fixture Street"),
            ("City", "Fixture City"), ("State", "Fixture Region"), ("ZipCode", "10000"), ("PhoneNumber", "+66000000000"),
            ("EmailAddress", party.ToLowerInvariant() + "@example.invalid"), (party + "GroupId", ids[party + "Group"]), (party + "CategoryId", ids[party + "Category"]));
        private static Dictionary<string, object?> Contact(string party, int? parent) => CatalogFixture.E(("Name", "Catalog " + party + "Contact"),
            ("JobTitle", "Fixture contact role"), ("PhoneNumber", "+66000000001"), ("EmailAddress", "contact@example.invalid"), (party + "Id", parent));

        private async Task CreateAndUpdate(string table, Dictionary<string, object?> create, Dictionary<string, object?> patch,
            Dictionary<string, object?>? createExtra = null, Dictionary<string, object?>? updateExtra = null)
        {
            var adapter = fixture.Adapter(table);
            var expectedCreated = CatalogFixture.Merge(create, createExtra);
            var expectedUpdated = CatalogFixture.Merge(expectedCreated, patch, updateExtra);
            var fields = expectedCreated.Keys.Union(expectedUpdated.Keys, StringComparer.Ordinal).ToArray();
            var countersBefore = CatalogFixture.ReadCounters(fixture.Observer);
            int id;
            CatalogFixture.Counter[] pendingCounters;
            CatalogFixture.NativeRow pending;
            bool externallyAbsent, callerPending;
            var commits = 0;
            var rollbacks = 0;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                work.OnCommit += () => commits++;
                work.OnRollback += () => rollbacks++;
                id = await adapter.Create(fixture.Context, work, create, fixture.Token);
                pending = await adapter.Retrieve(fixture.Context, connection, id, fields, fixture.Token);
                pendingCounters = CatalogFixture.ReadCounters(connection);
                externallyAbsent = !await fixture.Exists(table, id);
                callerPending = commits == 0 && rollbacks == 0 && connection.GetCurrentActualTransaction()?.Connection != null &&
                    countersBefore.SequenceEqual(CatalogFixture.ReadCounters(fixture.Observer));
                work.Commit();
            }
            ids.Add(table, id);
            var createdReads = await ReadBoth(adapter, id, fields);
            var createdStored = await fixture.Stored(table, id, expectedCreated.Keys);
            var countersCreated = CatalogFixture.ReadCounters(fixture.Observer);
            var numbered = CatalogNumberCases.NamespacePrefixes.ContainsKey(table);
            var correctCounter = CatalogFixture.CounterChange(countersBefore, countersCreated, numbered ? table : null, numbered ? 1 : 0);
            var createPassed = pending.Id == id && pending.Matches(expectedCreated) && createdReads.Passed(expectedCreated) &&
                CatalogFixture.MatchesSubset(createdStored, expectedCreated, storedOnly: true) && externallyAbsent && callerPending &&
                pendingCounters.SequenceEqual(countersCreated) && correctCounter && commits == 1 && rollbacks == 0;
            var createEvidence = new { expectedCreated, pending, createdReads, createdStored, countersBefore, pendingCounters, countersCreated,
                externallyAbsent, callerPending, commits, rollbacks, passed = createPassed };

            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await adapter.Update(fixture.Context, work, id, patch, fixture.Token);
                work.Commit();
            }
            var updatedReads = await ReadBoth(adapter, id, fields);
            var updatedStored = await fixture.Stored(table, id, expectedUpdated.Keys);
            var countersUpdated = CatalogFixture.ReadCounters(fixture.Observer);
            var updatePassed = updatedReads.Passed(expectedUpdated) && CatalogFixture.MatchesSubset(updatedStored, expectedUpdated, storedOnly: true) &&
                countersCreated.SequenceEqual(countersUpdated);
            var updateEvidence = new { patch, expectedUpdated, updatedReads, updatedStored, countersUpdated, passed = updatePassed };
            completed.Add(new(adapter, id, expectedCreated, expectedUpdated, createEvidence, updateEvidence, createPassed && updatePassed));
            if (numbered)
            {
                var readOnlyCreate = await Reject(adapter, "create", 0, CatalogFixture.Merge(create, CatalogFixture.E(("Number", "UNTRUSTED-NUMBER"))));
                var readOnlyUpdate = await Reject(adapter, "update", id, CatalogFixture.E(("Number", "UNTRUSTED-NUMBER")));
                fixture.Check("PG02-03", "numbered-save/" + table, createPassed && updatePassed && readOnlyCreate.Error?.Code == "ReadOnly" &&
                    readOnlyUpdate.Error?.Code == "ReadOnly" && readOnlyCreate.Error.Arguments == "Number" && readOnlyUpdate.Error.Arguments == "Number" &&
                    readOnlyCreate.Unchanged && readOnlyUpdate.Unchanged,
                    "Actual native Create allocates the literal first business number inside the caller owner; ordinary updates preserve it; forged Number assignments retain native ReadOnly errors without advancing counters",
                    new { table, id, createEvidence, updateEvidence, readOnlyCreate, readOnlyUpdate });
            }
        }

        private sealed record NativeReads(int ExpectedId, CatalogFixture.NativeRow Retrieve, CatalogFixture.NativeList List)
        {
            public bool Passed(Dictionary<string, object?> expected) => Retrieve.Id == ExpectedId && Retrieve.Matches(expected) && List.TotalCount == 1 && List.Rows.Length == 1 &&
                List.Rows[0].Id == Retrieve.Id && List.Rows[0].Matches(expected);
        }
        private async Task<NativeReads> ReadBoth(CatalogFixture.NativeAdapter adapter, int id, string[] fields)
        {
            using var connection = fixture.Connection();
            var row = await adapter.Retrieve(fixture.Context, connection, id, fields, fixture.Token);
            var list = await adapter.List(fixture.Context, connection, CatalogFixture.ById(id), fields, fixture.Token);
            return new(id, row, list);
        }

        private async Task DeleteAndCheck(CrudState state)
        {
            var countersBefore = CatalogFixture.ReadCounters(fixture.Observer);
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await state.Adapter.Delete(fixture.Context, work, state.Id, fixture.Token);
                work.Commit();
            }
            using var read = fixture.Connection();
            var list = await state.Adapter.List(fixture.Context, read, CatalogFixture.ById(state.Id), state.Updated.Keys.ToArray(), fixture.Token);
            var error = await CatalogFixture.ErrorOf(async () => { await state.Adapter.Retrieve(fixture.Context, read, state.Id, state.Updated.Keys.ToArray(), fixture.Token); });
            var exists = await fixture.Exists(state.Adapter.Table, state.Id);
            var countersAfter = CatalogFixture.ReadCounters(fixture.Observer);
            fixture.Check("PG02-03", "native-crud/" + state.Adapter.Table, state.Passed && !exists && list.TotalCount == 0 && list.Rows.Length == 0 &&
                error?.Code == "EntityNotFound" && countersBefore.SequenceEqual(countersAfter),
                "Native Create/List/Retrieve/Update/Delete, independent stored fields, caller completion, missing-row behavior, and no allocation on update/delete",
                new { state.Id, state.CreateEvidence, state.UpdateEvidence, delete = new { list, error, exists, countersBefore, countersAfter } });
        }

        private async Task Joins()
        {
            var expected = new Dictionary<string, Dictionary<string, object?>>(StringComparer.Ordinal)
            {
                ["Product"] = CatalogFixture.E(("BaseUnitMeasureName", "Catalog UnitMeasure Updated"), ("ProductGroupName", "Catalog ProductGroup Updated")),
                ["ProductUnitConversion"] = CatalogFixture.E(("ProductNumber", "PRD-000001"), ("UnitMeasureName", "Catalog projection alternate")),
                ["Customer"] = CatalogFixture.E(("CustomerGroupName", "Catalog CustomerGroup Updated"), ("CustomerCategoryName", "Catalog CustomerCategory Updated")),
                ["Vendor"] = CatalogFixture.E(("VendorGroupName", "Catalog VendorGroup Updated"), ("VendorCategoryName", "Catalog VendorCategory Updated")),
                ["CustomerContact"] = CatalogFixture.E(("CustomerNumber", "CST-000001")),
                ["VendorContact"] = CatalogFixture.E(("VendorNumber", "VND-000001")),
                ["UserWarehouseGrant"] = CatalogFixture.E(("Username", "pg_catalog_grant_target"), ("WarehouseName", null))
            };
            List<object> observations = [];
            var passed = true;
            foreach (var pair in expected)
            {
                var result = await ReadBoth(fixture.Adapter(pair.Key), ids[pair.Key], pair.Value.Keys.ToArray());
                passed &= result.Passed(pair.Value);
                observations.Add(new { table = pair.Key, expected = pair.Value, result });
            }
            fixture.Check("PG02-03", "joins", passed && observations.Count == 7,
                "Exact native List and Retrieve join strings for distinct parent identities, including nullable grant joins", observations);
        }

        private async Task NullableContacts()
        {
            List<object> observations = [];
            var passed = true;
            foreach (var party in new[] { "Customer", "Vendor" })
            {
                var adapter = fixture.Adapter(party + "Contact");
                var parentField = party + "Id";
                var joinField = party + "Number";
                var fields = new[] { parentField, joinField, "Number" };
                int id;
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    id = await adapter.Create(fixture.Context, work, Contact(party, null), fixture.Token);
                    work.Commit();
                }
                var detachedCreate = await ReadBoth(adapter, id, fields);
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    await adapter.Update(fixture.Context, work, id, CatalogFixture.E((parentField, ids[party])), fixture.Token);
                    work.Commit();
                }
                var attached = await ReadBoth(adapter, id, fields);
                CatalogFixture.NativeList linkedList;
                using (var connection = fixture.Connection())
                    linkedList = await adapter.List(fixture.Context, connection, CatalogFixture.By(parentField, ids[party]), fields, fixture.Token);
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    await adapter.Update(fixture.Context, work, id, CatalogFixture.E((parentField, null)), fixture.Token);
                    work.Commit();
                }
                var detachedPatch = await ReadBoth(adapter, id, fields);
                CatalogFixture.NativeList afterList;
                using (var connection = fixture.Connection())
                    afterList = await adapter.List(fixture.Context, connection, CatalogFixture.By(parentField, ids[party]), fields, fixture.Token);
                var storage = await fixture.Stored(adapter.Table, id, [parentField]);
                using (var connection = fixture.Connection())
                using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                {
                    await adapter.Delete(fixture.Context, work, id, fixture.Token);
                    work.Commit();
                }
                var noParent = CatalogFixture.E((parentField, null), (joinField, null));
                var withParent = CatalogFixture.E((parentField, ids[party]), (joinField, party == "Customer" ? "CST-000001" : "VND-000001"));
                var correct = detachedCreate.Passed(noParent) && attached.Passed(withParent) && detachedPatch.Passed(noParent) && storage[parentField] == null &&
                    linkedList.TotalCount == 2 && linkedList.Rows.Select(x => x.Id).Order().SequenceEqual(new[] { ids[adapter.Table], id }.Order()) &&
                    afterList.TotalCount == 1 && afterList.Rows.Select(x => x.Id).SequenceEqual(new[] { ids[adapter.Table] }) && !await fixture.Exists(adapter.Table, id);
                passed &= correct;
                observations.Add(new { party, id, detachedCreate, attached, linkedList, detachedPatch, afterList, storage, correct });
            }
            fixture.Check("PG02-03", "nullable-contacts", passed && observations.Count == 2,
                "Both native contact services accept null parents, attach real parents, explicitly clear them, and filter joined/nullable rows without losing identities", observations);
        }

        private async Task SingletonAndCounters()
        {
            var company = fixture.Adapter("CompanySettings");
            var update = CatalogFixture.E(("Name", "Catalog Fixture Company"), ("BaseCurrency", "usd"), ("DisplayDecimals", (short)6), ("BusinessTimeZone", "Asia/Bangkok"));
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
            {
                await company.Update(fixture.Context, work, 1, update, fixture.Token);
                work.Commit();
            }
            var expected = CatalogFixture.Merge(update, CatalogFixture.E(("BaseCurrency", "USD")));
            var result = await ReadBoth(company, 1, expected.Keys.ToArray());
            var stored = await fixture.Stored("CompanySettings", 1, expected.Keys);
            var count = (long)(await fixture.Row("SELECT count(*) FROM dbo.\"CompanySettings\""))[0]!;
            fixture.Check("PG02-03", "singleton-update", result.Passed(expected) && CatalogFixture.MatchesSubset(stored, expected) && count == 1,
                new { id = 1, count = 1, expected }, new { result, stored, count });

            var before = await fixture.Snapshot("CompanySettings");
            var createDenied = await Reject(company, "create", 1, CatalogFixture.E(("Name", "Forbidden second company")));
            var deleteDenied = await Reject(company, "delete", 1, []);
            var missingUpdate = await Reject(company, "update", 2, CatalogFixture.E(("Name", "No second company")));
            var after = await fixture.Snapshot("CompanySettings");
            fixture.Check("PG02-03", "singleton-create-delete-denied", createDenied.Error?.Code == "AccessDenied" &&
                deleteDenied.Error?.Code == "EntityNotFound" && missingUpdate.Error?.Code == "EntityNotFound" &&
                createDenied.Unchanged && deleteDenied.Unchanged && missingUpdate.Unchanged && before == after,
                "Native row permissions deny create/delete with Deny=false; the only singleton remains Id=1; nonexistent updates remain EntityNotFound",
                new { before, createDenied, deleteDenied, missingUpdate, after, denyKeyGranted = fixture.Context.Permissions.HasPermission(SpecialPermissionKeys.Deny) });

            var counters = CatalogFixture.ReadCounters(fixture.Observer);
            var adapter = fixture.Adapter("NumberSequence");
            List<object> reads = [];
            var readPassed = counters.Length == 5;
            foreach (var counter in counters)
            {
                var values = CatalogFixture.E(("SequenceKey", counter.Key), ("Prefix", CatalogNumberCases.NamespacePrefixes[counter.Key]), ("LastValue", counter.LastValue));
                var read = await ReadBoth(adapter, counter.Id, values.Keys.ToArray());
                readPassed &= read.Passed(values);
                reads.Add(new { values, read });
            }
            var deniedCreate = await Reject(adapter, "create", 0, CatalogFixture.E(("SequenceKey", "Forbidden"), ("Prefix", "BAD"), ("LastValue", 0)));
            var deniedUpdate = await Reject(adapter, "update", counters[0].Id, CatalogFixture.E(("LastValue", 900)));
            var deniedDelete = await Reject(adapter, "delete", counters[0].Id, []);
            var afterCounters = CatalogFixture.ReadCounters(fixture.Observer);
            fixture.Check("PG02-03", "counter-read-only", readPassed && deniedCreate.Error?.Code == "AccessDenied" &&
                deniedUpdate.Error?.Code == "EntityNotFound" && deniedDelete.Error?.Code == "EntityNotFound" &&
                deniedCreate.Unchanged && deniedUpdate.Unchanged && deniedDelete.Unchanged && counters.SequenceEqual(afterCounters),
                "Actual NumberSequence List/Retrieve retain typed counters; native generic row save/delete handlers enforce its Deny permission and preserve all five rows",
                new { counters, reads, deniedCreate, deniedUpdate, deniedDelete, afterCounters });
        }

        private sealed record Rejection(CatalogFixture.NativeError? Error, bool Unchanged, string Before, string After,
            CatalogFixture.Counter[] CountersBefore, CatalogFixture.Counter[] CountersAfter);
        private async Task<Rejection> Reject(CatalogFixture.NativeAdapter adapter, string action, int id, Dictionary<string, object?> entity)
        {
            var before = await fixture.Snapshot(adapter.Table);
            var countersBefore = CatalogFixture.ReadCounters(fixture.Observer);
            CatalogFixture.NativeError? error;
            using (var connection = fixture.Connection())
            using (var work = BusinessUnitOfWork.Begin(connection, IsolationLevel.ReadCommitted))
                error = await CatalogFixture.ErrorOf(async () =>
                {
                    if (action == "create") await adapter.Create(fixture.Context, work, entity, fixture.Token);
                    else if (action == "update") await adapter.Update(fixture.Context, work, id, entity, fixture.Token);
                    else if (action == "delete") await adapter.Delete(fixture.Context, work, id, fixture.Token);
                    else throw new InvalidOperationException("Unknown closed CRUD rejection action.");
                });
            var after = await fixture.Snapshot(adapter.Table);
            var countersAfter = CatalogFixture.ReadCounters(fixture.Observer);
            return new(error, before == after && countersBefore.SequenceEqual(countersAfter), before, after, countersBefore, countersAfter);
        }

        private async Task ValidationErrors()
        {
            var cases = new[]
            {
                (Table: "UnitMeasure", Action: "create", Id: 0, Entity: CatalogFixture.E(("Description", "Missing required Name")), Code: "Required"),
                (Table: "UserWarehouseGrant", Action: "create", Id: 0, Entity: CatalogFixture.E(("UserId", targetUser), ("WarehouseId", ids["Warehouse"]), ("AllWarehouses", true)), Code: "InvalidWarehouseGrantScope"),
                (Table: "ProductUnitConversion", Action: "create", Id: 0, Entity: CatalogFixture.E(("ProductId", ids["Product"]), ("UnitMeasureId", ids["UnitMeasure"]), ("FactorText", "1")), Code: "BaseUnitConversion"),
                (Table: "CompanySettings", Action: "update", Id: 1, Entity: CatalogFixture.E(("BaseCurrency", "US1")), Code: "CurrencyCode"),
                (Table: "CompanySettings", Action: "update", Id: 1, Entity: CatalogFixture.E(("DisplayDecimals", (short)7)), Code: "DisplayPrecision"),
                (Table: "CompanySettings", Action: "update", Id: 1, Entity: CatalogFixture.E(("BusinessTimeZone", "Fixture/Invalid")), Code: "TimeZone")
            };
            List<object> observations = [];
            var passed = true;
            foreach (var item in cases)
            {
                var rejected = await Reject(fixture.Adapter(item.Table), item.Action, item.Id, item.Entity);
                passed &= rejected.Error?.Code == item.Code && rejected.Error.SqlState == null && rejected.Unchanged;
                observations.Add(new { item.Table, item.Action, item.Entity, expectedCode = item.Code, rejected });
            }
            fixture.Check("PG02-03", "native-validation-errors", passed && observations.Count == 6,
                "Actual native required-field, scope-shape, base-unit and Company settings errors retain their codes and no durable entity/counter mutation", observations);
        }

        private async Task ForeignKeys()
        {
            var invalidContact = Contact("Customer", int.MaxValue);
            var insert = await Reject(fixture.Adapter("CustomerContact"), "create", 0, invalidContact);
            var delete = await Reject(fixture.Adapter("Customer"), "delete", ids["Customer"], []);
            fixture.Check("PG02-03", "native-foreign-key-errors", insert.Error?.Code == "ForeignKeyViolation" &&
                delete.Error?.Code == "RelatedRecordExist" && insert.Error.SqlState == "23503" && delete.Error.SqlState == "23503" &&
                insert.Error.Constraint == "FK_CustomerContact_CustomerId" && delete.Error.Constraint == "FK_CustomerContact_CustomerId" &&
                insert.Error.Failure.Inner != null && delete.Error.Failure.Inner != null && insert.Unchanged && delete.Unchanged,
                "Real FK insert/delete exceptions are humanized by native handlers, retain SQLSTATE/constraint/inner cause, and roll back allocated numbers and rows",
                new { insert, delete });
        }
    }
}

// A fixture-local composition helper shared only by these two Catalog files.
// All mutation delegates below instantiate the actual application handlers.
internal sealed class CatalogFixture : IAsyncDisposable
{
    internal static readonly string[] PermissionKeys = [MasterDataPermissionKeys.Read, MasterDataPermissionKeys.Manage,
        SettingsPermissionKeys.Read, SettingsPermissionKeys.Manage, WarehousePermissionKeys.View, WarehousePermissionKeys.Create,
        WarehousePermissionKeys.Update, WarehousePermissionKeys.Delete, WarehousePermissionKeys.ManageScope];
    private readonly Dictionary<string, NativeAdapter> adapters;
    public IServiceProvider Services { get; }
    public PostgresDatabase Database { get; }
    public Receipt Receipt { get; }
    public NpgsqlConnection Observer { get; }
    public CancellationToken Token { get; }
    public IRequestContext Context { get; private set; } = null!;
    public ClaimsPrincipal Actor { get; private set; } = null!;

    private CatalogFixture(IServiceProvider services, PostgresDatabase database, Receipt receipt, NpgsqlConnection observer, CancellationToken token)
    {
        Services = services;
        Database = database;
        Receipt = receipt;
        Observer = observer;
        Token = token;
        adapters = new NativeAdapter[]
        {
            new NativeAdapter<WarehouseRow>("Warehouse", c => new WarehouseSaveHandler(c, new WarehouseScope(c)), c => new WarehouseListHandler(c, new WarehouseScope(c)), c => new WarehouseRetrieveHandler(c, new WarehouseScope(c)), c => new WarehouseDeleteHandler(c, new WarehouseScope(c))),
            new NativeAdapter<UnitMeasureRow>("UnitMeasure", c => new UnitMeasureSaveHandler(c), c => new UnitMeasureListHandler(c), c => new UnitMeasureRetrieveHandler(c), c => new UnitMeasureDeleteHandler(c)),
            new NativeAdapter<ProductGroupRow>("ProductGroup", c => new ProductGroupSaveHandler(c), c => new ProductGroupListHandler(c), c => new ProductGroupRetrieveHandler(c), c => new ProductGroupDeleteHandler(c)),
            new NativeAdapter<CustomerGroupRow>("CustomerGroup", c => new CustomerGroupSaveHandler(c), c => new CustomerGroupListHandler(c), c => new CustomerGroupRetrieveHandler(c), c => new CustomerGroupDeleteHandler(c)),
            new NativeAdapter<CustomerCategoryRow>("CustomerCategory", c => new CustomerCategorySaveHandler(c), c => new CustomerCategoryListHandler(c), c => new CustomerCategoryRetrieveHandler(c), c => new CustomerCategoryDeleteHandler(c)),
            new NativeAdapter<VendorGroupRow>("VendorGroup", c => new VendorGroupSaveHandler(c), c => new VendorGroupListHandler(c), c => new VendorGroupRetrieveHandler(c), c => new VendorGroupDeleteHandler(c)),
            new NativeAdapter<VendorCategoryRow>("VendorCategory", c => new VendorCategorySaveHandler(c), c => new VendorCategoryListHandler(c), c => new VendorCategoryRetrieveHandler(c), c => new VendorCategoryDeleteHandler(c)),
            new NativeAdapter<ProductRow>("Product", c => new ProductSaveHandler(c), c => new ProductListHandler(c), c => new ProductRetrieveHandler(c), c => new ProductDeleteHandler(c)),
            new NativeAdapter<ProductUnitConversionRow>("ProductUnitConversion", c => new ProductUnitConversionSaveHandler(c), c => new ProductUnitConversionListHandler(c), c => new ProductUnitConversionRetrieveHandler(c), c => new ProductUnitConversionDeleteHandler(c)),
            new NativeAdapter<CustomerRow>("Customer", c => new CustomerSaveHandler(c), c => new CustomerListHandler(c), c => new CustomerRetrieveHandler(c), c => new CustomerDeleteHandler(c)),
            new NativeAdapter<CustomerContactRow>("CustomerContact", c => new CustomerContactSaveHandler(c), c => new CustomerContactListHandler(c), c => new CustomerContactRetrieveHandler(c), c => new CustomerContactDeleteHandler(c)),
            new NativeAdapter<VendorRow>("Vendor", c => new VendorSaveHandler(c), c => new VendorListHandler(c), c => new VendorRetrieveHandler(c), c => new VendorDeleteHandler(c)),
            new NativeAdapter<VendorContactRow>("VendorContact", c => new VendorContactSaveHandler(c), c => new VendorContactListHandler(c), c => new VendorContactRetrieveHandler(c), c => new VendorContactDeleteHandler(c)),
            new NativeAdapter<TaxRow>("Tax", c => new TaxSaveHandler(c), c => new TaxListHandler(c), c => new TaxRetrieveHandler(c), c => new TaxDeleteHandler(c)),
            new NativeAdapter<UserWarehouseGrantRow>("UserWarehouseGrant", c => new UserWarehouseGrantSaveHandler(c), c => new UserWarehouseGrantListHandler(c), c => new UserWarehouseGrantRetrieveHandler(c), c => new UserWarehouseGrantDeleteHandler(c)),
            new NativeAdapter<CompanySettingsRow>("CompanySettings", c => new CompanySettingsSaveHandler(c), c => new CompanySettingsListHandler(c), c => new CompanySettingsRetrieveHandler(c), c => new DeleteRequestHandlerAsync<CompanySettingsRow, DeleteRequest, DeleteResponse>(c)),
            new NativeAdapter<NumberSequenceRow>("NumberSequence", c => new SaveRequestHandlerAsync<NumberSequenceRow, SaveRequest<NumberSequenceRow>, SaveResponse>(c), c => new NumberSequenceListHandler(c), c => new NumberSequenceRetrieveHandler(c), c => new DeleteRequestHandlerAsync<NumberSequenceRow, DeleteRequest, DeleteResponse>(c))
        }.ToDictionary(x => x.Table, StringComparer.Ordinal);
    }

    public static async Task<CatalogFixture> Create(IServiceProvider services, PostgresDatabase database, Receipt receipt, string purpose, CancellationToken token)
    {
        RowFieldsProvider.SetDefaultFrom(services);
        var fixture = new CatalogFixture(services, database, receipt, await database.Open(token), token);
        try
        {
            var username = "pg_catalog_" + purpose;
            var user = await fixture.CreateUser(username);
            await fixture.Sql("INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"AllWarehouses\") VALUES (@user,true)", P("user", user));
            fixture.Actor = new ClaimsPrincipal(new ClaimsIdentity([new Claim(ClaimTypes.NameIdentifier, user.ToString(CultureInfo.InvariantCulture)),
                new Claim(ClaimTypes.Name, username)], "PostgresCatalogFixture"));
            var permissions = new ExplicitPermissions();
            fixture.Context = new DefaultRequestContext(services.GetRequiredService<IBehaviorProvider>(), services.GetRequiredService<ITwoLevelCache>(),
                services.GetRequiredService<ITextLocalizer>(), permissions, new ActorAccessor(fixture.Actor),
                services.GetService<IOptions<RequestHandlerSettings>>(), new DefaultServiceProviderAccessor(services));
            if (permissions.HasPermission(SpecialPermissionKeys.Deny)) throw new InvalidOperationException("The native Deny key cannot be granted by this fixture.");
            receipt.Facts["catalogContext/" + purpose] = new { user, username, permissions = PermissionKeys, denyKeyGranted = false,
                behaviorProvider = fixture.Context.Behaviors.GetType().FullName, application = receipt.CurrentArtifact,
                mutationContract = "Actual native handlers, real business owners and explicit fixture permissions; HTTP authorization remains separate" };
            receipt.Save();
            return fixture;
        }
        catch { await fixture.DisposeAsync(); throw; }
    }

    public async Task<int> CreateUser(string username) => await InsertId("""
        INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
        SELECT @name,@name,'site','fixture','fixture',TIMESTAMP '2020-01-02',"UserId",1,@normalized
        FROM dbo."Users" WHERE "Username"='admin' RETURNING "UserId"
        """, P("name", username), P("normalized", username.ToUpperInvariant()));
    public IDbConnection Connection()
    {
        var connection = Services.GetRequiredService<ISqlConnections>().NewByKey("Default");
        connection.SetCommandTimeout(15);
        return connection;
    }
    public NativeAdapter Adapter(string table) => adapters[table];
    public Task<object?[]> Row(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Row(Observer, sql, Token, parameters);
    public Task<int> Sql(string sql, params NpgsqlParameter[] parameters) => PostgresDatabase.Execute(Observer, sql, Token, parameters);
    public async Task<int> InsertId(string sql, params NpgsqlParameter[] parameters) => (int)(await Row(sql, parameters))[0]!;
    public async Task<bool> Exists(string table, int id) => (bool)(await Row("SELECT EXISTS(SELECT 1 FROM dbo.\"" + table + "\" WHERE \"Id\"=@id)", P("id", id)))[0]!;
    public async Task<string> Snapshot(string table) => (string)(await Row("SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY t.\"Id\")::text,'[]') FROM dbo.\"" + table + "\" AS t"))[0]!;
    private static readonly HashSet<string> JoinFields = new(["BaseUnitMeasureName", "ProductGroupName", "ProductNumber", "UnitMeasureName",
        "CustomerGroupName", "CustomerCategoryName", "VendorGroupName", "VendorCategoryName", "CustomerNumber", "VendorNumber", "Username", "WarehouseName"], StringComparer.Ordinal);
    public async Task<Dictionary<string, object?>> Stored(string table, int id, IEnumerable<string> names)
    {
        var columns = names.Where(x => !JoinFields.Contains(x)).ToArray();
        static string Expression(string field) => field switch
        {
            "UnitPriceText" => "CAST(\"UnitPrice\" AS text)", "FactorText" => "CAST(\"Factor\" AS text)",
            "PercentageText" => "CAST(\"Percentage\" AS text)", _ => "\"" + field + "\""
        };
        var row = await Row("SELECT " + string.Join(",", columns.Select(Expression)) + " FROM dbo.\"" + table + "\" WHERE \"Id\"=@id", P("id", id));
        return columns.Select((name, index) => (name, value: row[index] is DBNull ? null : row[index])).ToDictionary(x => x.name, x => x.value, StringComparer.Ordinal);
    }
    public void Check(string @case, string id, bool passed, object expected, object actual) => Receipt.Check(@case, id, passed, expected, actual);
    public ValueTask DisposeAsync() => Observer.DisposeAsync();
    public static NpgsqlParameter P(string name, object value) => PostgresDatabase.P(name, value);
    public static object? Scalar(IDbConnection connection, string sql, params (string Name, object? Value)[] parameters) =>
        SqlHelper.ExecuteScalar(connection, sql, parameters.ToDictionary(x => x.Name, x => x.Value));
    public static Dictionary<string, object?> E(params (string Name, object? Value)[] fields) => fields.ToDictionary(x => x.Name, x => x.Value, StringComparer.Ordinal);
    public static Dictionary<string, object?> Merge(params Dictionary<string, object?>?[] parts)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var part in parts) if (part != null) foreach (var pair in part) result[pair.Key] = pair.Value;
        return result;
    }
    public static bool MatchesSubset(IReadOnlyDictionary<string, object?> actual, IReadOnlyDictionary<string, object?> expected, bool storedOnly = false) =>
        expected.Where(x => !storedOnly || !JoinFields.Contains(x.Key)).All(x => actual.TryGetValue(x.Key, out var value) && Equals(value, x.Value));
    public static ListRequest ById(int id) => By("Id", id);
    public static ListRequest By(string field, int id) => new() { Criteria = new Criteria(field) == id, ColumnSelection = ColumnSelection.Details, Sort = [new("Id")] };
    public sealed record Counter(int Id, string Key, string Prefix, int LastValue);
    public static Counter[] ReadCounters(IDbConnection connection)
    {
        connection.EnsureOpen();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT \"Id\",\"SequenceKey\",\"Prefix\",\"LastValue\" FROM dbo.\"NumberSequence\" ORDER BY \"SequenceKey\" COLLATE \"C\"";
        using var reader = command.ExecuteReader();
        List<Counter> rows = [];
        while (reader.Read()) rows.Add(new(reader.GetInt32(0), reader.GetString(1), reader.GetString(2), reader.GetInt32(3)));
        return rows.ToArray();
    }
    public static bool CounterChange(Counter[] before, Counter[] after, string? key, int delta) => before.Length == 5 &&
        before.Select(x => x.Key == key ? x with { LastValue = x.LastValue + delta } : x).SequenceEqual(after);
    public sealed record NativeError(string Type, string? Code, string? Arguments, string Message, string? SqlState, string? Constraint, Receipt.Failure Failure);
    public static NativeError Error(Exception exception)
    {
        var validation = exception as ValidationError;
        PostgresException? postgres = null;
        for (Exception? current = exception; current != null; current = current.InnerException)
            if (current is PostgresException provider) { postgres = provider; break; }
        return new(exception.GetType().FullName!, validation?.ErrorCode, validation?.Arguments, exception.Message,
            postgres?.SqlState, postgres?.ConstraintName, Receipt.Failure.From(exception));
    }
    public sealed record Outcome<T>(T? Value, NativeError? Error) where T : class;
    public static async Task<Outcome<T>> Observe<T>(Func<Task<T>> action) where T : class
    {
        try { return new(await action(), null); }
        catch (Exception error) when (error is not OperationCanceledException) { return new(null, Error(error)); }
    }
    public static async Task<NativeError?> ErrorOf(Func<Task> action)
    {
        try { await action(); return null; }
        catch (Exception error) when (error is not OperationCanceledException) { return Error(error); }
    }
    public sealed record NativeRow(int Id, Dictionary<string, object?> Fields)
    {
        public bool Matches(IReadOnlyDictionary<string, object?> expected) => MatchesSubset(Fields, expected);
    }
    public sealed record NativeList(NativeRow[] Rows, int TotalCount);
    public abstract class NativeAdapter(string table)
    {
        public string Table { get; } = table;
        public abstract Task<int> Create(IRequestContext context, IUnitOfWork work, Dictionary<string, object?> values, CancellationToken token);
        public abstract Task Update(IRequestContext context, IUnitOfWork work, int id, Dictionary<string, object?> values, CancellationToken token);
        public abstract Task Delete(IRequestContext context, IUnitOfWork work, int id, CancellationToken token);
        public abstract Task<NativeRow> Retrieve(IRequestContext context, IDbConnection connection, int id, string[] fields, CancellationToken token);
        public abstract Task<NativeList> List(IRequestContext context, IDbConnection connection, ListRequest request, string[] fields, CancellationToken token);
    }
    private sealed class NativeAdapter<TRow>(string table,
        Func<IRequestContext, ISaveHandlerAsync<TRow, SaveRequest<TRow>, SaveResponse>> save,
        Func<IRequestContext, IListHandlerAsync<TRow, ListRequest, ListResponse<TRow>>> list,
        Func<IRequestContext, IRetrieveHandlerAsync<TRow, RetrieveRequest, RetrieveResponse<TRow>>> retrieve,
        Func<IRequestContext, IDeleteHandlerAsync<TRow, DeleteRequest, DeleteResponse>> delete) : NativeAdapter(table)
        where TRow : class, IRow, IIdRow, new()
    {
        private static TRow Entity(Dictionary<string, object?> values)
        {
            var row = new TRow();
            foreach (var pair in values)
                (row.GetFields().FindFieldByPropertyName(pair.Key) ?? throw new InvalidOperationException("Unknown fixture field " + pair.Key)).AsObject(row, pair.Value);
            return row;
        }
        private static NativeRow Read(TRow row, string[] fields) => new(Convert.ToInt32(row.GetIdField().AsSqlValue(row), CultureInfo.InvariantCulture),
            fields.ToDictionary(name => name, name => (row.GetFields().FindFieldByPropertyName(name) ?? throw new InvalidOperationException("Unknown native field " + name)).AsObject(row), StringComparer.Ordinal));
        public override async Task<int> Create(IRequestContext context, IUnitOfWork work, Dictionary<string, object?> values, CancellationToken token) =>
            Convert.ToInt32((await save(context).CreateAsync(work, new SaveRequest<TRow> { Entity = Entity(values) }, token)).EntityId, CultureInfo.InvariantCulture);
        public override async Task Update(IRequestContext context, IUnitOfWork work, int id, Dictionary<string, object?> values, CancellationToken token) =>
            await save(context).UpdateAsync(work, new SaveRequest<TRow> { EntityId = id, Entity = Entity(values) }, token);
        public override async Task Delete(IRequestContext context, IUnitOfWork work, int id, CancellationToken token) =>
            await delete(context).DeleteAsync(work, new DeleteRequest { EntityId = id }, token);
        public override async Task<NativeRow> Retrieve(IRequestContext context, IDbConnection connection, int id, string[] fields, CancellationToken token) =>
            Read((await retrieve(context).RetrieveAsync(connection, new RetrieveRequest { EntityId = id, ColumnSelection = RetrieveColumnSelection.Details }, token)).Entity ??
                throw new InvalidOperationException("Native " + Table + " Retrieve returned no entity."), fields);
        public override async Task<NativeList> List(IRequestContext context, IDbConnection connection, ListRequest request, string[] fields, CancellationToken token)
        {
            var response = await list(context).ListAsync(connection, request, token);
            return new(response.Entities.Select(row => Read(row, fields)).ToArray(), response.TotalCount);
        }
    }
    private sealed class ExplicitPermissions : IPermissionService
    {
        public bool HasPermission(string permission) => permission != SpecialPermissionKeys.Deny && PermissionKeys.Contains(permission, StringComparer.Ordinal);
    }
    private sealed class ActorAccessor(ClaimsPrincipal actor) : IUserAccessor
    {
        public ClaimsPrincipal User => actor;
    }
}
