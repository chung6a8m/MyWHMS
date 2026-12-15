using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.RegularExpressions;
using MyWHMS.Administration;
using Npgsql;
using NpgsqlTypes;

namespace PostgresFixture;

internal sealed class PostgresDatabase
{
    private readonly NpgsqlConnectionStringBuilder maintenance;
    private readonly Receipt receipt;
    private readonly HashSet<string> owned = new(StringComparer.Ordinal);
    private readonly string run = Guid.NewGuid().ToString("N");
    public string Name { get; }
    public string Purpose { get; }
    public string ConnectionString => ConnectionFor(Name);
    public int MutationCalls { get; private set; }
    public int AdminId { get; private set; }
    public int OrdinaryId { get; private set; }
    public int RoleId { get; private set; }
    [System.Text.Json.Serialization.JsonIgnore] public string Password { get; }
    private bool authenticationPrepared;

    public PostgresDatabase(Receipt receipt, bool disposable, bool failureProbe, string purpose = "fresh")
    {
        this.receipt = receipt;
        Password = receipt.Stage == PostgresStage.PG02 ? Guid.NewGuid().ToString("N") : "Pg01!" + Guid.NewGuid().ToString("N");
        if (receipt.Stage == PostgresStage.PG03A
            ? failureProbe || purpose != "locks"
            : receipt.Stage == PostgresStage.PG01 || failureProbe
                ? purpose != "fresh"
                : !CatalogContract.DatabasePurposes(receipt.CheckSet).Contains(purpose, StringComparer.Ordinal))
            throw new ArgumentException("Database purpose is outside the selected fixture contract.", nameof(purpose));
        Purpose = failureProbe ? "failure" : purpose;
        if (!disposable) throw new InvalidOperationException("Explicit disposable-server mode is required.");
        maintenance = new(Environment.GetEnvironmentVariable("WHMS_PG_ADMIN_CONNECTION") ??
            throw new InvalidOperationException("Set WHMS_PG_ADMIN_CONNECTION in the environment."));
        if (!IPAddress.TryParse(maintenance.Host, out var address) || !IPAddress.IsLoopback(address) ||
            maintenance.Port is < 1 or > 65535 || maintenance.Database != "postgres" ||
            string.IsNullOrWhiteSpace(maintenance.Username) || string.IsNullOrEmpty(maintenance.Password) ||
            maintenance.Options?.Length > 0)
            throw new InvalidOperationException("Use explicit credentials, a single numeric loopback endpoint and maintenance database postgres, without Options.");
        maintenance.Pooling = false;
        maintenance.Timeout = 10;
        maintenance.CommandTimeout = 20;
        maintenance.IncludeErrorDetail = false;
        maintenance.SearchPath = "dbo";
        Name = receipt.Stage == PostgresStage.PG03A ? "whms_pg03a_" + run + "_locks" :
            "whms_pg01_" + run + (failureProbe ? "_failure" : "_main");
        receipt.Facts["endpoint"] = new { maintenance.Host, maintenance.Port, maintenance.Database, credentials = "environment-only", disposable = true };
    }
    private string ConnectionFor(string name)
    {
        var b = new NpgsqlConnectionStringBuilder(maintenance.ConnectionString) { Database = name, SearchPath = "dbo" };
        return b.ConnectionString;
    }
    public async Task<NpgsqlConnection> Open(CancellationToken token)
    {
        var connection = new NpgsqlConnection(ConnectionString);
        await connection.OpenAsync(token);
        return connection;
    }
    private async Task<NpgsqlConnection> Admin(CancellationToken token)
    {
        var connection = new NpgsqlConnection(maintenance.ConnectionString);
        await connection.OpenAsync(token);
        return connection;
    }
    private static bool GeneratedName(string name) => Regex.IsMatch(name, "^(whms_pg01_[0-9a-f]{32}_(main|failure)|whms_pg03a_[0-9a-f]{32}_locks)$", RegexOptions.CultureInvariant);
    public async Task Create(CancellationToken token)
    {
        if (!GeneratedName(Name) || owned.Contains(Name)) throw new InvalidOperationException("Invalid fixture creation identity.");
        var fact = new DatabaseOwnership(Name, Purpose);
        receipt.Databases.Add(fact);
        receipt.Save();
        await using var connection = await Admin(token);
        await using var command = new NpgsqlCommand($"CREATE DATABASE \"{Name}\" TEMPLATE template0", connection);
        MutationCalls++;
        await command.ExecuteNonQueryAsync(token);
        owned.Add(Name); // Only successful CREATE grants this run cleanup ownership.
        fact.Created = true;
        receipt.Save();
    }
    public async Task Drop(string name, CancellationToken token)
    {
        // All guards precede a connection and any terminating/dropping statement.
        if (!GeneratedName(name) || !string.Equals(name, Name, StringComparison.Ordinal) || !owned.Contains(name))
            throw new InvalidOperationException("Cleanup refused a non-owned fixture database.");
        var fact = receipt.Databases.Single(x => x.Name == name);
        fact.CleanupAttempted = true;
        receipt.Save();
        await using var connection = await Admin(token);
        await using var command = new NpgsqlCommand($"DROP DATABASE \"{name}\" WITH (FORCE)", connection);
        MutationCalls++;
        await command.ExecuteNonQueryAsync(token);
        fact.Removed = true;
        owned.Remove(name);
        receipt.Save();
    }
    public async Task Cleanup()
    {
        using var deadline = new CancellationTokenSource(TimeSpan.FromSeconds(30));
        NpgsqlConnection.ClearAllPools();
        foreach (var name in owned.ToArray())
            try { await Drop(name, deadline.Token); }
            catch (Exception ex)
            {
                var error = Receipt.Failure.From(ex);
                receipt.Databases.Single(x => x.Name == name).CleanupFailure = error;
                receipt.CleanupFailures.Add(error);
                receipt.Save();
            }
    }
    public async Task CleanupGuard(CancellationToken token)
    {
        var before = MutationCalls;
        List<string> refused = [];
        foreach (var name in new[] { "postgres", "owner_database", "whms_pg01_" + new string('a', 32) + "_main", "whms_pg01_" + run + "_failure" })
            try { await Drop(name, token); }
            catch (InvalidOperationException ex) when (ex.Message == "Cleanup refused a non-owned fixture database.") { refused.Add(name); }
        receipt.Check("PG01-09", "cleanup-guard", refused.Count == 4 && MutationCalls == before && await Exists(Name, token),
            new { rejected = 4, mutationDelta = 0, ownedDatabasePreserved = true }, new { rejected = refused, mutationDelta = MutationCalls - before });
    }
    public async Task<bool> Exists(string name, CancellationToken token)
    {
        await using var connection = await Admin(token);
        await using var command = new NpgsqlCommand("SELECT EXISTS(SELECT 1 FROM pg_database WHERE datname=@name)", connection);
        command.Parameters.AddWithValue("name", name);
        return (bool)(await command.ExecuteScalarAsync(token))!;
    }
    public static async Task<object?[]> Row(NpgsqlConnection connection, string sql, CancellationToken token, params NpgsqlParameter[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(values);
        await using var reader = await command.ExecuteReaderAsync(token);
        if (!await reader.ReadAsync(token)) throw new InvalidOperationException("Expected a database row.");
        var result = new object[reader.FieldCount]; reader.GetValues(result);
        if (await reader.ReadAsync(token)) throw new InvalidOperationException("Expected exactly one database row.");
        return result;
    }
    public static async Task<int> Execute(NpgsqlConnection connection, string sql, CancellationToken token, params NpgsqlParameter[] values)
    {
        await using var command = new NpgsqlCommand(sql, connection);
        command.Parameters.AddRange(values);
        return await command.ExecuteNonQueryAsync(token);
    }
    public static NpgsqlParameter P(string name, object value) => new(name, value);

    public async Task ObserveSchema(CancellationToken token)
    {
        var tables = receipt.Stage == PostgresStage.PG01 ? FoundationContract.Tables : CatalogContract.Tables;
        await using var connection = await Open(token);
        var settings = await Row(connection, "SELECT current_schema(),current_setting('search_path'),current_setting('TimeZone'),version(),current_setting('server_version_num'),pg_encoding_to_char(encoding),datcollate,datctype FROM pg_database WHERE datname=current_database()", token);
        receipt.Facts["server"] = new { schema = settings[0], searchPath = settings[1], timezone = settings[2], version = settings[3], versionNumber = settings[4], encoding = settings[5], collation = settings[6], ctype = settings[7] };
        receipt.Check("PG01-03", "schema-search-path", (string)settings[0]! == "dbo" && (string)settings[1]! == "dbo", "dbo/dbo", settings[..2]);
        var locations = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT n.nspname||'.'||c.relname||CASE WHEN c.relkind='r' THEN '' ELSE ':'||c.relkind::text END FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE c.relkind IN ('r','p','f','v','m') AND n.nspname IN ('dbo','public') ORDER BY n.nspname,c.relname", connection))
        await using (var reader = await command.ExecuteReaderAsync(token))
            while (await reader.ReadAsync(token)) locations.Add(reader.GetString(0));
        var expectedLocations = tables.Select(x => "dbo." + x.Name).Order(StringComparer.Ordinal).ToArray();
        receipt.Check("PG01-03", "schema-location", locations.SequenceEqual(expectedLocations), expectedLocations, locations);
        foreach (var table in tables)
        {
            var schemaCase = FoundationContract.Tables.Any(x => x.Name == table.Name) ? "PG01-04" : "PG02-01";
            var columns = new List<FoundationContract.Column>();
            await using (var command = new NpgsqlCommand("""
                SELECT a.attname,format_type(a.atttypid,a.atttypmod),NOT a.attnotnull,a.attidentity::text,pg_get_expr(d.adbin,d.adrelid)
                FROM pg_attribute a JOIN pg_class t ON t.oid=a.attrelid JOIN pg_namespace n ON n.oid=t.relnamespace
                LEFT JOIN pg_attrdef d ON d.adrelid=t.oid AND d.adnum=a.attnum
                WHERE n.nspname='dbo' AND t.relname=@table AND a.attnum>0 AND NOT a.attisdropped ORDER BY a.attnum
                """, connection))
            {
                command.Parameters.AddWithValue("table", table.Name);
                await using var reader = await command.ExecuteReaderAsync(token);
                while (await reader.ReadAsync(token)) columns.Add(new(reader.GetString(0), reader.GetString(1), reader.GetBoolean(2), reader.GetString(3), reader.IsDBNull(4) ? null : reader.GetString(4)));
            }
            receipt.Check(schemaCase, "columns/" + table.Name, columns.SequenceEqual(table.Columns), table.Columns, columns);
            List<string> primaryKeys = [];
            List<FoundationContract.ForeignKey> foreignKeys = [];
            List<FoundationContract.Check> checks = [];
            await using (var command = new NpgsqlCommand("""
                SELECT c.contype::text,c.conname,array_to_string(ARRAY(SELECT a.attname FROM unnest(c.conkey) WITH ORDINALITY k(n,o) JOIN pg_attribute a ON a.attrelid=c.conrelid AND a.attnum=k.n ORDER BY k.o),','),
                  COALESCE(r.relname,''),COALESCE(rn.nspname,''),array_to_string(ARRAY(SELECT a.attname FROM unnest(c.confkey) WITH ORDINALITY k(n,o) JOIN pg_attribute a ON a.attrelid=c.confrelid AND a.attnum=k.n ORDER BY k.o),','),
                  c.confupdtype::text,c.confdeltype::text,c.condeferrable,c.convalidated,c.condeferred,pg_get_constraintdef(c.oid,true)
                FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
                LEFT JOIN pg_class r ON r.oid=c.confrelid LEFT JOIN pg_namespace rn ON rn.oid=r.relnamespace
                WHERE n.nspname='dbo' AND t.relname=@table AND c.contype IN ('p','f','c') ORDER BY c.conname
                """, connection))
            {
                command.Parameters.AddWithValue("table", table.Name);
                await using var reader = await command.ExecuteReaderAsync(token);
                while (await reader.ReadAsync(token))
                    if (reader.GetString(0) == "p") primaryKeys.Add(reader.GetString(2));
                    else if (reader.GetString(0) == "f" && reader.GetString(4) == "dbo")
                        foreignKeys.Add(new(reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(5),
                            reader.GetString(6), reader.GetString(7), reader.GetBoolean(8), reader.GetBoolean(10), reader.GetBoolean(9)));
                    else if (reader.GetString(0) == "c" && receipt.Stage == PostgresStage.PG02)
                        checks.Add(new(reader.GetString(1), reader.GetString(11), reader.GetBoolean(9), reader.GetBoolean(8), reader.GetBoolean(10)));
                    else throw new InvalidOperationException("Unexpected check/reference behavior in " + table.Name + ": " + reader.GetString(1));
            }
            var indexes = await ObserveIndexes(connection, table.Name, token, receipt.Stage);
            // Predicate semantics have their own PG02-01/check-definition and check-rejection rows.
            // Keep observed definitions for those rows; this keys assertion covers names/validation/immediacy only.
            receipt.Facts["checks/" + table.Name] = checks;
            static string CheckShape(FoundationContract.Check check) => $"{check.Name}|{check.Validated}|{check.Deferrable}|{check.InitiallyDeferred}";
            receipt.Check(schemaCase, "keys/" + table.Name,
                primaryKeys.SequenceEqual(table.PrimaryKey == null ? [] : new[] { table.PrimaryKey }) &&
                indexes.SequenceEqual(table.Indexes.OrderBy(x => x.Name, StringComparer.Ordinal)) &&
                foreignKeys.SequenceEqual(table.ForeignKeys.OrderBy(x => x.Name, StringComparer.Ordinal)) &&
                checks.Select(CheckShape).SequenceEqual((table.Checks ?? []).OrderBy(x => x.Name, StringComparer.Ordinal).Select(CheckShape)),
                new { primaryKey = table.PrimaryKey, table.Indexes, table.ForeignKeys, checkShapes = (table.Checks ?? []).OrderBy(x => x.Name, StringComparer.Ordinal).Select(CheckShape) }, new { primaryKeys, indexes, foreignKeys, checks });
        }
        var identities = new List<string>();
        await using (var command = new NpgsqlCommand("""
            SELECT t.relname||'.'||a.attname||':'||a.attidentity::text||':'||sn.nspname||':'||d.deptype::text
            FROM pg_class t JOIN pg_namespace n ON n.oid=t.relnamespace JOIN pg_attribute a ON a.attrelid=t.oid
            JOIN pg_depend d ON d.refobjid=t.oid AND d.refobjsubid=a.attnum AND d.classid='pg_class'::regclass AND d.deptype='i'
            JOIN pg_class s ON s.oid=d.objid AND s.relkind='S' JOIN pg_namespace sn ON sn.oid=s.relnamespace
            WHERE n.nspname='dbo' AND a.attidentity<>'' ORDER BY t.relname,a.attname
            """, connection))
        await using (var reader = await command.ExecuteReaderAsync(token))
            while (await reader.ReadAsync(token)) identities.Add(reader.GetString(0));
        var expected = tables.Where(x => x.PrimaryKey != null).Select(x => x.Name + "." + x.PrimaryKey + ":a:dbo:i").Order(StringComparer.Ordinal).ToArray();
        receipt.Check("PG01-04", "generated-identities", identities.SequenceEqual(expected), expected, identities);
        if (receipt.Stage == PostgresStage.PG02) receipt.Facts["applicationFunctions"] = await ObserveFunctions(connection, token);
    }

    internal static async Task<List<FoundationContract.Index>> ObserveIndexes(NpgsqlConnection connection, string table, CancellationToken token, PostgresStage stage = PostgresStage.PG01)
    {
        var expectedTable = (stage == PostgresStage.PG01 ? FoundationContract.Tables : CatalogContract.Tables).Single(x => x.Name == table);
        List<FoundationContract.Index> indexes = [];
        await using var command = new NpgsqlCommand("""
            SELECT i.relname,x.indisunique,
              COALESCE((SELECT string_agg(COALESCE(a.attname,'<expression>')||CASE WHEN (x.indoption[k.o-1] & 1)=1 THEN ' DESC' ELSE ' ASC' END,',' ORDER BY k.o)
                FROM unnest(x.indkey) WITH ORDINALITY k(n,o) LEFT JOIN pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.n),''),
              x.indisvalid,x.indisready,x.indpred IS NULL,x.indexprs IS NULL,pg_get_expr(x.indexprs,x.indrelid,false),x.indnullsnotdistinct,
              COALESCE((SELECT string_agg(nc.nspname||'.'||c.collname,',' ORDER BY k.o) FROM unnest(x.indcollation) WITH ORDINALITY k(n,o)
                JOIN pg_collation c ON c.oid=k.n JOIN pg_namespace nc ON nc.oid=c.collnamespace),''),x.indnkeyatts=x.indnatts
            FROM pg_index x JOIN pg_class t ON t.oid=x.indrelid JOIN pg_namespace n ON n.oid=t.relnamespace JOIN pg_class i ON i.oid=x.indexrelid
            WHERE n.nspname='dbo' AND t.relname=@table AND NOT x.indisprimary ORDER BY i.relname
            """, connection);
        command.Parameters.AddWithValue("table", table);
        await using var reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token))
        {
            var expression = reader.IsDBNull(7) ? null : reader.GetString(7);
            var collation = expression == null ? null : reader.GetString(9);
            var expectedIndex = expectedTable.Indexes.SingleOrDefault(x => x.Name == reader.GetString(0));
            var allowedExpression = stage == PostgresStage.PG02 && CatalogContract.NamedTables.Contains(table, StringComparer.Ordinal) &&
                reader.GetString(0) == "UX_" + table + "_Name" && reader.GetBoolean(1) &&
                reader.GetString(2) == "<expression> ASC" && collation == CatalogContract.NameComparisonCollation &&
                expression is "\"CatalogNameKey\"((\"Name\")::text)" or CatalogContract.NameIndexExpression;
            if (expectedIndex == null || reader.GetString(9) != ExpectedIndexCollation(expectedTable, expectedIndex) ||
                !Enumerable.Range(3, 3).All(reader.GetBoolean) || !reader.GetBoolean(10) || (!reader.GetBoolean(6) && !allowedExpression))
                throw new InvalidOperationException($"Unexpected invalid, partial or expression index: dbo.{table}.{reader.GetString(0)}.");
            indexes.Add(new(reader.GetString(0), reader.GetBoolean(1), reader.GetString(2), allowedExpression ? CatalogContract.NameIndexExpression : null,
                collation, reader.GetBoolean(8)));
        }
        return indexes;
    }

    internal static string ExpectedIndexCollation(FoundationContract.Table table, FoundationContract.Index index) => index.Collation ??
        string.Join(',', index.Columns.Split(',').Select(key => table.Columns.Single(column => column.Name == key.Split(' ')[0]))
            .Where(column => column.Type is "text" || column.Type.StartsWith("character varying(", StringComparison.Ordinal) || column.Type.StartsWith("character(", StringComparison.Ordinal))
            .Select(_ => "pg_catalog.default"));

    internal sealed record FunctionObservation(FoundationContract.Function Metadata, string? Configuration, string Kind);
    internal static async Task<FunctionObservation[]> ObserveFunctions(NpgsqlConnection connection, CancellationToken token)
    {
        List<FunctionObservation> functions = [];
        await using var command = new NpgsqlCommand("""
            SELECT p.proname,pg_get_function_identity_arguments(p.oid),pg_get_function_result(p.oid),l.lanname,p.provolatile::text,
              p.proisstrict,p.proparallel::text,p.prosecdef,pg_get_functiondef(p.oid),array_to_string(p.proconfig,','),p.prokind::text
            FROM pg_proc p JOIN pg_namespace n ON n.oid=p.pronamespace JOIN pg_language l ON l.oid=p.prolang
            WHERE n.nspname='dbo' ORDER BY p.proname,pg_get_function_identity_arguments(p.oid)
            """, connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token))
            functions.Add(new(new(reader.GetString(0), reader.GetString(1), reader.GetString(2), reader.GetString(3), reader.GetString(4),
                reader.GetBoolean(5), reader.GetString(6), reader.GetBoolean(7), reader.GetString(8)), reader.IsDBNull(9) ? null : reader.GetString(9), reader.GetString(10)));
        return functions.ToArray();
    }

    public async Task<string[]> Versions(CancellationToken token)
    {
        await using var connection = await Open(token);
        List<string> values = [];
        await using var command = new NpgsqlCommand("SELECT \"Version\",\"AppliedOn\",\"Description\" FROM dbo.\"VersionInfo\" ORDER BY \"Version\"", connection);
        await using var reader = await command.ExecuteReaderAsync(token);
        while (await reader.ReadAsync(token)) values.Add(reader.GetInt64(0).ToString(CultureInfo.InvariantCulture) + "|" +
            (reader.IsDBNull(1) ? "NULL" : reader.GetDateTime(1).ToString("O", CultureInfo.InvariantCulture)) + "|" + (reader.IsDBNull(2) ? "NULL" : reader.GetString(2)));
        return values.ToArray();
    }
    public async Task<string> Snapshot(CancellationToken token, PostgresStage? stage = null, bool includeIdentityState = false)
    {
        await using var connection = await Open(token);
        var snapshots = new Dictionary<string, string>();
        var selectedStage = stage ?? receipt.Stage;
        var tables = selectedStage == PostgresStage.PG01 ? FoundationContract.Tables : CatalogContract.Tables;
        foreach (var table in tables)
        {
            var sort = table.PrimaryKey ?? "Version";
            // Password material never enters the receipt; the digest still detects a changed seed.
            var rows = await Row(connection, $"SELECT COALESCE(jsonb_agg(to_jsonb(t) ORDER BY \"{sort}\"),'[]'::jsonb)::text FROM dbo.\"{table.Name}\" t", token);
            snapshots[table.Name] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((string)rows[0]!))).ToLowerInvariant();
            if (includeIdentityState && table.PrimaryKey != null)
            {
                var sequence = (string)(await Row(connection, "SELECT pg_get_serial_sequence(@table,@column)", token,
                    P("table", "dbo.\"" + table.Name + "\""), P("column", table.PrimaryKey)))[0]!;
                // Quote the server-owned sequence identifier, never accept a caller-selected database/object name.
                var sequenceName = (string)(await Row(connection, "SELECT quote_ident(n.nspname)||'.'||quote_ident(c.relname) FROM pg_class c JOIN pg_namespace n ON n.oid=c.relnamespace WHERE c.oid=@sequence::regclass AND c.relkind='S' AND n.nspname='dbo'", token, P("sequence", sequence)))[0]!;
                var state = await Row(connection, "SELECT last_value,is_called FROM " + sequenceName, token);
                snapshots["identity/" + table.Name] = JsonSerializer.Serialize(state, Receipt.Json);
            }
        }
        var schema = await Row(connection, """
            SELECT jsonb_build_object(
              'columns',(SELECT jsonb_agg(to_jsonb(c) ORDER BY table_name,ordinal_position) FROM
                (SELECT table_name,column_name,ordinal_position,data_type,character_maximum_length,numeric_precision,numeric_scale,is_nullable,column_default,is_identity,identity_generation
                 FROM information_schema.columns WHERE table_schema='dbo' AND (NOT @project OR table_name=ANY(@tables))) c),
              'indexes',(SELECT jsonb_agg(to_jsonb(i) ORDER BY tablename,indexname) FROM
                (SELECT tablename,indexname,indexdef FROM pg_indexes WHERE schemaname='dbo' AND (NOT @project OR tablename=ANY(@tables))) i),
              'constraints',(SELECT jsonb_agg(to_jsonb(k) ORDER BY table_name,name) FROM
                (SELECT t.relname AS table_name,c.conname AS name,c.contype,pg_get_constraintdef(c.oid) AS definition
                 FROM pg_constraint c JOIN pg_class t ON t.oid=c.conrelid JOIN pg_namespace n ON n.oid=t.relnamespace
                 WHERE n.nspname='dbo' AND (NOT @project OR t.relname=ANY(@tables))) k))::text
            """, token, P("project", stage.HasValue), P("tables", tables.Select(x => x.Name).ToArray()));
        snapshots["schema"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes((string)schema[0]!))).ToLowerInvariant();
        if (selectedStage == PostgresStage.PG02)
        {
            var functions = JsonSerializer.Serialize(await ObserveFunctions(connection, token), Receipt.Json);
            snapshots["functions"] = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(functions))).ToLowerInvariant();
        }
        return JsonSerializer.Serialize(snapshots, Receipt.Json);
    }
    // Shared assertion-free PG02 setup for HTTP and browser phases. Seed retains its
    // pristine-schema assertions, while focused consumers emit no off-scope rows.
    public async Task PrepareCatalogAuthentication(CancellationToken token)
    {
        if (receipt.Stage != PostgresStage.PG02) throw new InvalidOperationException("Catalog authentication setup requires PG02.");
        if (authenticationPrepared) return;
        if (!Regex.IsMatch(Password, "^[0-9a-f]{32}$", RegexOptions.CultureInvariant))
            throw new InvalidOperationException("Invalid in-memory catalog credential shape.");
        await using var connection = await Open(token);
        AdminId = (int)(await Row(connection, "SELECT \"UserId\" FROM dbo.\"Users\" WHERE \"Username\"='admin'", token))[0]!;
        await PrepareAuthentication(connection, token);
    }

    private async Task<Dictionary<string, long>> PrepareAuthentication(NpgsqlConnection connection, CancellationToken token)
    {
        if (authenticationPrepared || AdminId != 1) throw new InvalidOperationException("Authentication setup must own the pristine synthetic seed once.");
        string? salt = null;
        var hash = UserHelper.GenerateHash(Password, ref salt);
        await Execute(connection, "UPDATE dbo.\"Users\" SET \"PasswordHash\"=@hash,\"PasswordSalt\"=@salt WHERE \"UserId\"=@id", token,
            P("hash", hash), P("salt", salt!), P("id", AdminId));
        OrdinaryId = (int)(await Row(connection, """
            INSERT INTO dbo."Users" ("Username","DisplayName","Email","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername","NormalizedEmail")
            VALUES ('pgordinary','PG ordinary fixture','pg.ordinary@example.invalid','site',@hash,@salt,TIMESTAMP '2020-01-02 03:04:05',@admin,1,'PGORDINARY','PG.ORDINARY@EXAMPLE.INVALID') RETURNING "UserId"
            """, token, P("hash", hash), P("salt", salt!), P("admin", AdminId)))[0]!;
        RoleId = (int)(await Row(connection, "INSERT INTO dbo.\"Roles\" (\"RoleName\") VALUES ('PG foundation fixture') RETURNING \"RoleId\"", token))[0]!;
        var allocated = new Dictionary<string, long> { ["Users"] = OrdinaryId, ["Roles"] = RoleId };
        allocated["UserPermissions"] = (long)(await Row(connection, "INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\") VALUES (@user,'Administration:Translation') RETURNING \"UserPermissionId\"", token, P("user", OrdinaryId)))[0]!;
        await Execute(connection, "INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\",\"Granted\") VALUES (@user,'Warehouse:View',true)", token, P("user", OrdinaryId));
        allocated["RolePermissions"] = (long)(await Row(connection, "INSERT INTO dbo.\"RolePermissions\" (\"RoleId\",\"PermissionKey\") VALUES (@role,'Administration:Translation') RETURNING \"RolePermissionId\"", token, P("role", RoleId)))[0]!;
        allocated["UserRoles"] = (long)(await Row(connection, "INSERT INTO dbo.\"UserRoles\" (\"UserId\",\"RoleId\") VALUES (@admin,@role) RETURNING \"UserRoleId\"", token, P("admin", AdminId), P("role", RoleId)))[0]!;
        authenticationPrepared = true;
        return allocated;
    }

    public async Task Seed(CancellationToken token)
    {
        await using var connection = await Open(token);
        var admin = await Row(connection, "SELECT \"UserId\",\"Username\",\"Email\",\"NormalizedUsername\",\"NormalizedEmail\",\"InsertDate\" FROM dbo.\"Users\"", token);
        AdminId = (int)admin[0]!;
        List<string> languages = [];
        await using (var command = new NpgsqlCommand("SELECT \"LanguageId\",\"LanguageName\" FROM dbo.\"Languages\" ORDER BY \"LanguageId\" COLLATE \"C\"", connection))
        await using (var reader = await command.ExecuteReaderAsync(token))
            while (await reader.ReadAsync(token)) languages.Add(reader.GetString(0) + "|" + reader.GetString(1));
        var normalizedEmail = ((string)admin[2]!).Normalize().Replace('ı', 'I').Replace('İ', 'I').ToUpperInvariant();
        receipt.Check("PG01-04", "seed", AdminId == 1 && (string)admin[1]! == "admin" && (string)admin[3]! == "ADMIN" &&
            (string)admin[4]! == normalizedEmail && languages.SequenceEqual(FoundationContract.Languages),
            new { adminId = 1, username = "admin", normalizedUsername = "ADMIN", normalizedEmail, languages = FoundationContract.Languages },
            new { adminId = AdminId, username = admin[1], email = admin[2], normalizedUsername = admin[3], normalizedEmail = admin[4], languages });
        receipt.Check("PG01-08", "inherited-timestamp", admin[5] is DateTime { Kind: DateTimeKind.Unspecified } date && date == new DateTime(2014, 1, 1),
            "2014-01-01T00:00:00; DateTime.Kind=Unspecified", new { value = admin[5], kind = ((DateTime)admin[5]!).Kind.ToString() });
        string? salt = null; var hash = UserHelper.GenerateHash(Password, ref salt);
        await Execute(connection, "UPDATE dbo.\"Users\" SET \"PasswordHash\"=@hash,\"PasswordSalt\"=@salt WHERE \"UserId\"=@id", token, P("hash", hash), P("salt", salt!), P("id", AdminId));
        var user = await Row(connection, """
            INSERT INTO dbo."Users" ("Username","DisplayName","Email","Source","PasswordHash","PasswordSalt","InsertDate","InsertUserId","IsActive","NormalizedUsername","NormalizedEmail")
            VALUES ('pgordinary','PG ordinary fixture','pg.ordinary@example.invalid','site',@hash,@salt,TIMESTAMP '2020-01-02 03:04:05',@admin,1,'PGORDINARY','PG.ORDINARY@EXAMPLE.INVALID') RETURNING "UserId"
            """, token, P("hash", hash), P("salt", salt!), P("admin", AdminId));
        OrdinaryId = (int)user[0]!;
        RoleId = (int)(await Row(connection, "INSERT INTO dbo.\"Roles\" (\"RoleName\") VALUES ('PG foundation fixture') RETURNING \"RoleId\"", token))[0]!;
        var allocated = new Dictionary<string, long> { ["Users"] = OrdinaryId, ["Roles"] = RoleId };
        allocated["Languages"] = (int)(await Row(connection, "INSERT INTO dbo.\"Languages\" (\"LanguageId\",\"LanguageName\") VALUES ('zz-PG','PG fixture') RETURNING \"Id\"", token))[0]!;
        allocated["UserPermissions"] = (long)(await Row(connection, "INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\") VALUES (@user,'Administration:Translation') RETURNING \"UserPermissionId\"", token, P("user", OrdinaryId)))[0]!;
        await Execute(connection, "INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\",\"Granted\") VALUES (@user,'Warehouse:View',true)", token, P("user", OrdinaryId));
        allocated["RolePermissions"] = (long)(await Row(connection, "INSERT INTO dbo.\"RolePermissions\" (\"RoleId\",\"PermissionKey\") VALUES (@role,'Administration:Translation') RETURNING \"RolePermissionId\"", token, P("role", RoleId)))[0]!;
        allocated["UserRoles"] = (long)(await Row(connection, "INSERT INTO dbo.\"UserRoles\" (\"UserId\",\"RoleId\") VALUES (@admin,@role) RETURNING \"UserRoleId\"", token, P("admin", AdminId), P("role", RoleId)))[0]!;
        allocated["UserPreferences"] = (int)(await Row(connection, "INSERT INTO dbo.\"UserPreferences\" (\"UserId\",\"PreferenceType\",\"Name\",\"Value\") VALUES (@user,'PgFoundation','Sentinel','Giữ nguyên • 2026') RETURNING \"UserPreferenceId\"", token, P("user", OrdinaryId)))[0]!;
        allocated["Exceptions"] = (long)(await Row(connection, """
            INSERT INTO dbo."Exceptions" ("GUID","ApplicationName","MachineName","CreationDate","Type")
            VALUES ('d89e0757-27ed-49b5-8283-d6d623ced0bf','PG fixture','loopback',TIMESTAMP '2020-01-02 03:04:05','SyntheticSentinel') RETURNING "Id"
            """, token))[0]!;
        receipt.Check("PG01-04", "identity-allocation", OrdinaryId > AdminId && allocated.Count == 8 && allocated.Values.All(x => x > 0),
            "8 generated identity allocations; integer/bigint typed reads; user distinct from seed", allocated);
        var beforeConstraints = await Snapshot(token);
        var unique = new List<object>();
        foreach (var (sql, constraint) in new[] {
            ("UPDATE dbo.\"Users\" SET \"NormalizedUsername\"='ADMIN' WHERE \"Username\"='pgordinary'", "IX_Users_NormalizedUsername"),
            ($"INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\") VALUES ({OrdinaryId},'Warehouse:View')", "UQ_UserPerm_UserId_PermKey"),
            ($"INSERT INTO dbo.\"UserPreferences\" (\"UserId\",\"PreferenceType\",\"Name\") VALUES ({OrdinaryId},'PgFoundation','Sentinel')", "IX_UserPref_UID_PrefType_Name") })
            unique.Add(await ExpectedSqlError(connection, sql, "23505", constraint, token));
        receipt.Check("PG01-04", "unique-constraints", unique.Count == 3 && beforeConstraints == await Snapshot(token), "23505 and exact constraint; each transaction rolled back; original rows unchanged", unique);
        var foreign = new List<object>();
        foreach (var (sql, constraint) in new[] {
            ("INSERT INTO dbo.\"UserPermissions\" (\"UserId\",\"PermissionKey\") VALUES (2147483647,'fixture')", "FK_UserPermissions_UserId"),
            ("INSERT INTO dbo.\"RolePermissions\" (\"RoleId\",\"PermissionKey\") VALUES (2147483647,'fixture')", "FK_RolePermissions_RoleId"),
            ($"INSERT INTO dbo.\"UserRoles\" (\"UserId\",\"RoleId\") VALUES ({OrdinaryId},2147483647)", "FK_UserRoles_RoleId") })
            foreign.Add(await ExpectedSqlError(connection, sql, "23503", constraint, token));
        receipt.Check("PG01-04", "foreign-keys", foreign.Count == 3 && beforeConstraints == await Snapshot(token), "23503 and exact constraint; each transaction rolled back; original rows unchanged", foreign);
        if (receipt.Stage == PostgresStage.PG02) authenticationPrepared = true;
    }
    public static async Task<object> ExpectedSqlError(NpgsqlConnection connection, string sql, string state, string? constraint, CancellationToken token)
    {
        await using var tx = await connection.BeginTransactionAsync(token);
        try { await Execute(connection, sql, token); }
        catch (PostgresException ex) when (ex.SqlState == state && (constraint == null || ex.ConstraintName == constraint))
        {
            await tx.RollbackAsync(token);
            return new { expected = state, original = Receipt.Failure.From(ex), rolledBack = true };
        }
        await tx.RollbackAsync(token);
        throw new InvalidOperationException("Expected PostgreSQL constraint/type failure did not occur: " + state);
    }

    public async Task TypedValues(CancellationToken token)
    {
        await using var connection = await Open(token);
        await Execute(connection, """
            CREATE SCHEMA whms_fixture;
            CREATE TABLE whms_fixture."TypeProbe" (q numeric(19,6),factor numeric(19,9),value numeric(28,6),business_date date,
                instant timestamp with time zone,wall timestamp without time zone,revision bigint,guid uuid,granted boolean);
            """, token);
        var actualTypes = new List<string>();
        await using (var command = new NpgsqlCommand("SELECT format_type(atttypid,atttypmod) FROM pg_attribute WHERE attrelid='whms_fixture.\"TypeProbe\"'::regclass AND attnum>0 ORDER BY attnum", connection))
        await using (var reader = await command.ExecuteReaderAsync(token))
            while (await reader.ReadAsync(token)) actualTypes.Add(reader.GetString(0));
        string[] types = ["numeric(19,6)", "numeric(19,9)", "numeric(28,6)", "date", "timestamp with time zone", "timestamp without time zone", "bigint", "uuid", "boolean"];
        receipt.Check("PG01-08", "probe-schema", actualTypes.SequenceEqual(types), types, actualTypes);
        var date = new DateOnly(2024, 2, 29);
        var instant = new DateTime(2026, 12, 13, 4, 5, 6, DateTimeKind.Utc).AddTicks(1234560);
        var wall = new DateTime(2020, 1, 2, 3, 4, 5, DateTimeKind.Unspecified).AddTicks(1234560);
        const long revision = 9007199254740993L;
        var guid = Guid.Parse("3a5f6a48-463f-4b1f-b86c-1b6cd3674b65");
        decimal[] quantities = [1234567890123.123456m, -0.000001m, 0m];
        decimal[] factors = [9999999999.999999999m, 0.123456789m, 0m];
        decimal[] values = [1234567890123456789012.123456m, -1234567890123456789012.123456m, 0m];
        for (int i = 0; i < 3; i++)
            await Execute(connection, "INSERT INTO whms_fixture.\"TypeProbe\" VALUES (@q,@f,@v,@date,@instant,@wall,@revision,@guid,@granted)", token,
                P("q", quantities[i]), P("f", factors[i]), P("v", values[i]), new("date", NpgsqlDbType.Date) { Value = date },
                new("instant", NpgsqlDbType.TimestampTz) { Value = instant }, new("wall", NpgsqlDbType.Timestamp) { Value = wall },
                P("revision", revision + i), P("guid", guid), P("granted", i != 1));
        async Task<(bool Numeric, bool Dates, bool Scalars, List<object> Observed)> Read()
        {
            bool numeric = true, dates = true, scalars = true; List<object> observed = [];
            await using var command = new NpgsqlCommand("SELECT * FROM whms_fixture.\"TypeProbe\" ORDER BY revision", connection);
            await using var reader = await command.ExecuteReaderAsync(token); int i = 0;
            while (await reader.ReadAsync(token))
            {
                numeric &= i < 3 && reader.GetDecimal(0) == quantities[i] && reader.GetDecimal(1) == factors[i] && reader.GetDecimal(2) == values[i];
                dates &= reader.GetFieldValue<DateOnly>(3) == date && reader.GetDateTime(4) == instant && reader.GetDateTime(4).Kind == DateTimeKind.Utc &&
                    reader.GetDateTime(5) == wall && reader.GetDateTime(5).Kind == DateTimeKind.Unspecified;
                scalars &= reader.GetInt64(6) == revision + i && reader.GetGuid(7) == guid && reader.GetBoolean(8) == (i != 1);
                observed.Add(new { q = reader.GetDecimal(0).ToString(CultureInfo.InvariantCulture), factor = reader.GetDecimal(1).ToString(CultureInfo.InvariantCulture),
                    value = reader.GetDecimal(2).ToString(CultureInfo.InvariantCulture), date = reader.GetFieldValue<DateOnly>(3), instant = reader.GetDateTime(4),
                    instantKind = reader.GetDateTime(4).Kind.ToString(), wallKind = reader.GetDateTime(5).Kind.ToString(), revision = reader.GetInt64(6).ToString(CultureInfo.InvariantCulture),
                    clr = "Decimal/DateOnly/DateTime/Int64/Guid/Boolean" });
                i++;
            }
            return (numeric && i == 3, dates && i == 3, scalars && i == 3, observed);
        }
        var initial = await Read();
        receipt.Check("PG01-08", "numeric", initial.Numeric, new { quantities, factors, values }, initial.Observed);
        receipt.Check("PG01-08", "date-time", initial.Dates, new { date, instant, wall }, initial.Observed);
        receipt.Check("PG01-08", "bigint-uuid-boolean", initial.Scalars, new { revision = revision.ToString(), guid, booleans = new[] { true, false, true } }, initial.Observed);
        await Execute(connection, "SET TIME ZONE 'Pacific/Auckland'", token);
        var shifted = await Read();
        receipt.Check("PG01-08", "timezone", shifted.Numeric && shifted.Dates && shifted.Scalars, "Same typed values after Pacific/Auckland timezone", shifted.Observed);
        var overflow = await ExpectedSqlError(connection, "INSERT INTO whms_fixture.\"TypeProbe\" (q) VALUES (10000000000000)", "22003", null, token);
        receipt.Check("PG01-08", "numeric-overflow", true, "numeric(19,6) rejects 10000000000000, SQLSTATE 22003", overflow);
    }
}
