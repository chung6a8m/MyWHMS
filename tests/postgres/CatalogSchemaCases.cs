using System.Data;
using System.Globalization;
using System.Reflection;
using System.Text.Json;
using FluentMigrator.Runner;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.AppServices;
using Npgsql;
using Serenity.Data;
using Serenity.Services;

namespace PostgresFixture;

// These cases consume the independently committed CatalogContract, never migration
// implementation constants. Each check has a real database/process observation.
internal static class CatalogSchemaCases
{
    private const string CompatibilityCode = "PostgresSchemaIncompatible";
    private static string Q(string name) => "\"" + name.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";
    private static string Table(string name) => "dbo." + Q(name);
    private static NpgsqlParameter P(string name, object value) => PostgresDatabase.P(name, value);
    private static Task<object?[]> Row(NpgsqlConnection connection, string sql, CancellationToken token, params NpgsqlParameter[] values) =>
        PostgresDatabase.Row(connection, sql, token, values);
    private static Task<int> Sql(NpgsqlConnection connection, string sql, CancellationToken token, params NpgsqlParameter[] values) =>
        PostgresDatabase.Execute(connection, sql, token, values);

    public static async Task Run(IServiceProvider services, PostgresDatabase database, Receipt receipt,
        ApplicationArtifact current, ApplicationArtifact baseline, string report, CancellationToken token)
    {
        receipt.Facts["schemaCases"] = new[] { "versions-and-types", "schema-and-seeds", "name-key-direct", "constraint-negatives",
            "pg01-upgrade", "populated-repeat", "migration-stage-rejections" };
        await using (var migrate = ApplicationProcess.Migration(receipt, report, "migrate-fresh", current, database.ConnectionString))
        {
            var exit = await migrate.Wait(token);
            receipt.Check("PG01-04", "migrate-fresh", exit == 0 && Bound(migrate, current),
                "The verified current publication migrates its owned fresh database successfully",
                new { exit, selected = migrate.SelectedVersions(), process = migrate.Fact });
        }
        var versions = await database.Versions(token);
        var applied = VersionIds(versions);
        // This is the first meaningful RED against the real preceding PG01 publication.
        receipt.Check("PG02-01", "applied-versions", applied.SequenceEqual(CatalogContract.Versions), CatalogContract.Versions, applied);
        receipt.Check("PG01-04", "versions", applied.SequenceEqual(CatalogContract.Versions) && versions.All(x => !x.Contains("|NULL", StringComparison.Ordinal)),
            "Seven reviewed IDs, each with retained AppliedOn and Description", versions);
        await ProviderCases.BeforeDatabase(services, receipt, token, includeCapabilities: false);
        var selected = JsonSerializer.SerializeToElement(receipt.Assertions.Single(x => x.Case == "PG01-02" && x.Id == "postgres-selection").Actual, Receipt.Json);
        var selectedTypes = selected.GetProperty("types").EnumerateArray().Select(x => x.GetString()).ToArray();
        receipt.Check("PG02-01", "selected-types", selectedTypes.SequenceEqual(CatalogContract.MigrationTypes), CatalogContract.MigrationTypes, selectedTypes);
        await database.ObserveSchema(token);
        await FixtureRegressionCases.ExpressionIndexRejected(database, receipt, token);
        await ProviderCases.RealConnection(services, receipt, token);
        await SchemaAndSeeds(database, receipt, token);
        await NameKeyDirect(database, receipt, token);
        await database.Seed(token);
        var catalogIds = await PopulateCatalogs(database, receipt, token);
        await ConstraintNegatives(database, receipt, catalogIds, token);
        // Independent same-database guard mutations restore the fresh schema before
        // the separately owned baseline upgrade. This also preserves their evidence
        // when a later real migration-command rejection exposes another defect.
        await MigrationStageRejections(database, receipt, current, report, token);
        await Upgrade(database, receipt, current, baseline, report, token);
        await PopulatedRepeat(database, receipt, current, report, token);
    }

    private static long[] VersionIds(string[] rows) => rows.Select(x => long.Parse(x.Split('|')[0], CultureInfo.InvariantCulture)).ToArray();
    private static bool Bound(ApplicationProcess process, ApplicationArtifact artifact) => process.Fact.Artifact == artifact &&
        process.Fact.WorkingDirectory == artifact.Directory && process.Fact.ContentRoot == artifact.Directory && process.Fact.StreamsDrained;

    private static async Task SchemaAndSeeds(PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var unicode = await Row(connection, """
            SELECT current_setting('server_encoding'),pg_catalog.unicode_version(),c.collprovider::text,c.colllocale,
                c.collversion,c.collisdeterministic,pg_catalog.pg_collation_actual_version(c.oid),
                d.collprovider::text,d.collcollate,d.collctype,d.collisdeterministic
            FROM pg_catalog.pg_collation c CROSS JOIN pg_catalog.pg_collation d
            WHERE c.oid='pg_catalog.pg_unicode_fast'::regcollation AND d.oid='pg_catalog."C"'::regcollation
            """, token);
        object[] expectedUnicode = ["UTF8", "16.0", "b", "PG_UNICODE_FAST", "1", true, "1", "c", "C", "C", true];
        receipt.Check("PG02-01", "unicode-preflight", unicode.SequenceEqual(expectedUnicode), expectedUnicode, unicode);

        var relations = await Strings(connection, """
            SELECT n.nspname||'.'||c.relname||':'||c.relkind::text FROM pg_catalog.pg_class c
            JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname IN ('dbo','public') AND c.relkind IN ('r','p','f','v','m') ORDER BY n.nspname,c.relname
            """, token);
        var expectedRelations = CatalogContract.Tables.Select(x => "dbo." + x.Name + ":r").Order(StringComparer.Ordinal).ToArray();
        receipt.Check("PG02-01", "relation-census", relations.SequenceEqual(expectedRelations), expectedRelations, relations);

        var functions = await PostgresDatabase.ObserveFunctions(connection, token);
        var expectedFunction = CatalogContract.NameFunction;
        receipt.Check("PG02-01", "function-metadata", functions.Length == 1 &&
            (functions[0].Metadata with { Body = expectedFunction.Body }) == expectedFunction && functions[0].Configuration == null && functions[0].Kind == "f",
            expectedFunction with { Body = "Independently checked below" }, functions);
        // PostgreSQL deparses SQL-standard function bodies. Ask its parser to deparse
        // the independent source literal too, without deriving expected SQL from dbo.
        await using (var transaction = await connection.BeginTransactionAsync(token))
        {
            await Sql(connection, "CREATE SCHEMA whms_fixture; CREATE FUNCTION whms_fixture.\"ExpectedCatalogNameKey\"(input_name text) RETURNS text LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE " + CatalogContract.NameFunctionBody, token);
            var reference = (string)(await Row(connection, "SELECT pg_catalog.pg_get_functiondef('whms_fixture.\"ExpectedCatalogNameKey\"(text)'::regprocedure)", token))[0]!;
            static string Body(string definition) => definition[definition.IndexOf("RETURN ", StringComparison.Ordinal)..].Trim();
            var actualBody = Body(functions.Single().Metadata.Body);
            var expectedBody = Body(reference);
            receipt.Check("PG02-01", "function-body", actualBody == expectedBody, expectedBody, actualBody);
            await transaction.RollbackAsync(token);
        }
        List<object> semantics = [];
        var semanticPass = true;
        foreach (var value in CatalogContract.NameCases)
        {
            var observed = await Row(connection, """
                SELECT dbo."CatalogNameKey"(@left),dbo."CatalogNameKey"(@right),
                    dbo."CatalogNameKey"(@left) COLLATE pg_catalog."C" = dbo."CatalogNameKey"(@right) COLLATE pg_catalog."C"
                """, token, P("left", value.Left), P("right", value.Right));
            var passed = Equals(observed[0], value.LeftKey) && Equals(observed[1], value.RightKey) && Equals(observed[2], value.Equal);
            semanticPass &= passed;
            semantics.Add(new { value.Id, expected = new { value.LeftKey, value.RightKey, value.Equal }, actual = observed, passed });
        }
        var expanded = await Row(connection, "SELECT dbo.\"CatalogNameKey\"(@name),dbo.\"CatalogNameKey\"(NULL::text) IS NULL", token, P("name", new string('\u00DF', 120)));
        receipt.Check("PG02-01", "function-semantics", semanticPass && semantics.Count == 53 &&
            Equals(expanded[0], new string('s', 240)) && Equals(expanded[1], true) &&
            Enumerable.Range(0, 0x10000).Where(x => char.IsWhiteSpace((char)x)).SequenceEqual(CatalogContract.TrimCodePoints),
            new { vector = CatalogContract.NameCases, expandedLength = 240, nullPreserved = true, whitespace = CatalogContract.TrimCodePoints }, new { semantics, expanded });
        var nameKeyAttributes = await Strings(connection, """
            SELECT t.relname||'.'||a.attname||':'||t.relkind::text
            FROM pg_catalog.pg_attribute a JOIN pg_catalog.pg_class t ON t.oid=a.attrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            WHERE n.nspname='dbo' AND a.attnum>0 AND NOT a.attisdropped AND a.attname ILIKE '%NameKey%'
            ORDER BY t.relname,a.attname
            """, token);
        var extras = await Row(connection, """
            SELECT (SELECT count(*) FROM pg_catalog.pg_trigger g JOIN pg_catalog.pg_class t ON t.oid=g.tgrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace WHERE n.nspname='dbo' AND NOT g.tgisinternal),
                   (SELECT count(*) FROM pg_catalog.pg_attribute a JOIN pg_catalog.pg_class t ON t.oid=a.attrelid
                    JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace WHERE n.nspname='dbo' AND t.relkind IN ('r','p','f','v','m')
                        AND a.attnum>0 AND NOT a.attisdropped AND a.attname ILIKE '%NameKey%'),
                   (SELECT count(*) FROM pg_catalog.pg_collation c JOIN pg_catalog.pg_namespace n ON n.oid=c.collnamespace WHERE n.nspname='dbo')
            """, token);
        receipt.Check("PG02-01", "no-triggers-or-namekey-columns", extras.SequenceEqual(new object[] { 0L, 0L, 0L }),
            "No application triggers, relation NameKey columns or application collation objects; approved expression-index attributes are separate",
            new { counts = extras, nameKeyAttributes });
        foreach (var table in CatalogContract.NamedTables)
        {
            var indexes = await PostgresDatabase.ObserveIndexes(connection, table, token, PostgresStage.PG02);
            var expected = CatalogContract.AddedTables.Single(x => x.Name == table).Indexes.Single();
            receipt.Check("PG02-01", "expression-index/" + table, indexes.SequenceEqual(new[] { expected }), expected, indexes);
        }
        foreach (var table in CatalogContract.AddedTables)
            foreach (var check in table.Checks ?? [])
            {
                var observed = (string)(await Row(connection, """
                    SELECT pg_catalog.pg_get_constraintdef(c.oid,true) FROM pg_catalog.pg_constraint c
                    WHERE c.conrelid=@table::regclass AND c.conname=@name AND c.contype='c'
                    """, token, P("table", Table(table.Name)), P("name", check.Name)))[0]!;
                await using var transaction = await connection.BeginTransactionAsync(token);
                var columns = string.Join(",", table.Columns.Select(x => Q(x.Name) + " " + x.Type));
                await Sql(connection, "CREATE TEMP TABLE whms_expected_check (" + columns + "); ALTER TABLE whms_expected_check ADD CONSTRAINT whms_expected_check CHECK (" + check.Predicate + ")", token);
                var expected = (string)(await Row(connection, "SELECT pg_catalog.pg_get_constraintdef(oid,true) FROM pg_catalog.pg_constraint WHERE conrelid='pg_temp.whms_expected_check'::regclass AND conname='whms_expected_check'", token))[0]!;
                receipt.Check("PG02-01", "check-definition/" + check.Name, observed == expected, expected, observed);
                await transaction.RollbackAsync(token);
            }
        var identityOwners = await Strings(connection, """
            SELECT t.relname||'.'||a.attname||':'||a.attidentity::text||':'||s.relkind::text||':'||ns.nspname||':'||d.deptype::text
            FROM pg_catalog.pg_class t JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attidentity<>''
            JOIN pg_catalog.pg_depend d ON d.refobjid=t.oid AND d.refobjsubid=a.attnum AND d.deptype='i' AND d.classid='pg_class'::regclass
            JOIN pg_catalog.pg_class s ON s.oid=d.objid JOIN pg_catalog.pg_namespace ns ON ns.oid=s.relnamespace
            WHERE n.nspname='dbo' ORDER BY t.relname,a.attname
            """, token);
        var expectedOwners = CatalogContract.Tables.Where(x => x.PrimaryKey != null).Select(x => x.Name + "." + x.PrimaryKey + ":a:S:dbo:i").Order(StringComparer.Ordinal).ToArray();
        var sequenceCount = (long)(await Row(connection, "SELECT count(*) FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname IN ('dbo','public') AND c.relkind='S'", token))[0]!;
        receipt.Check("PG02-01", "identity-ownership", identityOwners.SequenceEqual(expectedOwners) && sequenceCount == 25, expectedOwners, new { identityOwners, sequenceCount });
        var company = await Row(connection, "SELECT " + string.Join(',', CatalogContract.CompanySeed.Keys.Select(Q)) + " FROM dbo.\"CompanySettings\"", token);
        var normalizedCompany = company.Select(x => x is DBNull ? null : x).ToArray();
        receipt.Check("PG02-01", "company-seed", normalizedCompany.SequenceEqual(CatalogContract.CompanySeed.Values), CatalogContract.CompanySeed, normalizedCompany);
        var numbers = await Strings(connection, "SELECT \"SequenceKey\"||'|'||\"Prefix\"||'|'||\"LastValue\" FROM dbo.\"NumberSequence\" ORDER BY \"Id\"", token);
        receipt.Check("PG02-01", "number-seeds", numbers.SequenceEqual(CatalogContract.NumberSeeds), CatalogContract.NumberSeeds, numbers);
        Dictionary<string, long> empty = [];
        foreach (var table in CatalogContract.EmptySeedTables) empty.Add(table, (long)(await Row(connection, "SELECT count(*) FROM " + Table(table), token))[0]!);
        receipt.Check("PG02-01", "empty-seeds", empty.Count == 15 && empty.Values.All(x => x == 0), "All 15 nonseeded catalog tables, including grants, empty", empty);
        Dictionary<string, object?[]> states = [];
        foreach (var table in CatalogContract.CatalogTableNames) states.Add(table, await IdentityState(connection, table, "Id", token));
        receipt.Check("PG02-01", "seed-identity-state", states.All(x => Equals(x.Value[0], x.Key == "NumberSequence" ? 5L : 1L) &&
            Equals(x.Value[1], x.Key is "CompanySettings" or "NumberSequence")), "Company first generated Id=1; five allocated counter rows; all other identities uncalled at1", states);
    }

    private static async Task NameKeyDirect(PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        List<object> observations = [];
        receipt.Facts["directNameChecks"] = observations;
        foreach (var table in CatalogContract.NamedTables)
            foreach (var pair in CatalogContract.NameCases)
            {
                await using var transaction = await connection.BeginTransactionAsync(token);
                var first = await InsertName(connection, table, pair.Left, token);
                Receipt.Failure? duplicate = null;
                int? second = null;
                if (pair.Equal)
                    duplicate = await ExpectedStatementError(connection, "INSERT INTO " + Table(table) + " (\"Name\"" + (table == "Tax" ? ",\"Percentage\"" : "") + ") VALUES (@name" + (table == "Tax" ? ",5" : "") + ")",
                        "23505", "UX_" + table + "_Name", token, P("name", pair.Right));
                else second = await InsertName(connection, table, pair.Right, token);
                var other = await InsertName(connection, table, "Schema independent other value", token);
                var update = await ExpectedStatementError(connection, "UPDATE " + Table(table) + " SET \"Name\"=@name WHERE \"Id\"=@id", "23505", "UX_" + table + "_Name", token,
                    P("name", pair.Equal ? pair.Right : pair.Left), P("id", other));
                if (pair.Equal) await Sql(connection, "UPDATE " + Table(table) + " SET \"Name\"=@name WHERE \"Id\"=@id", token, P("name", pair.Right), P("id", first));
                var stored = await Row(connection, "SELECT \"Name\" FROM " + Table(table) + " WHERE \"Id\"=@id", token, P("id", first));
                var count = (long)(await Row(connection, "SELECT count(*) FROM " + Table(table), token))[0]!;
                var passed = first > 0 && (pair.Equal ? duplicate != null && second == null && count == 2 : second > 0 && second != first && count == 3) &&
                    Equals(stored[0], pair.Equal ? pair.Right : pair.Left) && update.SqlState == "23505";
                observations.Add(new { table, pair.Id, pair.Equal, first, second, duplicate, update, stored = stored[0], count, passed });
                await transaction.RollbackAsync(token);
                if (!passed) throw new InvalidOperationException("Direct catalog Name invariant failed: " + table + "/" + pair.Id);
            }
        receipt.Facts["directNameChecksPassed"] = observations.Count == 8 * 53;
    }

    private static async Task<int> InsertName(NpgsqlConnection connection, string table, string name, CancellationToken token) =>
        (int)(await Row(connection, "INSERT INTO " + Table(table) + " (\"Name\"" + (table == "Tax" ? ",\"Percentage\"" : "") + ") VALUES (@name" +
            (table == "Tax" ? ",5" : "") + ") RETURNING \"Id\"", token, P("name", name)))[0]!;

    private static async Task<Dictionary<string, int>> PopulateCatalogs(PostgresDatabase database, Receipt receipt, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        Dictionary<string, int> ids = [];
        foreach (var table in CatalogContract.NamedTables) ids.Add(table, await InsertName(connection, table, "Schema " + table, token));
        var alternateUnit = await InsertName(connection, "UnitMeasure", "Schema alternate unit", token);
        ids["Product"] = (int)(await Row(connection, """
            INSERT INTO dbo."Product" ("Number","Name","UnitPrice","BaseUnitMeasureId","ProductGroupId")
            VALUES ('SCHEMA-PRD','Schema product',123.123456,@unit,@group) RETURNING "Id"
            """, token, P("unit", ids["UnitMeasure"]), P("group", ids["ProductGroup"])))[0]!;
        ids["ProductUnitConversion"] = (int)(await Row(connection, "INSERT INTO dbo.\"ProductUnitConversion\" (\"ProductId\",\"UnitMeasureId\",\"Factor\") VALUES (@product,@unit,0.123456789) RETURNING \"Id\"", token,
            P("product", ids["Product"]), P("unit", alternateUnit)))[0]!;
        foreach (var party in new[] { "Customer", "Vendor" })
        {
            ids[party] = (int)(await Row(connection, "INSERT INTO " + Table(party) + " (\"Number\",\"Name\",\"Street\",\"City\",\"State\",\"ZipCode\",\"PhoneNumber\",\"EmailAddress\"," + Q(party + "GroupId") + "," + Q(party + "CategoryId") + ") " +
                "VALUES (@number,@name,'1 Test Street','Test City','Test State','000','000','schema@example.invalid',@group,@category) RETURNING \"Id\"", token,
                P("number", "SCHEMA-" + party), P("name", "Schema " + party), P("group", ids[party + "Group"]), P("category", ids[party + "Category"])))[0]!;
            ids[party + "Contact"] = (int)(await Row(connection, "INSERT INTO " + Table(party + "Contact") + " (\"Number\",\"Name\",\"JobTitle\",\"PhoneNumber\",\"EmailAddress\") " +
                "VALUES (@number,@name,'Fixture','000','contact@example.invalid') RETURNING \"Id\"", token,
                P("number", "SCHEMA-" + party + "Contact"), P("name", "Schema " + party + " contact")))[0]!;
        }
        ids["CompanySettings"] = (int)(await Row(connection, "UPDATE dbo.\"CompanySettings\" SET \"Description\"='Schema singleton sentinel' WHERE \"Id\"=1 RETURNING \"Id\"", token))[0]!;
        ids["NumberSequence"] = (int)(await Row(connection, "INSERT INTO dbo.\"NumberSequence\" (\"SequenceKey\",\"Prefix\",\"LastValue\") VALUES ('SchemaFixture','FIX',17) RETURNING \"Id\"", token))[0]!;
        ids["UserWarehouseGrant"] = (int)(await Row(connection, "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"WarehouseId\",\"AllWarehouses\") VALUES (@user,@warehouse,false) RETURNING \"Id\"", token,
            P("user", database.OrdinaryId), P("warehouse", ids["Warehouse"])))[0]!;
        var allocated = ids.Count == 17 && ids.Values.All(x => x > 0) && ids["CompanySettings"] == 1 && ids["NumberSequence"] == 6;
        List<object> explicitIds = [];
        foreach (var table in CatalogContract.AddedTables)
            explicitIds.Add(await PostgresDatabase.ExpectedSqlError(connection, "INSERT INTO " + Table(table.Name) + " (\"Id\") VALUES (2147483000)", "428C9", null, token));
        receipt.Check("PG02-01", "identity-allocation", allocated && explicitIds.Count == 17, "All 17 Id keys allocate positive integers and reject explicit values as GENERATED ALWAYS (428C9)", new { ids, explicitIds });
        receipt.Check("PG02-02", "current-populated-catalogs", allocated && (long)(await Row(connection, "SELECT count(*) FROM dbo.\"ProductUnitConversion\" WHERE \"Factor\"=0.123456789", token))[0]! == 1,
            "Independent catalog/settings/counter/grant sentinels persisted before repeat/start/restart", ids);
        return ids;
    }

    private static async Task<string[]> Strings(NpgsqlConnection connection, string sql, CancellationToken token, params NpgsqlParameter[] parameters)
    {
        List<string> values = [];
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(parameters);
        await using var reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) values.Add(reader.GetString(0));
        return values.ToArray();
    }

    private static async Task ConstraintNegatives(PostgresDatabase database, Receipt receipt, Dictionary<string, int> ids, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var before = await database.Snapshot(token);
        List<object> unique = [];
        foreach (var table in CatalogContract.AddedTables)
            foreach (var index in table.Indexes)
            {
                var columns = table.Columns.Where(x => x.Identity.Length == 0).Select(x => x.Name).ToArray();
                string Value(string column) => table.Name == "NumberSequence" && index.Name.EndsWith("_SequenceKey", StringComparison.Ordinal) && column == "Prefix" ? "'DIFF'" :
                    table.Name == "NumberSequence" && index.Name.EndsWith("_Prefix", StringComparison.Ordinal) && column == "SequenceKey" ? "'DifferentFixtureKey'" : Q(column);
                var error = await ExpectedError(connection, "INSERT INTO " + Table(table.Name) + " (" + string.Join(',', columns.Select(Q)) + ") SELECT " +
                    string.Join(',', columns.Select(Value)) + " FROM " + Table(table.Name) + " WHERE \"Id\"=@id", "23505", index.Name, token, P("id", ids[table.Name]));
                unique.Add(new { table = table.Name, index.Name, error });
            }
        var concurrent = await ConcurrentNames(database, token);
        receipt.Check("PG02-01", "direct-unique", unique.Count == 17 && Equals(receipt.Facts["directNameChecksPassed"], true) &&
            concurrent.All(x => x.Passed) && before == await database.Snapshot(token),
            "All 17 unique definitions; 8x53 direct literal vectors; INSERT/UPDATE races block then retain exactly one key; failed transactions recover", new { unique, concurrent });

        List<object> foreignKeys = [];
        foreach (var table in CatalogContract.AddedTables)
            foreach (var key in table.ForeignKeys)
            {
                var invalid = await ExpectedError(connection, "UPDATE " + Table(table.Name) + " SET " + Q(key.Column) + "=2147483647 WHERE \"Id\"=@id",
                    "23503", key.Name, token, P("id", ids[table.Name]));
                Receipt.Failure? delete = null;
                if (key.DeleteAction != "c")
                {
                    var targetValue = (await Row(connection, "SELECT " + Q(key.Column) + " FROM " + Table(table.Name) + " WHERE \"Id\"=@id", token, P("id", ids[table.Name])))[0];
                    var target = targetValue is int value ? value : (int?)null;
                    var parentId = target ?? ids[key.Target];
                    delete = await ExpectedError(connection, "UPDATE " + Table(table.Name) + " SET " + Q(key.Column) + "=@parent WHERE \"Id\"=@id; DELETE FROM " + Table(key.Target) + " WHERE " + Q(key.TargetColumn) + "=@parent",
                        "23503", key.Name, token, P("parent", parentId), P("id", ids[table.Name]));
                }
                foreignKeys.Add(new { table = table.Name, key.Name, invalid, delete });
            }
        receipt.Check("PG02-01", "direct-foreign-keys", foreignKeys.Count == 12 && before == await database.Snapshot(token),
            "12 invalid FK writes reject23503; all 11 noncascade parents protected; original rows preserved", foreignKeys);

        int cascadeUser;
        await using (var transaction = await connection.BeginTransactionAsync(token))
        {
            cascadeUser = (int)(await Row(connection, """
                INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
                SELECT 'schema-cascade','Schema cascade','site',"PasswordHash","PasswordSalt",TIMESTAMP '2020-01-02',1,1,'SCHEMA-CASCADE'
                FROM dbo."Users" WHERE "UserId"=1 RETURNING "UserId"
                """, token))[0]!;
            await Sql(connection, "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"WarehouseId\",\"AllWarehouses\") VALUES (@user,@warehouse,false),(@user,NULL,true)", token,
                P("user", cascadeUser), P("warehouse", ids["Warehouse"]));
            await transaction.CommitAsync(token);
        }
        var grantsBeforeDelete = (long)(await Row(connection, "SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@user", token, P("user", cascadeUser)))[0]!;
        await Sql(connection, "DELETE FROM dbo.\"Users\" WHERE \"UserId\"=@user", token, P("user", cascadeUser));
        var afterCascade = await Row(connection, "SELECT (SELECT count(*) FROM dbo.\"Users\" WHERE \"UserId\"=@user),(SELECT count(*) FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@user)", token, P("user", cascadeUser));
        receipt.Check("PG02-01", "user-delete-cascade", grantsBeforeDelete == 2 && afterCascade.SequenceEqual(new object[] { 0L, 0L }) && before == await database.Snapshot(token),
            "Committed user deletion cascades both committed all/specific grants and leaves unrelated data unchanged", new { cascadeUser, grantsBeforeDelete, afterCascade });

        await using (var transaction = await connection.BeginTransactionAsync(token))
        {
            await Sql(connection, "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"AllWarehouses\") VALUES (@user,true)", token, P("user", database.OrdinaryId));
            var duplicate = await ExpectedStatementError(connection, "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"AllWarehouses\") VALUES (@user,true)",
                "23505", "UX_UserWarehouseGrant_UserId_WarehouseId", token, P("user", database.OrdinaryId));
            var counts = await Row(connection, "SELECT count(*),count(*) FILTER (WHERE \"AllWarehouses\"),count(*) FILTER (WHERE NOT \"AllWarehouses\") FROM dbo.\"UserWarehouseGrant\" WHERE \"UserId\"=@user", token,
                P("user", database.OrdinaryId));
            receipt.Check("PG02-01", "nulls-not-distinct", counts.SequenceEqual(new object[] { 2L, 1L, 1L }) && duplicate.SqlState == "23505",
                "All and specific grants coexist; a second all grant collides on NULLS NOT DISTINCT", new { counts, duplicate });
            await transaction.RollbackAsync(token);
        }

        List<object> nulls = [];
        foreach (var table in CatalogContract.AddedTables)
            foreach (var column in table.Columns.Where(x => !x.Nullable && x.Identity.Length == 0))
                nulls.Add(new { table = table.Name, column.Name, error = await ExpectedError(connection,
                    "UPDATE " + Table(table.Name) + " SET " + Q(column.Name) + "=NULL WHERE \"Id\"=@id", "23502", null, token, P("id", ids[table.Name])) });
        receipt.Check("PG02-01", "direct-not-null", nulls.Count == CatalogContract.AddedTables.Sum(x => x.Columns.Count(c => !c.Nullable && c.Identity.Length == 0)) &&
            before == await database.Snapshot(token), "Every required nonidentity catalog column rejects NULL with23502; all original values preserved", nulls);

        var bounds = new (string Table, string Column, string[] Values)[]
        {
            ("Product", "UnitPrice", ["10000000000000", "'-Infinity'::numeric", "'Infinity'::numeric"]),
            ("ProductUnitConversion", "Factor", ["10000000000", "'-Infinity'::numeric", "'Infinity'::numeric"]),
            ("Tax", "Percentage", ["1000", "'-Infinity'::numeric", "'Infinity'::numeric"]),
            ("NumberSequence", "LastValue", ["2147483648"]),
            ("CompanySettings", "DisplayDecimals", ["32768"])
        };
        List<object> overflows = [];
        foreach (var bound in bounds)
            foreach (var value in bound.Values)
                overflows.Add(new { bound.Table, bound.Column, value, error = await ExpectedError(connection,
                    "UPDATE " + Table(bound.Table) + " SET " + Q(bound.Column) + "=" + value + " WHERE \"Id\"=@id", "22003", null, token, P("id", ids[bound.Table])) });
        receipt.Check("PG02-01", "numeric-overflow", overflows.Count == 11 && before == await database.Snapshot(token),
            "All three numeric storage ranges reject overflow/infinities; integer and smallint overflows reject22003", overflows);

        var checks = new (string Table, string Check, string[] Mutations, string[] Admitted)[]
        {
            ("Product", "UnitPrice", ["\"UnitPrice\"=-0.000001", "\"UnitPrice\"='NaN'::numeric"], ["\"UnitPrice\"=0", "\"UnitPrice\"=9999999999999.999999"]),
            ("ProductUnitConversion", "Factor", ["\"Factor\"=0", "\"Factor\"=-0.000000001", "\"Factor\"='NaN'::numeric"], ["\"Factor\"=0.000000001", "\"Factor\"=9999999999.999999999"]),
            ("Tax", "Percentage", ["\"Percentage\"=-0.000001", "\"Percentage\"=100.000001", "\"Percentage\"='NaN'::numeric"], ["\"Percentage\"=0", "\"Percentage\"=100"]),
            ("CompanySettings", "Singleton", [], []),
            ("CompanySettings", "DisplayDecimals", ["\"DisplayDecimals\"=-1", "\"DisplayDecimals\"=7"], ["\"DisplayDecimals\"=0", "\"DisplayDecimals\"=6"]),
            ("NumberSequence", "Prefix", ["\"Prefix\"=''", "\"Prefix\"='a'", "\"Prefix\"='A1'", "\"Prefix\"='A '", "\"Prefix\"='Á'", "\"Prefix\"='Ａ'", "\"Prefix\"=E'A\\n'"], ["\"Prefix\"='A'", "\"Prefix\"='ZZZZZZZZ'"]),
            ("NumberSequence", "LastValue", ["\"LastValue\"=-1"], ["\"LastValue\"=0", "\"LastValue\"=2147483647"]),
            ("UserWarehouseGrant", "Scope", ["\"AllWarehouses\"=true", "\"WarehouseId\"=NULL"], [])
        };
        foreach (var check in checks)
        {
            var name = "CK_" + check.Table + "_" + check.Check;
            List<object> failures = [];
            if (check.Check == "Singleton")
                failures.Add(await ExpectedError(connection, "INSERT INTO dbo.\"CompanySettings\" (\"Name\") VALUES ('Forbidden second singleton')", "23514", name, token));
            foreach (var mutation in check.Mutations)
                failures.Add(await ExpectedError(connection, "UPDATE " + Table(check.Table) + " SET " + mutation + " WHERE \"Id\"=@id", "23514", name, token, P("id", ids[check.Table])));
            List<object> admitted = [];
            foreach (var mutation in check.Admitted)
            {
                await using var transaction = await connection.BeginTransactionAsync(token);
                var affected = await Sql(connection, "UPDATE " + Table(check.Table) + " SET " + mutation + " WHERE \"Id\"=@id", token, P("id", ids[check.Table]));
                admitted.Add(new { mutation, affected });
                if (affected != 1) throw new InvalidOperationException("A valid boundary mutation did not reach its sentinel.");
                await transaction.RollbackAsync(token);
            }
            receipt.Check("PG02-01", "check-rejection/" + name, failures.Count == (check.Check == "Singleton" ? 1 : check.Mutations.Length) &&
                admitted.Count == check.Admitted.Length && before == await database.Snapshot(token),
                "Each forbidden boundary rejects23514 at the named check; valid endpoints accepted; transaction recovery preserves data", new { failures, admitted });
        }
    }

    private sealed record NameRace(string Operation, bool Passed, int WinnerPid, int LoserPid, int[] BlockingPids,
        Receipt.Failure Failure, string[] DurableNames);

    private static async Task<NameRace[]> ConcurrentNames(PostgresDatabase database, CancellationToken token)
    {
        List<NameRace> results = [];
        foreach (var operation in new[] { "insert", "update" })
        {
            await using var first = await database.Open(token);
            await using var second = await database.Open(token);
            await using var observer = await database.Open(token);
            var firstPid = (int)(await Row(first, "SELECT pg_catalog.pg_backend_pid()", token))[0]!;
            var secondPid = (int)(await Row(second, "SELECT pg_catalog.pg_backend_pid()", token))[0]!;
            int firstId = 0, secondId = 0;
            if (operation == "update")
            {
                firstId = await InsertName(first, "UnitMeasure", "Schema race update first", token);
                secondId = await InsertName(first, "UnitMeasure", "Schema race update second", token);
            }
            await using var firstTransaction = await first.BeginTransactionAsync(token);
            await using var secondTransaction = await second.BeginTransactionAsync(token);
            var winnerName = "Schema Straße race " + operation;
            var loserName = "schema STRASSE race " + operation;
            if (operation == "insert") firstId = await InsertName(first, "UnitMeasure", winnerName, token);
            else await Sql(first, "UPDATE dbo.\"UnitMeasure\" SET \"Name\"=@name WHERE \"Id\"=@id", token, P("name", winnerName), P("id", firstId));
            var loser = Sql(second, operation == "insert" ? "INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES (@name)" :
                "UPDATE dbo.\"UnitMeasure\" SET \"Name\"=@name WHERE \"Id\"=@id", token, P("name", loserName), P("id", secondId));
            int[] blockers = [];
            var deadline = DateTime.UtcNow.AddSeconds(10);
            while (DateTime.UtcNow < deadline && !loser.IsCompleted)
            {
                blockers = (int[])(await Row(observer, "SELECT pg_catalog.pg_blocking_pids(@pid)", token, P("pid", secondPid)))[0]!;
                if (blockers.Contains(firstPid)) break;
                await Task.Delay(25, token);
            }
            if (!blockers.Contains(firstPid)) throw new InvalidOperationException("Equivalent Name write did not demonstrate PostgreSQL blocking.");
            await firstTransaction.CommitAsync(token);
            Receipt.Failure? failure = null;
            try { await loser; }
            catch (PostgresException exception) when (exception.SqlState == "23505" && exception.ConstraintName == "UX_UnitMeasure_Name")
            { failure = Receipt.Failure.From(exception); }
            await secondTransaction.RollbackAsync(token);
            var durable = await Strings(observer, "SELECT \"Name\" FROM dbo.\"UnitMeasure\" WHERE \"Id\"=ANY(@ids) ORDER BY \"Id\"", token, P("ids", new[] { firstId, secondId }));
            var keyCount = (long)(await Row(observer, "SELECT count(*) FROM dbo.\"UnitMeasure\" WHERE dbo.\"CatalogNameKey\"(\"Name\") COLLATE pg_catalog.\"C\"=dbo.\"CatalogNameKey\"(@name) COLLATE pg_catalog.\"C\"", token,
                P("name", winnerName)))[0]!;
            string[] expected = operation == "insert" ? [winnerName] : [winnerName, "Schema race update second"];
            var passed = firstPid != secondPid && blockers.Contains(firstPid) && failure != null && keyCount == 1 && durable.SequenceEqual(expected);
            if (failure == null) throw new InvalidOperationException("The losing equivalent Name write did not reject23505.");
            results.Add(new(operation, passed, firstPid, secondPid, blockers, failure, durable));
            await Sql(observer, "DELETE FROM dbo.\"UnitMeasure\" WHERE \"Id\"=ANY(@ids)", token, P("ids", new[] { firstId, secondId }));
        }
        return results.ToArray();
    }

    private static async Task<Receipt.Failure> ExpectedError(NpgsqlConnection connection, string sql, string state, string? constraint,
        CancellationToken token, params NpgsqlParameter[] parameters)
    {
        await using var transaction = await connection.BeginTransactionAsync(token);
        try { await Sql(connection, sql, token, parameters); }
        catch (PostgresException exception) when (exception.SqlState == state && (constraint == null || exception.ConstraintName == constraint))
        {
            await transaction.RollbackAsync(token);
            return Receipt.Failure.From(exception);
        }
        throw new InvalidOperationException("Expected PostgreSQL failure did not occur: " + state + "/" + constraint);
    }

    private static async Task Upgrade(PostgresDatabase fresh, Receipt receipt, ApplicationArtifact current, ApplicationArtifact baseline,
        string report, CancellationToken token)
    {
        baseline.Verify();
        receipt.Check("PG02-02", "baseline-artifact", baseline.SourceSha == "65cc659bf12c3a7572edf8b119c77ca340890e1e" &&
            current.SourceSha != baseline.SourceSha && current.AssemblySha256 != baseline.AssemblySha256 && !ArtifactPreflight.Same(current.Directory, baseline.Directory),
            "Newly rebuilt exact published PG01 source65cc659, with its own verified hashes and separate current publication", new { current, baseline });
        var upgrade = new PostgresDatabase(receipt, disposable: true, failureProbe: false, purpose: "upgrade");
        try
        {
            await upgrade.Create(token);
            ProcessFact baselineProcess;
            await using (var migrate = ApplicationProcess.Migration(receipt, report, "baseline-migrate", baseline, upgrade.ConnectionString))
            {
                var exit = await migrate.Wait(token);
                baselineProcess = migrate.Fact;
                receipt.Check("PG02-02", "baseline-real-migrate", exit == 0 && migrate.SelectedVersions().SequenceEqual(FoundationContract.Versions) && Bound(migrate, baseline),
                    "The separate verified baseline application actually migrates the owned upgrade database", new { exit, versions = migrate.SelectedVersions(), process = migrate.Fact });
            }
            receipt.Check("PG02-02", "baseline-process-released", baselineProcess.ExitCode == 0 && baselineProcess.StreamsDrained && baselineProcess.CleanupAttempted,
                "Baseline process disposed before upgrade population/current migration; its original temporary copy remains owned until final cleanup", baselineProcess);
            var baselineVersions = await upgrade.Versions(token);
            receipt.Check("PG02-02", "baseline-five-versions", VersionIds(baselineVersions).SequenceEqual(FoundationContract.Versions), FoundationContract.Versions, baselineVersions);
            var sentinels = await PopulateFoundationSentinels(upgrade, token);
            int[] expectedSentinels = [702, 712, 722, 732, 742, 752, 762, 772];
            receipt.Check("PG02-02", "baseline-populated-sentinels", sentinels.SequenceEqual(expectedSentinels), expectedSentinels, sentinels);
            await PreflightBeforeMigrate(upgrade, receipt, current, report, token);
            var foundationBefore = JsonSerializer.Deserialize<Dictionary<string, string>>(await upgrade.Snapshot(token, PostgresStage.PG01, includeIdentityState: true), Receipt.Json)!;
            receipt.Facts["upgradeFoundationBefore"] = foundationBefore;
            ProcessFact currentProcess;
            await using (var migrate = ApplicationProcess.Migration(receipt, report, "candidate-upgrade", current, upgrade.ConnectionString))
            {
                var exit = await migrate.Wait(token);
                currentProcess = migrate.Fact;
                var afterVersions = await upgrade.Versions(token);
                receipt.Check("PG02-02", "upgrade-seven-versions", exit == 0 && Bound(migrate, current) && migrate.SelectedVersions().SequenceEqual(CatalogContract.Versions) &&
                    VersionIds(afterVersions).SequenceEqual(CatalogContract.Versions), CatalogContract.Versions, new { exit, versions = afterVersions, process = migrate.Fact });
            }
            var foundationAfter = JsonSerializer.Deserialize<Dictionary<string, string>>(await upgrade.Snapshot(token, PostgresStage.PG01, includeIdentityState: true), Receipt.Json)!;
            receipt.Check("PG02-02", "upgrade-foundation-rows", FoundationContract.Tables.Where(x => x.Name != "VersionInfo").All(x => foundationBefore[x.Name] == foundationAfter[x.Name]),
                foundationBefore.Where(x => !x.Key.StartsWith("identity/", StringComparison.Ordinal) && x.Key is not ("VersionInfo" or "schema")),
                foundationAfter.Where(x => !x.Key.StartsWith("identity/", StringComparison.Ordinal) && x.Key is not ("VersionInfo" or "schema")));
            receipt.Check("PG02-02", "upgrade-foundation-metadata", foundationBefore["schema"] == foundationAfter["schema"], foundationBefore["schema"], foundationAfter["schema"]);
            receipt.Check("PG02-02", "upgrade-foundation-identities", foundationBefore.Where(x => x.Key.StartsWith("identity/", StringComparison.Ordinal)).All(x => foundationAfter[x.Key] == x.Value),
                foundationBefore.Where(x => x.Key.StartsWith("identity/", StringComparison.Ordinal)), foundationAfter.Where(x => x.Key.StartsWith("identity/", StringComparison.Ordinal)));
            var upgradedVersions = await upgrade.Versions(token);
            receipt.Check("PG02-02", "upgrade-versioninfo-preserved", upgradedVersions.Take(5).SequenceEqual(baselineVersions), baselineVersions, upgradedVersions.Take(5));
            var freshShape = JsonSerializer.Deserialize<Dictionary<string, string>>(await fresh.Snapshot(token), Receipt.Json)!;
            var upgradeShape = JsonSerializer.Deserialize<Dictionary<string, string>>(await upgrade.Snapshot(token), Receipt.Json)!;
            receipt.Check("PG02-02", "upgrade-schema", freshShape["schema"] == upgradeShape["schema"] && freshShape["functions"] == upgradeShape["functions"],
                new { schema = freshShape["schema"], functions = freshShape["functions"], independentFreshOracle = "PG02-01 and mapped PG01-04 schema checks" },
                new { schema = upgradeShape["schema"], functions = upgradeShape["functions"] });
            receipt.Check("PG02-02", "distinct-process-identities", baselineProcess.Id != currentProcess.Id &&
                baselineProcess.Artifact == baseline && currentProcess.Artifact == current && baselineProcess.WorkingDirectory != currentProcess.WorkingDirectory &&
                baselineProcess.ContentRoot == baseline.Directory && currentProcess.ContentRoot == current.Directory,
                "Separate baseline/current processes, content roots, source/DLL/manifest identities", new { baselineProcess, currentProcess });
        }
        finally { await upgrade.Cleanup(); }
    }

    private static async Task<int[]> PopulateFoundationSentinels(PostgresDatabase database, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var identityTables = new[] { ("Users", "UserId", 701), ("Languages", "Id", 711), ("Roles", "RoleId", 721),
            ("UserPermissions", "UserPermissionId", 731), ("RolePermissions", "RolePermissionId", 741), ("UserRoles", "UserRoleId", 751),
            ("UserPreferences", "UserPreferenceId", 761), ("Exceptions", "Id", 771) };
        foreach (var (table, key, state) in identityTables)
            await Row(connection, "SELECT pg_catalog.setval(pg_catalog.pg_get_serial_sequence(@table,@key),@state,true)", token,
                P("table", Table(table)), P("key", key), P("state", (long)state));
        var user = Convert.ToInt32((await Row(connection, """
            INSERT INTO dbo."Users" ("Username","DisplayName","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername")
            SELECT 'schema-upgrade','PG01 upgrade sentinel','site',"PasswordHash","PasswordSalt",TIMESTAMP '2020-01-02 03:04:05',1,1,'SCHEMA-UPGRADE'
            FROM dbo."Users" WHERE "UserId"=1 RETURNING "UserId"
            """, token))[0], CultureInfo.InvariantCulture);
        var language = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"Languages\" (\"LanguageId\",\"LanguageName\") VALUES ('zz-UP','PG01 upgrade') RETURNING \"Id\"", token))[0], CultureInfo.InvariantCulture);
        var role = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"Roles\" (\"RoleName\") VALUES ('PG01 upgrade role') RETURNING \"RoleId\"", token))[0], CultureInfo.InvariantCulture);
        var permission = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\") VALUES (@user,'Administration:Translation') RETURNING \"UserPermissionId\"", token, P("user", user)))[0], CultureInfo.InvariantCulture);
        var rolePermission = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"RolePermissions\" (\"RoleId\",\"PermissionKey\") VALUES (@role,'Administration:Translation') RETURNING \"RolePermissionId\"", token, P("role", role)))[0], CultureInfo.InvariantCulture);
        var membership = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"UserRoles\" (\"UserId\",\"RoleId\") VALUES (@user,@role) RETURNING \"UserRoleId\"", token, P("user", user), P("role", role)))[0], CultureInfo.InvariantCulture);
        var preference = Convert.ToInt32((await Row(connection, "INSERT INTO dbo.\"UserPreferences\" (\"UserId\",\"PreferenceType\",\"Name\",\"Value\") VALUES (@user,'SchemaUpgrade','Sentinel','Giữ nguyên • PG01') RETURNING \"UserPreferenceId\"", token, P("user", user)))[0], CultureInfo.InvariantCulture);
        var exception = Convert.ToInt32((await Row(connection, """
            INSERT INTO dbo."Exceptions" ("GUID","ApplicationName","MachineName","CreationDate","Type")
            VALUES ('f67ae116-0679-43f0-9782-964eb097a036','PG01 upgrade','loopback',TIMESTAMP '2020-01-02 03:04:05','SchemaUpgradeSentinel') RETURNING "Id"
            """, token))[0], CultureInfo.InvariantCulture);
        return [user, language, role, permission, rolePermission, membership, preference, exception];
    }

    private static async Task PopulatedRepeat(PostgresDatabase database, Receipt receipt, ApplicationArtifact current, string report, CancellationToken token)
    {
        var before = await database.Snapshot(token, includeIdentityState: true);
        var versions = await database.Versions(token);
        receipt.Facts["populatedSchemaBaseline"] = JsonSerializer.Deserialize<JsonElement>(before);
        await using (var repeat = ApplicationProcess.Migration(receipt, report, "current-repeat", current, database.ConnectionString))
        {
            var exit = await repeat.Wait(token);
            var after = await database.Snapshot(token, includeIdentityState: true);
            var versionRows = await database.Versions(token);
            var passed = exit == 0 && repeat.SelectedVersions().SequenceEqual(CatalogContract.Versions) && Bound(repeat, current) && before == after && versions.SequenceEqual(versionRows);
            receipt.Check("PG01-05", "repeat-migrate", passed, "Real current repeat exits0 with the seven reviewed IDs and preserves populated database", new { exit, after, versionRows, process = repeat.Fact });
            receipt.Check("PG01-05", "repeat-preservation", before == after && versions.SequenceEqual(versionRows), new { before, versions }, new { after, versionRows });
            receipt.Check("PG02-02", "current-repeat", passed, "Populated catalog/foundation rows, schema, functions, identity states and VersionInfo unchanged", new { exit, after, versionRows });
        }
        await using (var server = ApplicationProcess.Serve(receipt, report, "current-start", current, database.ConnectionString))
        {
            await server.Ready(token);
            var after = await database.Snapshot(token, includeIdentityState: true);
            var startedVersions = await database.Versions(token);
            var unchanged = before == after && versions.SequenceEqual(startedVersions);
            receipt.Check("PG01-05", "startup-preservation", unchanged, before, after);
            receipt.Check("PG02-02", "current-start", unchanged && !server.HasExited && server.Fact.Artifact == current,
                "Current process is ready and preserves the populated stage", new { after, process = server.Fact });
        }
        await using (var server = ApplicationProcess.Serve(receipt, report, "current-restart", current, database.ConnectionString))
        {
            await server.Ready(token);
            var after = await database.Snapshot(token, includeIdentityState: true);
            var restartedVersions = await database.Versions(token);
            var unchanged = before == after && versions.SequenceEqual(restartedVersions);
            receipt.Check("PG01-05", "restart-preservation", unchanged, before, after);
            receipt.Check("PG02-02", "current-restart", unchanged && !server.HasExited && server.Fact.Artifact == current,
                "A separate restarted current process preserves every populated stage fact", new { after, process = server.Fact });
        }
    }

    private static async Task PreflightBeforeMigrate(PostgresDatabase database, Receipt receipt, ApplicationArtifact current, string report, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        await Sql(connection, "CREATE TABLE dbo.\"InventoryLedger\" (\"Id\" integer)", token);
        var before = await StageFingerprint(connection, token);
        var foundationBefore = await database.Snapshot(token, PostgresStage.PG01, includeIdentityState: true);
        await using (var rejected = ApplicationProcess.Migration(receipt, report, "preflight-rejected", current, database.ConnectionString))
        {
            var exit = await rejected.Wait(token);
            var after = await StageFingerprint(connection, token);
            var foundationAfter = await database.Snapshot(token, PostgresStage.PG01, includeIdentityState: true);
            var stderr = File.ReadAllText(rejected.Fact.Stderr);
            var versions = VersionIds(await database.Versions(token));
            receipt.Check("PG02-06", "preflight-before-migrate", exit == 1 && Bound(rejected, current) && before == after && foundationBefore == foundationAfter &&
                versions.SequenceEqual(FoundationContract.Versions) && stderr.Contains(CompatibilityCode, StringComparison.Ordinal),
                "A real candidate migrate rejects unsupported PG01 source before adding either pending migration; schema, foundation rows/identities and versions unchanged",
                new { exit, before, after, foundationBefore, foundationAfter, versions, stderr, process = rejected.Fact });
        }
        await Sql(connection, "DROP TABLE dbo.\"InventoryLedger\"", token);
    }

    private static void Guard(NpgsqlConnection connection, string method)
    {
        var type = typeof(DataMigrations).Assembly.GetType("MyWHMS.AppServices.PostgresSchemaContract", throwOnError: false);
        var guard = type?.GetMethod(method, BindingFlags.Public | BindingFlags.Static, [typeof(IDbConnection)])
            ?? throw new InvalidOperationException("Required production schema guard is missing: " + method);
        try { guard.Invoke(null, [connection]); }
        catch (TargetInvocationException exception) when (exception.InnerException != null)
        { System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(exception.InnerException).Throw(); }
    }

    private static Receipt.Failure? GuardRejection(NpgsqlConnection connection, string method)
    {
        try { Guard(connection, method); }
        catch (ValidationError exception) when (exception.ErrorCode == CompatibilityCode) { return Receipt.Failure.From(exception); }
        return null;
    }

    private static async Task MigrationStageRejections(PostgresDatabase database, Receipt receipt, ApplicationArtifact current, string report, CancellationToken token)
    {
        await using var connection = await database.Open(token);
        var original = await StageFingerprint(connection, token);
        foreach (var stage in CatalogContract.SourceStages)
        {
            await using var transaction = await connection.BeginTransactionAsync(token);
            await CreateIndependentStage(connection, stage, token);
            var before = await StageFingerprint(connection, token);
            Guard(connection, "ValidateMigrationInput");
            var full = stage.PrefixLength == 7;
            var rejected = full ? null : GuardRejection(connection, "RequireCatalogStage");
            if (full) Guard(connection, "RequireCatalogStage");
            var after = await StageFingerprint(connection, token);
            await transaction.RollbackAsync(token);
            receipt.Check("PG02-06", "source-prefix/" + stage.PrefixLength, before == after && (full || rejected != null) && original == await StageFingerprint(connection, token),
                "Exact independently built prefix admits migration input; only seven-version current stage admits live catalog use; neither call mutates state",
                new { stage.PrefixLength, stage.Versions, before, after, currentStageRejected = rejected });
        }

        List<object> guardObservations = [];
        receipt.Facts["schemaGuardNegatives"] = guardObservations;
        async Task<object> RejectMutation(string id, string sql, int prefix = 7)
        {
            await using var transaction = await connection.BeginTransactionAsync(token);
            if (prefix != 7 || id == "name-index-numeric-cast")
                await CreateIndependentStage(connection, CatalogContract.SourceStages[prefix], token);
            object? changedIndexSemantics = null;
            var indexSemanticsVerified = true;
            if (id == "name-index-numeric-cast")
            {
                // A full independent stage supplies an empty table, so existing
                // ordinary names cannot prevent construction of the altered index.
                var approvedWrites = await Sql(connection, "INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Each'),('01'),('1')", token);
                var approvedNames = await Strings(connection, "SELECT \"Name\" FROM dbo.\"UnitMeasure\" ORDER BY \"Name\" COLLATE pg_catalog.\"C\"", token);
                // Index construction may evaluate recently deleted tuples. Recreate
                // the independent stage so the altered index scans a new relation.
                await CreateIndependentStage(connection, CatalogContract.SourceStages[prefix], token);
                await Sql(connection, sql, token);
                var definition = (string)(await Row(connection, "SELECT pg_catalog.pg_get_indexdef('dbo.\"UX_UnitMeasure_Name\"'::regclass)", token))[0]!;
                var ordinaryNameError = await ExpectedStatementError(connection,
                    "INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('Each')", "22P02", null, token);
                var numericWrite = await Sql(connection, "INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('01')", token);
                var numericSpellingError = await ExpectedStatementError(connection,
                    "INSERT INTO dbo.\"UnitMeasure\" (\"Name\") VALUES ('1')", "23505", "UX_UnitMeasure_Name", token);
                var alteredNames = await Strings(connection, "SELECT \"Name\" FROM dbo.\"UnitMeasure\" ORDER BY \"Name\" COLLATE pg_catalog.\"C\"", token);
                Receipt.Failure? observerError = null;
                try { await PostgresDatabase.ObserveIndexes(connection, "UnitMeasure", token, PostgresStage.PG02); }
                catch (InvalidOperationException exception) when (exception.Message ==
                    "Unexpected invalid, partial or expression index: dbo.UnitMeasure.UX_UnitMeasure_Name.")
                { observerError = Receipt.Failure.From(exception); }
                string[] expectedApprovedNames = ["01", "1", "Each"];
                string[] expectedAlteredNames = ["01"];
                indexSemanticsVerified = approvedWrites == 3 && approvedNames.SequenceEqual(expectedApprovedNames) &&
                    numericWrite == 1 && alteredNames.SequenceEqual(expectedAlteredNames) && observerError != null;
                changedIndexSemantics = new { approvedWrites, approvedNames, definition, ordinaryNameError,
                    numericWrite, numericSpellingError, alteredNames, observerError };
            }
            else await Sql(connection, sql, token);
            Receipt.Failure? changedCheckSemantics = null;
            if (id == "grant-check-grouping")
            {
                // PG02-01/nulls-not-distinct already proves an all grant is admitted
                // by the approved shape. This regrouping rejects that same shape.
                changedCheckSemantics = await ExpectedStatementError(connection,
                    "INSERT INTO dbo.\"UserWarehouseGrant\" (\"UserId\",\"AllWarehouses\") VALUES (1,true)",
                    "23514", "CK_UserWarehouseGrant_Scope", token);
            }
            var before = await StageFingerprint(connection, token);
            var inputError = GuardRejection(connection, "ValidateMigrationInput");
            var currentError = GuardRejection(connection, "RequireCatalogStage");
            var after = await StageFingerprint(connection, token);
            await transaction.RollbackAsync(token);
            var restored = original == await StageFingerprint(connection, token);
            var observation = new { id, prefix, changedIndexSemantics, changedCheckSemantics, inputError, currentError, before, after, restored };
            guardObservations.Add(observation);
            receipt.Save();
            if (inputError == null || currentError == null || before != after || !restored || !indexSemanticsVerified)
                throw new InvalidOperationException("Stage rejection or state preservation failed: " + id);
            return observation;
        }
        var mutations = new (string Id, string Sql)[]
        {
            ("duplicate-version", "ALTER TABLE dbo.\"VersionInfo\" DROP CONSTRAINT IF EXISTS \"UC_Version\"; DROP INDEX IF EXISTS dbo.\"UC_Version\"; INSERT INTO dbo.\"VersionInfo\" SELECT * FROM dbo.\"VersionInfo\" WHERE \"Version\"=20141103140000"),
            ("version-gap", "DELETE FROM dbo.\"VersionInfo\" WHERE \"Version\"=20141111113000"),
            ("unknown-version", "INSERT INTO dbo.\"VersionInfo\" (\"Version\",\"AppliedOn\",\"Description\") VALUES (20141201000000,TIMESTAMP '2020-01-01','Unknown fixture migration')"),
            ("later-version-no-table", "INSERT INTO dbo.\"VersionInfo\" (\"Version\",\"AppliedOn\",\"Description\") VALUES (20990101000000,TIMESTAMP '2020-01-01','Unsupported later stage')"),
            ("business-without-versioninfo", "DROP TABLE dbo.\"VersionInfo\""),
            ("missing-current-table", "DROP TABLE dbo.\"NumberSequence\""),
            ("public-shadow", "CREATE TABLE public.\"Warehouse\" (\"Id\" integer)"),
            ("partitioned-relation", "DROP TABLE dbo.\"Warehouse\" CASCADE; CREATE TABLE dbo.\"Warehouse\" (\"Id\" integer,\"Name\" varchar(120),\"Description\" varchar(500)) PARTITION BY RANGE (\"Id\")"),
            ("foreign-relation", "DROP TABLE dbo.\"Warehouse\" CASCADE; CREATE FOREIGN DATA WRAPPER whms_schema_probe NO HANDLER NO VALIDATOR; CREATE SERVER whms_schema_probe FOREIGN DATA WRAPPER whms_schema_probe; CREATE FOREIGN TABLE dbo.\"Warehouse\" (\"Id\" integer,\"Name\" varchar(120),\"Description\" varchar(500)) SERVER whms_schema_probe"),
            ("view-relation", "DROP TABLE dbo.\"Warehouse\" CASCADE; CREATE VIEW dbo.\"Warehouse\" AS SELECT 1 AS \"Id\",'Fixture'::varchar(120) AS \"Name\",NULL::varchar(500) AS \"Description\""),
            ("materialized-view-relation", "DROP TABLE dbo.\"Warehouse\" CASCADE; CREATE MATERIALIZED VIEW dbo.\"Warehouse\" AS SELECT 1 AS \"Id\",'Fixture'::varchar(120) AS \"Name\",NULL::varchar(500) AS \"Description\""),
            ("later-ledger-no-version", "CREATE TABLE dbo.\"InventoryLedger\" (\"Id\" integer)"),
            ("later-operation-no-version", "CREATE TABLE dbo.\"InventoryOperation\" (\"Id\" integer)"),
            ("confirmed-document-no-version", "CREATE TABLE dbo.\"InventoryDocument\" (\"Id\" integer,\"State\" integer); CREATE TABLE dbo.\"InventoryDocumentLine\" (\"Id\" integer,\"ProductId\" integer)")
        };
        foreach (var (id, sql) in mutations)
        {
            var observed = await RejectMutation(id, sql);
            receipt.Check("PG02-06", id, observed != null, "Both guard entries reject with PostgresSchemaIncompatible and leave source state unchanged", observed);
        }
        var prefixMutations = new (int Prefix, string Id, string Sql)[]
        {
            (1, "initial-language", "DROP TABLE dbo.\"Languages\""),
            (2, "permission-membership", "DROP TABLE dbo.\"UserRoles\""),
            (3, "preference", "DROP TABLE dbo.\"UserPreferences\""),
            (4, "exception", "DROP TABLE dbo.\"Exceptions\""),
            (5, "normalized-username", "ALTER TABLE dbo.\"Users\" DROP COLUMN \"NormalizedUsername\""),
            (5, "normalized-email", "ALTER TABLE dbo.\"Users\" DROP COLUMN \"NormalizedEmail\""),
            (5, "normalized-index", "DROP INDEX dbo.\"IX_Users_NormalizedUsername\""),
            (5, "normalized-nullability", "ALTER TABLE dbo.\"Users\" ALTER COLUMN \"NormalizedUsername\" DROP NOT NULL"),
            (6, "key-function", "DROP FUNCTION dbo.\"CatalogNameKey\"(text) CASCADE"),
            (6, "key-expression", "DROP INDEX dbo.\"UX_UnitMeasure_Name\"; CREATE UNIQUE INDEX \"UX_UnitMeasure_Name\" ON dbo.\"UnitMeasure\" (lower(\"Name\"))"),
            (7, "name-index-numeric-cast", "DROP INDEX dbo.\"UX_UnitMeasure_Name\"; CREATE UNIQUE INDEX \"UX_UnitMeasure_Name\" ON dbo.\"UnitMeasure\" ((dbo.\"CatalogNameKey\"(((\"Name\")::numeric)::text) COLLATE pg_catalog.\"C\"))"),
            (6, "catalog-column", "ALTER TABLE dbo.\"Product\" DROP COLUMN \"BaseUnitMeasureId\" CASCADE"),
            (7, "identity-always", "ALTER TABLE dbo.\"Warehouse\" ALTER COLUMN \"Id\" SET GENERATED BY DEFAULT"),
            (7, "grant-reference", "ALTER TABLE dbo.\"UserWarehouseGrant\" DROP CONSTRAINT \"FK_UserWarehouseGrant_WarehouseId\""),
            (7, "name-function-semantics", "CREATE OR REPLACE FUNCTION dbo.\"CatalogNameKey\"(input_name text) RETURNS text LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE RETURN pg_catalog.lower(input_name)"),
            (7, "grant-unique-null-semantics", "DROP INDEX dbo.\"UX_UserWarehouseGrant_UserId_WarehouseId\"; CREATE UNIQUE INDEX \"UX_UserWarehouseGrant_UserId_WarehouseId\" ON dbo.\"UserWarehouseGrant\" (\"UserId\",\"WarehouseId\")"),
            (7, "grant-check-grouping", "ALTER TABLE dbo.\"UserWarehouseGrant\" DROP CONSTRAINT \"CK_UserWarehouseGrant_Scope\"; ALTER TABLE dbo.\"UserWarehouseGrant\" ADD CONSTRAINT \"CK_UserWarehouseGrant_Scope\" CHECK ((\"AllWarehouses\" AND \"WarehouseId\" IS NULL OR NOT \"AllWarehouses\") AND \"WarehouseId\" IS NOT NULL)"),
            (7, "extra-sequence", "CREATE SEQUENCE dbo.\"UnexpectedSequence\""),
            (7, "public-view", "CREATE VIEW public.\"Product\" AS SELECT 1 AS \"Id\"")
        };
        List<object> prefixFailures = [];
        foreach (var (prefix, id, sql) in prefixMutations) prefixFailures.Add(await RejectMutation(id, sql, prefix));
        receipt.Check("PG02-06", "missing-prefix-object", prefixFailures.Count == prefixMutations.Length,
            "Every applied prefix requires its reviewed relation/column/index/function/FK/identity object state", prefixFailures);
    }

    private static async Task CreateIndependentStage(NpgsqlConnection connection, CatalogContract.SourceStage stage, CancellationToken token)
    {
        await Sql(connection, "DROP SCHEMA dbo CASCADE; CREATE SCHEMA dbo", token);
        if (stage.NameFunction)
            await Sql(connection, "CREATE FUNCTION dbo.\"CatalogNameKey\"(input_name text) RETURNS text LANGUAGE sql IMMUTABLE STRICT PARALLEL SAFE " + CatalogContract.NameFunctionBody, token);
        foreach (var table in stage.Tables)
        {
            var columns = table.Columns.Select(column => Q(column.Name) + " " + column.Type + (column.Identity == "a" ? " GENERATED ALWAYS AS IDENTITY" : "") +
                (column.Nullable ? "" : " NOT NULL") + (column.Default == null ? "" : " DEFAULT " + column.Default));
            await Sql(connection, "CREATE TABLE " + Table(table.Name) + " (" + string.Join(',', columns) + (table.PrimaryKey == null ? "" : ", PRIMARY KEY (" + Q(table.PrimaryKey) + ")") + ")", token);
        }
        foreach (var table in stage.Tables)
        {
            foreach (var index in table.Indexes)
            {
                var expression = index.Expression == null ? string.Join(',', index.Columns.Split(',').Select(key => Q(key.Split(' ')[0]) + " " + key.Split(' ')[1])) :
                    "(dbo.\"CatalogNameKey\"(\"Name\") COLLATE pg_catalog.\"C\")";
                await Sql(connection, "CREATE " + (index.Unique ? "UNIQUE " : "") + "INDEX " + Q(index.Name) + " ON " + Table(table.Name) + " (" + expression + ")" +
                    (index.NullsNotDistinct ? " NULLS NOT DISTINCT" : ""), token);
            }
            foreach (var key in table.ForeignKeys)
                await Sql(connection, "ALTER TABLE " + Table(table.Name) + " ADD CONSTRAINT " + Q(key.Name) + " FOREIGN KEY (" + string.Join(',', key.Column.Split(',').Select(Q)) + ") REFERENCES " +
                    Table(key.Target) + " (" + string.Join(',', key.TargetColumn.Split(',').Select(Q)) + ")" + (key.DeleteAction == "c" ? " ON DELETE CASCADE" : ""), token);
            foreach (var check in table.Checks ?? [])
                await Sql(connection, "ALTER TABLE " + Table(table.Name) + " ADD CONSTRAINT " + Q(check.Name) + " CHECK (" + check.Predicate + ")", token);
        }
        foreach (var version in stage.Versions)
            await Sql(connection, "INSERT INTO dbo.\"VersionInfo\" (\"Version\",\"AppliedOn\",\"Description\") VALUES (@version,TIMESTAMP '2020-01-01','Independent source-stage fixture')", token, P("version", version));
    }

    private static async Task<string> StageFingerprint(NpgsqlConnection connection, CancellationToken token)
    {
        var metadata = (string)(await Row(connection, """
            SELECT jsonb_build_object(
                'relations',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,c.relkind) ORDER BY n.nspname,c.relname)
                    FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname IN ('dbo','public')),
                'columns',(SELECT jsonb_agg(jsonb_build_array(n.nspname,c.relname,a.attname,pg_catalog.format_type(a.atttypid,a.atttypmod),a.attnotnull,a.attidentity,pg_catalog.pg_get_expr(d.adbin,d.adrelid)) ORDER BY n.nspname,c.relname,a.attnum)
                    FROM pg_catalog.pg_attribute a JOIN pg_catalog.pg_class c ON c.oid=a.attrelid JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace LEFT JOIN pg_catalog.pg_attrdef d ON d.adrelid=c.oid AND d.adnum=a.attnum WHERE n.nspname IN ('dbo','public') AND a.attnum>0 AND NOT a.attisdropped),
                'constraints',(SELECT jsonb_agg(jsonb_build_array(n.nspname,t.relname,c.conname,pg_catalog.pg_get_constraintdef(c.oid)) ORDER BY n.nspname,t.relname,c.conname)
                    FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class t ON t.oid=c.conrelid JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace WHERE n.nspname IN ('dbo','public')),
                'indexes',(SELECT jsonb_agg(jsonb_build_array(schemaname,tablename,indexname,indexdef) ORDER BY schemaname,tablename,indexname) FROM pg_catalog.pg_indexes WHERE schemaname IN ('dbo','public')),
                'functions',(SELECT jsonb_agg(pg_catalog.pg_get_functiondef(p.oid) ORDER BY p.proname) FROM pg_catalog.pg_proc p JOIN pg_catalog.pg_namespace n ON n.oid=p.pronamespace WHERE n.nspname='dbo'))::text
            """, token))[0]!;
        var versionTable = (bool)(await Row(connection, "SELECT EXISTS(SELECT 1 FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace WHERE n.nspname='dbo' AND c.relname='VersionInfo' AND c.relkind='r')", token))[0]!;
        var rows = versionTable ? (string)(await Row(connection, "SELECT COALESCE(jsonb_agg(to_jsonb(v) ORDER BY \"Version\"),'[]'::jsonb)::text FROM dbo.\"VersionInfo\" v", token))[0]! : "no VersionInfo";
        return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(metadata + "\n" + rows))).ToLowerInvariant();
    }

    // Called after real process/database cleanup. The adapter performs its original
    // token-guarded scratch removal after this executable exits and records that fact.
    public static void CompleteHarness(Receipt receipt)
    {
        var planPath = receipt.ArtifactPlanPath ?? throw new InvalidOperationException("Missing artifact plan.");
        var plan = JsonSerializer.Deserialize<ArtifactPlan>(File.ReadAllText(planPath), Receipt.Json)
            ?? throw new InvalidOperationException("Missing artifact plan content.");
        var report = Path.GetDirectoryName(planPath)!;
        plan.Verify(receipt.Stage, receipt.CheckSet, report, receipt.ArtifactSourceSha);
        using var currentManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(plan.Current.Directory)!, "publish-provenance.json")));
        using var baselineManifest = JsonDocument.Parse(File.ReadAllText(Path.Combine(Path.GetDirectoryName(plan.Baseline!.Directory)!, "publish-provenance.json")));
        var currentInputs = currentManifest.RootElement.GetProperty("buildContext").GetProperty("inputs");
        var baselineInputs = baselineManifest.RootElement.GetProperty("buildContext").GetProperty("inputs");
        receipt.Check("PG02-14", "artifact-source-profile", receipt.CurrentArtifact == plan.Current &&
            Receipt.Hash(typeof(DataMigrations).Assembly.Location) == plan.Current.AssemblySha256 &&
            currentInputs.GetProperty("sourceSha").GetString() == receipt.ArtifactSourceSha &&
            currentInputs.GetProperty("buildProfile").GetProperty("name").GetString() == "Default" &&
            currentInputs.GetProperty("buildProperties").GetProperty("configuration").GetString() == "Release",
            "Loaded current application matches its verified source/DLL/manifest and Default/Release publication", plan.Current);
        receipt.Check("PG02-14", "baseline-source-artifact", receipt.BaselineArtifact == plan.Baseline &&
            plan.Baseline.SourceSha == "65cc659bf12c3a7572edf8b119c77ca340890e1e" && plan.Current.SourceSha != plan.Baseline.SourceSha &&
            baselineInputs.GetProperty("sourceSha").GetString() == plan.Baseline.SourceSha &&
            baselineManifest.RootElement.GetProperty("buildContext").GetProperty("activeToolchainSourceSha").GetString() == plan.BaselineToolchainSourceRef,
            "Exact original PG01 source, separately rebuilt/verified provenance and bound baseline process input", plan.Baseline);

        static string[] Locks(JsonElement inputs) => inputs.GetProperty("dependencyInputs").EnumerateArray()
            .Where(x => x.GetProperty("path").GetString()!.EndsWith("lock.json", StringComparison.Ordinal))
            .Select(x => x.GetProperty("path").GetString() + "|" + x.GetProperty("blob").GetString()).ToArray();
        var locks = Locks(currentInputs);
        var priorLocks = Locks(baselineInputs);
        using var dependencies = JsonDocument.Parse(File.ReadAllText(plan.Current.File("MyWHMS.Web.deps.json")));
        var libraries = dependencies.RootElement.GetProperty("libraries");
        using var browser = JsonDocument.Parse(File.ReadAllText(Path.Combine(plan.SourceRepository, "tests/masterdata/Browser/package.json")));
        bool ExactPins(JsonElement inputs) => inputs.GetProperty("pins").GetProperty("sdk").GetString() == "10.0.405" &&
            inputs.GetProperty("pins").GetProperty("runtime").GetString() == "10.0.16" &&
            inputs.GetProperty("pins").GetProperty("tfm").GetString() == "net10.0" &&
            inputs.GetProperty("toolVersions").GetProperty("node").GetString() == "24.23.0" &&
            inputs.GetProperty("toolVersions").GetProperty("npm").GetString() == "11.21.3" &&
            inputs.GetProperty("buildProperties").GetProperty("lockedRestore").GetBoolean();
        receipt.Check("PG02-14", "exact-toolchain-locks", ExactPins(currentInputs) && ExactPins(baselineInputs) &&
            Environment.Version.ToString() == "10.0.16" && locks.Length >= 3 && locks.SequenceEqual(priorLocks) &&
            libraries.TryGetProperty("Npgsql/10.0.3", out _) && libraries.TryGetProperty("FluentMigrator.Runner.Postgres/8.0.1", out _) &&
            libraries.TryGetProperty("Serenity.Net.Web/10.12.1", out _) &&
            browser.RootElement.GetProperty("dependencies").GetProperty("playwright").GetString() == "1.65.1",
            "Exact declared/effective toolchain, actual dependency graph, locked restore and unchanged source lock blobs",
            // The receipt outlives this method's disposed manifest documents.
            new { currentPins = currentInputs.GetProperty("pins").Clone(), baselinePins = baselineInputs.GetProperty("pins").Clone(), locks, priorLocks });

        using var adapter = JsonDocument.Parse(File.ReadAllText(Path.Combine(report, "postgres-smoke.json")));
        var sourceDirectory = Path.Combine(plan.SourceRepository, "tests/postgres");
        var sourceFiles = Directory.GetFiles(sourceDirectory).Where(x => Path.GetExtension(x) is ".cs" or ".csproj").Order(StringComparer.Ordinal).ToArray();
        var declared = adapter.RootElement.GetProperty("fixtureInputs").EnumerateArray().ToDictionary(x => x.GetProperty("path").GetString()!, x => x.GetProperty("sha256").GetString()!, StringComparer.Ordinal);
        var actualInputs = sourceFiles.Select(path => new
        {
            path = "tests/postgres/" + Path.GetFileName(path), source = Receipt.Hash(path),
            copied = Receipt.Hash(Path.Combine(plan.ScratchPath, "compile", Path.GetFileName(path)))
        }).ToArray();
        receipt.Check("PG02-14", "fixture-input-hashes", actualInputs.Length == declared.Count &&
            actualInputs.All(x => declared.TryGetValue(x.path, out var hash) && x.source == hash && x.copied == hash) &&
            plan.FixtureAssemblySha256 == Receipt.Hash(typeof(Program).Assembly.Location) &&
            adapter.RootElement.GetProperty("fixtureSourceSha").GetString() == receipt.FixtureSourceSha,
            "Every copied fixture source and loaded fixture assembly matches the adapter's retained input identities", new { actualInputs, plan.FixtureAssemblySha256 });
        var expected = Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Schema));
        var full = Receipt.Vector(CatalogContract.Required(PostgresCheckSet.Full));
        receipt.Check("PG02-14", "closed-required-ledger", receipt.RequiredVector.SequenceEqual(expected) && expected.Length == 170 &&
            expected.Distinct(StringComparer.Ordinal).Count() == expected.Length && expected.All(x => full.Contains(x, StringComparer.Ordinal)) &&
            !receipt.Required.ContainsKey("PG02-12") && !receipt.Required.ContainsKey("PG02-13"),
            "Exact independently declared 170-row Schema vector; no required rows dropped and external obligations remain separate", expected);
        receipt.Check("PG02-14", "focused-ineligible", receipt.CheckSet == PostgresCheckSet.Schema && receipt.Focused &&
            !receipt.QualificationEligible && !receipt.CompositeQualificationEligible && receipt.OutstandingFull.Length > 0,
            "A focused Schema diagnostic cannot qualify Full/hosted/composite acceptance", new { receipt.Scope, receipt.QualificationEligible, receipt.CompositeQualificationEligible, receipt.OutstandingFull });
        var marker = Path.Combine(plan.ScratchPath, ".qualification-scratch");
        receipt.Check("PG02-14", "scratch-ownership", File.ReadAllText(marker) == plan.ScratchToken &&
            ArtifactPreflight.Same(Path.GetDirectoryName(plan.ScratchPath)!, plan.ScratchRoot) &&
            Path.GetFileName(plan.ScratchPath) == "q" + plan.ScratchToken[..12] &&
            Directory.Exists(plan.Current.Directory) && Directory.Exists(plan.Baseline.Directory),
            "Both verified copies remain under the adapter's original token/direct-child ownership until its guarded final cleanup",
            new { plan.ScratchRoot, plan.ScratchPath, originalTokenMatched = File.ReadAllText(marker) == plan.ScratchToken });
        var withThisCheck = receipt.Assertions.Append(new Receipt.Assertion("PG02-14", "checked-vector", true)).ToArray();
        var errors = Receipt.Validate(withThisCheck, receipt.Required);
        receipt.Check("PG02-14", "checked-vector", errors.Count == 0 && withThisCheck.Length == 170 &&
            receipt.PrimaryFailure == null && receipt.CleanupFailures.Count == 0,
            "Exactly one successful observation per required row, no missing/duplicate/extra/failed row and no primary/cleanup failure",
            new { checkedCount = withThisCheck.Length, errors });
    }

    private static async Task<object?[]> IdentityState(NpgsqlConnection connection, string table, string key, CancellationToken token)
    {
        var sequence = (string)(await Row(connection, "SELECT pg_catalog.pg_get_serial_sequence(@table,@key)", token, P("table", Table(table)), P("key", key)))[0]!;
        return await Row(connection, "SELECT last_value,is_called FROM " + sequence, token);
    }

    // An expected statement failure inside an existing test transaction must recover
    // the connection before the next assertion. No failed PostgreSQL transaction leaks.
    private static async Task<Receipt.Failure> ExpectedStatementError(NpgsqlConnection connection, string sql, string state,
        string? constraint, CancellationToken token, params NpgsqlParameter[] parameters)
    {
        await Sql(connection, "SAVEPOINT expected_failure", token);
        try
        {
            await Sql(connection, sql, token, parameters);
        }
        catch (PostgresException exception) when (exception.SqlState == state && (constraint == null || exception.ConstraintName == constraint))
        {
            await Sql(connection, "ROLLBACK TO SAVEPOINT expected_failure; RELEASE SAVEPOINT expected_failure", token);
            return Receipt.Failure.From(exception);
        }
        throw new InvalidOperationException("Expected PostgreSQL statement failure did not occur: " + state + "/" + constraint);
    }
}
