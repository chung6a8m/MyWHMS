using System.Data;
using System.Data.Common;
using System.Globalization;
using System.Text;
using Serenity.Services;

namespace MyWHMS.AppServices;

/// <summary>
/// Admits only the reviewed PostgreSQL migration prefixes. Live catalog callers
/// must recheck the complete stage on their supplied connection; no result is cached.
/// This is a compatibility guard, not support for concurrent mixed-stage writers.
/// </summary>
public static class PostgresSchemaContract
{
    private const string ErrorCode = "PostgresSchemaIncompatible";
    private static readonly long[] Versions =
    [
        20141103140000, 20141111113000, 20160515072600, 20161029130000,
        20261105120000, 20261213010000, 20261213020000
    ];
    private const string Whitespace = "\u0009\u000A\u000B\u000C\u000D\u0020\u0085\u00A0\u1680\u2000\u2001\u2002\u2003\u2004\u2005\u2006\u2007\u2008\u2009\u200A\u2028\u2029\u202F\u205F\u3000";
    private const string NameExpression = "dbo.\"CatalogNameKey\"((\"Name\")::text)";

    public static void ValidateMigrationInput(IDbConnection connection) => Validate(connection, requireCurrent: false);

    public static void RequireCatalogStage(IDbConnection connection) => Validate(connection, requireCurrent: true);

    private static void Validate(IDbConnection connection, bool requireCurrent)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (connection.State != ConnectionState.Open)
            throw Incompatible("An open PostgreSQL connection is required.");
        try
        {
            ValidateUnicodeEnvironment(connection, record: !requireCurrent);
            var relations = Read(connection, """
                SELECT n.nspname,c.relname,c.relkind::text
                FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
                WHERE n.nspname IN ('dbo','public') AND c.relkind IN ('r','p','f','v','m')
                """);
            var columns = Read(connection, """
                SELECT t.relname,a.attnum,a.attname,pg_catalog.format_type(a.atttypid,a.atttypmod),
                    NOT a.attnotnull,a.attidentity::text,pg_catalog.pg_get_expr(d.adbin,d.adrelid),
                    COALESCE(cn.nspname||'.'||co.collname,'')
                FROM pg_catalog.pg_attribute a JOIN pg_catalog.pg_class t ON t.oid=a.attrelid
                JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                LEFT JOIN pg_catalog.pg_attrdef d ON d.adrelid=t.oid AND d.adnum=a.attnum
                LEFT JOIN pg_catalog.pg_collation co ON co.oid=a.attcollation
                LEFT JOIN pg_catalog.pg_namespace cn ON cn.oid=co.collnamespace
                WHERE n.nspname='dbo' AND t.relkind IN ('r','p','f','v','m') AND a.attnum>0 AND NOT a.attisdropped
                """);
            int prefix;
            if (!relations.Any(x => x[0] == "dbo" && x[1] == "VersionInfo"))
            {
                Require(relations.Count == 0, "Business relations exist without VersionInfo.");
                prefix = 0;
            }
            else
            {
                Require(relations.Any(x => x[0] == "dbo" && x[1] == "VersionInfo" && x[2] == "r"), "VersionInfo must be an ordinary table.");
                Equal(ColumnRows([Tables.Single(x => x.Name == "VersionInfo")], 1), columns.Where(x => x[0] == "VersionInfo").Select(Join),
                    "VersionInfo columns are incompatible.");
                var applied = Read(connection, "SELECT \"Version\" FROM dbo.\"VersionInfo\" ORDER BY \"Version\"").Select(x => long.Parse(x[0], CultureInfo.InvariantCulture)).ToArray();
                prefix = applied.Length;
                Require(prefix is > 0 and <= 7 && applied.SequenceEqual(Versions.Take(prefix)),
                    "Applied migration IDs must be one exact contiguous reviewed prefix, without duplicates, gaps or later IDs.");
            }
            Require(!requireCurrent || prefix == Versions.Length, "Live catalog work requires the complete current PostgreSQL stage.");
            var tables = Tables.Where(x => x.Introduced <= prefix).ToArray();
            Equal(tables.Select(x => "dbo|" + x.Name + "|r"), relations.Select(Join), "Unexpected, missing, shadow or incompatible application relation.");
            Equal(ColumnRows(tables, prefix), columns.Select(Join), "Application columns, order, types, defaults, identities or nullability are incompatible.");
            ValidateIdentities(connection, tables);
            ValidateIndexes(connection, tables, prefix);
            ValidateConstraints(connection, tables);
            ValidateFunction(connection, prefix);
            var triggers = Read(connection, """
                SELECT t.relname,g.tgname FROM pg_catalog.pg_trigger g
                JOIN pg_catalog.pg_class t ON t.oid=g.tgrelid JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
                WHERE n.nspname IN ('dbo','public') AND NOT g.tgisinternal
                """);
            Require(triggers.Count == 0, "Unexpected application trigger.");
        }
        catch (DbException exception)
        {
            throw new ValidationError(ErrorCode, null, ErrorCode + ": PostgreSQL compatibility metadata could not be validated.", exception);
        }
    }

    // Called as the first expression by both forward migrations as well as startup.
    // Missing Unicode functions/collations fail explicitly before any schema mutation.
    internal static void ValidateUnicodeEnvironment(IDbConnection connection, bool record = false)
    {
        var available = Read(connection, """
            SELECT current_setting('server_encoding'),current_setting('server_version_num'),current_setting('search_path'),
                pg_catalog.to_regprocedure('pg_catalog.unicode_version()') IS NOT NULL,
                pg_catalog.to_regprocedure('pg_catalog.casefold(text)') IS NOT NULL,
                pg_catalog.to_regprocedure('pg_catalog.normalize(text,text)') IS NOT NULL,
                pg_catalog.to_regprocedure('pg_catalog.btrim(text,text)') IS NOT NULL
            """).Single();
        Require(available[0] == "UTF8" && available[1] == "180007" && available[2] == "dbo" &&
            available.Skip(3).All(x => x == "True"), "The qualified PostgreSQL18.7 UTF8 Unicode functions and Search Path=dbo are required.");
        var semantics = Read(connection, """
            SELECT pg_catalog.unicode_version(),c.collprovider::text,c.colllocale,c.collversion,c.collisdeterministic,
                pg_catalog.pg_collation_actual_version(c.oid),d.collprovider::text,d.collcollate,d.collctype,d.collisdeterministic
            FROM pg_catalog.pg_collation c CROSS JOIN pg_catalog.pg_collation d
            WHERE c.oid=pg_catalog.to_regcollation('pg_catalog.pg_unicode_fast')
                AND d.oid=pg_catalog.to_regcollation('pg_catalog."C"')
            """);
        string[] expected = ["16.0", "b", "PG_UNICODE_FAST", "1", "True", "1", "c", "C", "C", "True"];
        Require(semantics.Count == 1 && semantics[0].SequenceEqual(expected), "PostgreSQL Unicode16.0 and the qualified built-in/C collations are required.");
        var driver = typeof(Npgsql.NpgsqlConnection).Assembly.GetName().Version?.ToString();
        Require(driver == "10.0.3.0", "The qualified PostgreSQL driver is required.");
        if (record)
            Console.WriteLine("PostgreSQL schema preflight: server=180007; driver=" + driver +
                "; encoding=UTF8; unicode=16.0; pg_unicode_fast=b/PG_UNICODE_FAST/1/deterministic; C=c/C/C/deterministic.");
    }

    private static void ValidateIdentities(IDbConnection connection, Table[] tables)
    {
        var identities = Read(connection, """
            SELECT t.relname,a.attname,a.attidentity::text,s.relkind::text,sn.nspname,d.deptype::text
            FROM pg_catalog.pg_class t JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attidentity<>''
            JOIN pg_catalog.pg_depend d ON d.refobjid=t.oid AND d.refobjsubid=a.attnum
                AND d.classid='pg_class'::regclass AND d.deptype='i'
            JOIN pg_catalog.pg_class s ON s.oid=d.objid JOIN pg_catalog.pg_namespace sn ON sn.oid=s.relnamespace
            WHERE n.nspname='dbo'
            """);
        Equal(tables.Where(x => x.Key != null).Select(x => x.Name + "|" + x.Key + "|a|S|dbo|i"), identities.Select(Join),
            "Generated-always identities must own their expected sequences.");
        var count = Read(connection, """
            SELECT count(*) FROM pg_catalog.pg_class c JOIN pg_catalog.pg_namespace n ON n.oid=c.relnamespace
            WHERE n.nspname IN ('dbo','public') AND c.relkind='S'
            """).Single()[0];
        Require(count == tables.Count(x => x.Key != null).ToString(CultureInfo.InvariantCulture), "Unexpected or missing application identity sequence.");
    }

    private static void ValidateIndexes(IDbConnection connection, Table[] tables, int prefix)
    {
        var indexes = Read(connection, """
            SELECT t.relname,i.relname,x.indisunique,
                COALESCE((SELECT string_agg(COALESCE(a.attname,'<expression>')||CASE WHEN (x.indoption[k.o-1] & 1)=1 THEN ' DESC' ELSE ' ASC' END,',' ORDER BY k.o)
                    FROM unnest(x.indkey) WITH ORDINALITY k(n,o) LEFT JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.n),''),
                pg_catalog.pg_get_expr(x.indexprs,x.indrelid,false),
                COALESCE((SELECT string_agg(nc.nspname||'.'||c.collname,',' ORDER BY k.o) FROM unnest(x.indcollation) WITH ORDINALITY k(n,o)
                    JOIN pg_catalog.pg_collation c ON c.oid=k.n JOIN pg_catalog.pg_namespace nc ON nc.oid=c.collnamespace),''),
                x.indnullsnotdistinct,x.indisvalid,x.indisready,x.indpred IS NULL,x.indnkeyatts=x.indnatts,x.indimmediate
            FROM pg_catalog.pg_index x JOIN pg_catalog.pg_class t ON t.oid=x.indrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace JOIN pg_catalog.pg_class i ON i.oid=x.indexrelid
            WHERE n.nspname='dbo' AND NOT x.indisprimary
            """);
        Require(indexes.All(x => x.Skip(7).All(value => value == "True")), "Invalid, partial, nonready, included-column or deferred index.");
        var expected = tables.SelectMany(table => table.Indexes.Where(index => prefix >= 5 || !index.Name.StartsWith("IX_Users_Normalized", StringComparison.Ordinal))
            .Select(index =>
            {
                var expression = index.Expression ? NameExpression : "";
                var collation = index.Expression ? "pg_catalog.C" : string.Join(',', index.Columns.Split(',')
                    .Select(key => table.Columns.Single(x => x.Name == key.Split(' ')[0])).Where(x => Collatable(x.Type)).Select(_ => "pg_catalog.default"));
                return Join([table.Name, index.Name, index.Unique.ToString(), index.Columns, expression, collation, index.NullsNotDistinct.ToString()]);
            }));
        // PostgreSQL 18.7 may omit the visible dbo qualifier. Admit only these two
        // exact forms; cast types, their positions and parentheses are semantic.
        Equal(expected, indexes.Select(x => Join([x[0], x[1], x[2], x[3],
            x[4] == "\"CatalogNameKey\"((\"Name\")::text)" ? NameExpression : x[4], x[5], x[6]])), "Application index definitions are incompatible.");
    }

    private static void ValidateConstraints(IDbConnection connection, Table[] tables)
    {
        var constraints = Read(connection, """
            SELECT t.relname,c.contype::text,c.conname,
                array_to_string(ARRAY(SELECT a.attname FROM unnest(c.conkey) WITH ORDINALITY k(n,o)
                    JOIN pg_catalog.pg_attribute a ON a.attrelid=t.oid AND a.attnum=k.n ORDER BY k.o),','),
                COALESCE(rn.nspname,''),COALESCE(r.relname,''),
                array_to_string(ARRAY(SELECT a.attname FROM unnest(c.confkey) WITH ORDINALITY k(n,o)
                    JOIN pg_catalog.pg_attribute a ON a.attrelid=r.oid AND a.attnum=k.n ORDER BY k.o),','),
                c.confupdtype::text,c.confdeltype::text,c.condeferrable,c.condeferred,c.convalidated,c.confmatchtype::text,
                pg_catalog.pg_get_constraintdef(c.oid,true)
            FROM pg_catalog.pg_constraint c JOIN pg_catalog.pg_class t ON t.oid=c.conrelid
            JOIN pg_catalog.pg_namespace n ON n.oid=t.relnamespace
            LEFT JOIN pg_catalog.pg_class r ON r.oid=c.confrelid LEFT JOIN pg_catalog.pg_namespace rn ON rn.oid=r.relnamespace
            WHERE n.nspname='dbo' AND c.contype IN ('p','f','c','x')
            """);
        Require(constraints.All(x => x[9] == "False" && x[10] == "False" && x[11] == "True" && x[1] != "x"),
            "Application constraints must be immediate and validated.");
        Equal(tables.Where(x => x.Key != null).Select(x => x.Name + "|" + x.Key),
            constraints.Where(x => x[1] == "p").Select(x => x[0] + "|" + x[3]), "Application primary keys are incompatible.");
        Equal(tables.SelectMany(table => table.ForeignKeys.Select(key => Join([table.Name, key.Name, key.Column, "dbo", key.Target, key.TargetColumn, "a", key.Delete, "s"]))),
            constraints.Where(x => x[1] == "f").Select(x => Join([x[0], x[2], x[3], x[4], x[5], x[6], x[7], x[8], x[12]])), "Application foreign keys are incompatible.");
        // These eight predicates are the reviewed pg_get_constraintdef(..., true)
        // output for the required PostgreSQL 18.7. Compare it verbatim: parentheses,
        // NOT, casts and quoted values must retain their meaning.
        Equal(tables.SelectMany(table => table.Checks.Select(check => table.Name + "|" + check.Name + "|CHECK (" + check.Predicate + ")")),
            constraints.Where(x => x[1] == "c").Select(x => x[0] + "|" + x[2] + "|" + x[13]), "Application check constraints are incompatible.");
    }

    private static void ValidateFunction(IDbConnection connection, int prefix)
    {
        var functions = Read(connection, """
            SELECT p.proname,pg_catalog.pg_get_function_identity_arguments(p.oid),pg_catalog.pg_get_function_result(p.oid),
                l.lanname,p.provolatile::text,p.proisstrict,p.proparallel::text,p.prosecdef,array_to_string(p.proconfig,','),
                p.prokind::text,pg_catalog.pg_get_function_sqlbody(p.oid)
            FROM pg_catalog.pg_proc p JOIN pg_catalog.pg_namespace n ON n.oid=p.pronamespace
            JOIN pg_catalog.pg_language l ON l.oid=p.prolang WHERE n.nspname='dbo'
            """);
        if (prefix < 6)
        {
            Require(functions.Count == 0, "A pre-catalog prefix must not contain application functions.");
            return;
        }
        string[] metadata = ["CatalogNameKey", "input_name text", "text", "sql", "i", "True", "s", "False", "", "f"];
        Require(functions.Count == 1 && functions[0].Take(10).SequenceEqual(metadata), "The canonical catalog Name function is missing or incompatible.");
        var expectedBody = "RETURN pg_catalog.normalize(pg_catalog.casefold(pg_catalog.normalize(pg_catalog.btrim(input_name, '" +
            Whitespace + "'), 'NFD') COLLATE pg_catalog.pg_unicode_fast), 'NFC')";
        Require(CanonicalSql(functions[0][10]) == CanonicalSql(expectedBody), "The canonical catalog Name function body is incompatible.");
        var semantics = Read(connection, """
            SELECT bool_and(dbo."CatalogNameKey"(input) COLLATE pg_catalog."C" = expected COLLATE pg_catalog."C")
            FROM (VALUES ('EA','ea'),('Straße','strasse'),('ﬀ','ff'),('İ',U&'i\0307'),
                (U&'\03B1\0345\0301',U&'\03AC\03B9'),(U&'e\0301','é'),(' a ','a'),
                ('Ａ','ａ'),('á','á'),('ı','ı')) AS names(input,expected)
            """).Single()[0];
        Require(semantics == "True", "The canonical catalog Name semantics are incompatible.");
    }

    private static IEnumerable<string> ColumnRows(Table[] tables, int prefix) => tables.SelectMany(table =>
        table.Columns.Where(column => prefix >= 5 || table.Name != "Users" || column.Name is not ("NormalizedUsername" or "NormalizedEmail"))
            .Select((column, index) => Join([table.Name, (index + 1).ToString(CultureInfo.InvariantCulture), column.Name, column.Type,
                column.Nullable.ToString(), column.Identity ? "a" : "", column.Default ?? "", Collatable(column.Type) ? "pg_catalog.default" : ""])));

    private static bool Collatable(string type) => type == "text" || type.StartsWith("character", StringComparison.Ordinal);

    // Ignore formatting/redundant parentheses and parser-added scalar casts, retaining
    // quoted text verbatim (including the full whitespace vector and regex literals).
    private static string CanonicalSql(string sql)
    {
        var output = new StringBuilder();
        bool quotedText = false, quotedName = false;
        for (int i = 0; i < sql.Length; i++)
        {
            var c = sql[i];
            if (c == '\'' && !quotedName)
            {
                output.Append(c);
                if (quotedText && i + 1 < sql.Length && sql[i + 1] == '\'') { output.Append(sql[++i]); continue; }
                quotedText = !quotedText;
                continue;
            }
            if (c == '"' && !quotedText) { quotedName = !quotedName; output.Append(c); continue; }
            if (quotedText || quotedName) { output.Append(c); continue; }
            if (char.IsWhiteSpace(c) || c is '(' or ')' or ';') continue;
            output.Append(char.ToLowerInvariant(c));
        }
        return output.ToString().Replace("pg_catalog.", "", StringComparison.Ordinal)
            .Replace("::numeric", "", StringComparison.Ordinal).Replace("::text", "", StringComparison.Ordinal)
            .Replace("\"normalize\"", "normalize", StringComparison.Ordinal);
    }

    private static List<string[]> Read(IDbConnection connection, string sql)
    {
        using var command = connection.CreateCommand();
        command.CommandText = sql;
        command.CommandTimeout = 20;
        using var reader = command.ExecuteReader();
        List<string[]> rows = [];
        while (reader.Read())
        {
            var values = new string[reader.FieldCount];
            for (int i = 0; i < values.Length; i++)
                values[i] = reader.IsDBNull(i) ? "" : Convert.ToString(reader.GetValue(i), CultureInfo.InvariantCulture)!;
            rows.Add(values);
        }
        return rows;
    }

    private static string Join(string[] values) => string.Join('|', values);
    private static void Equal(IEnumerable<string> expected, IEnumerable<string> actual, string message) =>
        Require(expected.Order(StringComparer.Ordinal).SequenceEqual(actual.Order(StringComparer.Ordinal)), message);
    private static void Require(bool condition, string message) { if (!condition) throw Incompatible(message); }
    private static ValidationError Incompatible(string message) => new(ErrorCode, ErrorCode + ": " + message);

    private sealed record Column(string Name, string Type, bool Nullable = false, bool Identity = false, string? Default = null);
    private sealed record Index(string Name, bool Unique, string Columns, bool Expression = false, bool NullsNotDistinct = false);
    private sealed record ForeignKey(string Name, string Column, string Target, string TargetColumn = "Id", string Delete = "a");
    private sealed record Check(string Name, string Predicate);
    private sealed record Table(string Name, int Introduced, string? Key, Column[] Columns, Index[] Indexes, ForeignKey[] ForeignKeys, Check[] Checks);
    private static Column C(string name, string type, bool nullable = false, string? value = null) => new(name, type, nullable, Default: value);
    private static Column V(string name, int size, bool nullable = false, string? value = null) => C(name, "character varying(" + size + ")", nullable, value);
    private static Column Id(string name = "Id", string type = "integer") => new(name, type, Identity: true);
    private static Index Unique(string table, string column) => new("UX_" + table + "_" + column, true, column + " ASC");
    private static Index NameIndex(string table) => new("UX_" + table + "_Name", true, "<expression> ASC", Expression: true);
    private static ForeignKey Reference(string table, string column, string target, string key = "Id", string delete = "a") => new("FK_" + table + "_" + column, column, target, key, delete);
    private static Check Constraint(string table, string name, string predicate) => new("CK_" + table + "_" + name, predicate);
    private static Table Named(string table) => new(table, 6, "Id", [Id(), V("Name", 120), V("Description", 500, true)], [NameIndex(table)], [], []);

    private static Table Party(string table) => new(table, 6, "Id",
        [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true), V("Street", 250), V("City", 100), V("State", 100), V("ZipCode", 30),
         V("Country", 100, true), V("PhoneNumber", 40), V("FaxNumber", 40, true), V("EmailAddress", 254), V("Website", 254, true),
         V("WhatsApp", 254, true), V("LinkedIn", 254, true), V("Facebook", 254, true), V("Instagram", 254, true), V("TwitterX", 254, true), V("TikTok", 254, true),
         C(table + "GroupId", "integer"), C(table + "CategoryId", "integer")],
        [Unique(table, "Number")], [Reference(table, table + "GroupId", table + "Group"), Reference(table, table + "CategoryId", table + "Category")], []);
    private static Table Contact(string table) => new(table + "Contact", 6, "Id",
        [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true), V("JobTitle", 120), V("PhoneNumber", 40), V("EmailAddress", 254), C(table + "Id", "integer", true)],
        [Unique(table + "Contact", "Number")], [Reference(table + "Contact", table + "Id", table)], []);

    // Source-reviewed object stages. These constants describe compatibility, not seed
    // data: existing users, names, settings and identities may be legitimately populated.
    private static readonly Table[] Tables =
    [
        new("VersionInfo", 1, null, [C("Version", "bigint"), C("AppliedOn", "timestamp without time zone", true), V("Description", 1024, true)],
            [new("UC_Version", true, "Version ASC")], [], []),
        new("Users", 1, "UserId",
            [Id("UserId"), V("Username", 100), V("DisplayName", 100), V("Email", 100, true), V("Source", 4), V("PasswordHash", 86), V("PasswordSalt", 10),
             C("LastDirectoryUpdate", "timestamp without time zone", true), V("UserImage", 100, true), C("InsertDate", "timestamp without time zone"), C("InsertUserId", "integer"),
             C("UpdateDate", "timestamp without time zone", true), C("UpdateUserId", "integer", true), C("IsActive", "smallint", value: "1"),
             V("NormalizedUsername", 100), V("NormalizedEmail", 100, true)],
            [new("IX_Users_Username", true, "Username ASC"), new("IX_Users_NormalizedUsername", true, "NormalizedUsername ASC"), new("IX_Users_NormalizedEmail", false, "NormalizedEmail ASC")], [], []),
        new("Languages", 1, "Id", [Id(), V("LanguageId", 10), V("LanguageName", 50)], [new("IX_Languages_LanguageId", true, "LanguageId ASC")], [], []),
        new("Roles", 2, "RoleId", [Id("RoleId"), V("RoleName", 100)], [], [], []),
        new("UserPermissions", 2, "UserPermissionId", [Id("UserPermissionId", "bigint"), C("UserId", "integer"), V("PermissionKey", 100), C("Granted", "boolean", value: "true")],
            [new("UQ_UserPerm_UserId_PermKey", true, "UserId ASC,PermissionKey ASC")], [Reference("UserPermissions", "UserId", "Users", "UserId")], []),
        new("RolePermissions", 2, "RolePermissionId", [Id("RolePermissionId", "bigint"), C("RoleId", "integer"), V("PermissionKey", 100)],
            [new("UQ_RolePerm_RoleId_PermKey", true, "RoleId ASC,PermissionKey ASC")], [Reference("RolePermissions", "RoleId", "Roles", "RoleId")], []),
        new("UserRoles", 2, "UserRoleId", [Id("UserRoleId", "bigint"), C("UserId", "integer"), C("RoleId", "integer")],
            [new("UQ_UserRoles_UserId_RoleId", true, "UserId ASC,RoleId ASC"), new("IX_UserRoles_RoleId_UserId", false, "RoleId ASC,UserId ASC")],
            [Reference("UserRoles", "UserId", "Users", "UserId"), Reference("UserRoles", "RoleId", "Roles", "RoleId")], []),
        new("UserPreferences", 3, "UserPreferenceId", [Id("UserPreferenceId"), C("UserId", "integer"), V("PreferenceType", 50), V("Name", 150), C("Value", "text", true)],
            [new("IX_UserPref_UID_PrefType_Name", true, "UserId ASC,PreferenceType ASC,Name ASC")], [], []),
        new("Exceptions", 4, "Id",
            [Id("Id", "bigint"), C("GUID", "uuid"), V("ApplicationName", 50), V("MachineName", 50), C("CreationDate", "timestamp without time zone"), V("Type", 100),
             C("IsProtected", "boolean", value: "true"), V("Host", 100, true), V("Url", 500, true), V("HTTPMethod", 10, true), V("IPAddress", 40, true),
             V("Source", 100, true), V("Message", 1000, true), C("Detail", "text", true), C("StatusCode", "integer", true), C("SQL", "text", true),
             C("DeletionDate", "timestamp without time zone", true), C("FullJson", "text", true), C("ErrorHash", "integer", true), C("DuplicateCount", "integer", value: "1")],
            [new("IX_Exceptions_GUID_App_Del_Cre", false, "GUID ASC,ApplicationName ASC,DeletionDate ASC,CreationDate DESC"),
             new("IX_Exceptions_Hash_App_Cre_Del", false, "ErrorHash ASC,ApplicationName ASC,CreationDate DESC,DeletionDate ASC"),
             new("IX_Exceptions_App_Del_Cre", false, "ApplicationName ASC,DeletionDate ASC,CreationDate DESC")], [], []),
        Named("Warehouse"), Named("UnitMeasure"), Named("ProductGroup"), Named("CustomerGroup"), Named("CustomerCategory"), Named("VendorGroup"), Named("VendorCategory"),
        new("Product", 6, "Id",
            [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true), C("Physical", "boolean", value: "true"),
             C("UnitPrice", "numeric(19,6)", value: "0"), C("BaseUnitMeasureId", "integer"), C("ProductGroupId", "integer")],
            [Unique("Product", "Number")], [Reference("Product", "BaseUnitMeasureId", "UnitMeasure"), Reference("Product", "ProductGroupId", "ProductGroup")],
            [Constraint("Product", "UnitPrice", "\"UnitPrice\" >= 0::numeric AND \"UnitPrice\" <> 'NaN'::numeric")]),
        new("ProductUnitConversion", 6, "Id", [Id(), C("ProductId", "integer"), C("UnitMeasureId", "integer"), C("Factor", "numeric(19,9)")],
            [new("UX_ProductUnitConversion_ProductId_UnitMeasureId", true, "ProductId ASC,UnitMeasureId ASC")],
            [Reference("ProductUnitConversion", "ProductId", "Product"), Reference("ProductUnitConversion", "UnitMeasureId", "UnitMeasure")],
            [Constraint("ProductUnitConversion", "Factor", "\"Factor\" > 0::numeric AND \"Factor\" <> 'NaN'::numeric")]),
        Party("Customer"), Contact("Customer"), Party("Vendor"), Contact("Vendor"),
        new("Tax", 6, "Id", [Id(), V("Name", 120), V("Description", 500, true), C("Percentage", "numeric(9,6)")], [NameIndex("Tax")], [],
            [Constraint("Tax", "Percentage", "\"Percentage\" >= 0::numeric AND \"Percentage\" <= 100::numeric")]),
        new("CompanySettings", 6, "Id",
            [Id(), V("Name", 120), V("Description", 500, true), C("BaseCurrency", "character(3)", value: "'VND'::bpchar"),
             C("DisplayDecimals", "smallint", value: "0"), V("BusinessTimeZone", 100, value: "'Asia/Ho_Chi_Minh'::character varying"),
             V("Street", 250, true), V("City", 100, true), V("State", 100, true), V("ZipCode", 30, true), V("Country", 100, true),
             V("PhoneNumber", 40, true), V("FaxNumber", 40, true), V("EmailAddress", 254, true), V("Website", 254, true)], [], [],
            [Constraint("CompanySettings", "Singleton", "\"Id\" = 1"), Constraint("CompanySettings", "DisplayDecimals", "\"DisplayDecimals\" >= 0 AND \"DisplayDecimals\" <= 6")]),
        new("NumberSequence", 6, "Id", [Id(), V("SequenceKey", 40), V("Prefix", 8), C("LastValue", "integer")],
            [Unique("NumberSequence", "SequenceKey"), Unique("NumberSequence", "Prefix")], [],
            [Constraint("NumberSequence", "Prefix", "(\"Prefix\"::text COLLATE \"C\") ~ '^[A-Z]+$'::text"), Constraint("NumberSequence", "LastValue", "\"LastValue\" >= 0")]),
        new("UserWarehouseGrant", 7, "Id", [Id(), C("UserId", "integer"), C("WarehouseId", "integer", true), C("AllWarehouses", "boolean", value: "false")],
            [new("UX_UserWarehouseGrant_UserId_WarehouseId", true, "UserId ASC,WarehouseId ASC", NullsNotDistinct: true)],
            [Reference("UserWarehouseGrant", "UserId", "Users", "UserId", "c"), Reference("UserWarehouseGrant", "WarehouseId", "Warehouse")],
            [Constraint("UserWarehouseGrant", "Scope", "\"AllWarehouses\" AND \"WarehouseId\" IS NULL OR NOT \"AllWarehouses\" AND \"WarehouseId\" IS NOT NULL")])
    ];
}
