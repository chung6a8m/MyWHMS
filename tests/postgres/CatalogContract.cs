using System.Collections.ObjectModel;

namespace PostgresFixture;

internal enum PostgresStage { PG01, PG02, PG03A }
internal enum PostgresCheckSet { Full, Schema, Names, Catalog, Uom, Scope, Http, Browser, Locks }

internal static class PostgresSelections
{
    internal static PostgresCheckSet[] CatalogSets =>
        [PostgresCheckSet.Full, PostgresCheckSet.Schema, PostgresCheckSet.Names,
            PostgresCheckSet.Catalog, PostgresCheckSet.Uom, PostgresCheckSet.Scope,
            PostgresCheckSet.Http, PostgresCheckSet.Browser];

    internal static bool Admitted(PostgresStage stage, PostgresCheckSet set) => stage switch
    {
        PostgresStage.PG01 => set == PostgresCheckSet.Full,
        PostgresStage.PG02 => CatalogSets.Contains(set),
        PostgresStage.PG03A => set == PostgresCheckSet.Locks,
        _ => false
    };
}

// Independent expectations transcribed from docs/engineering/WHMS-PG-02.md §§2–5.
// Constructors below expand fixed source literals; they never discover candidate metadata.
internal static class CatalogContract
{
    public const string Capability = "PostgresCatalogs";
    public const string UnicodeVersion = "16.0";
    public const string NameAlgorithm = "NFC(casefold(NFD(TrimWhitespace(s)) COLLATE pg_catalog.pg_unicode_fast))";
    public const string NameComparisonCollation = "pg_catalog.C";
    public static IReadOnlyDictionary<string, string> ConstraintSqlStates => new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
    {
        ["unique"] = "23505", ["foreign-key"] = "23503", ["not-null"] = "23502", ["check"] = "23514", ["numeric-overflow"] = "22003"
    });
    public const string NameIndexExpression = "dbo.\"CatalogNameKey\"((\"Name\")::text)";
    public const string NameFunctionBody = """
        RETURN pg_catalog.normalize(
          pg_catalog.casefold(
            pg_catalog.normalize(
              pg_catalog.btrim(input_name,
                U&'\0009\000A\000B\000C\000D\0020\0085\00A0\1680\2000\2001\2002\2003\2004\2005\2006\2007\2008\2009\200A\2028\2029\202F\205F\3000'),
              'NFD') COLLATE pg_catalog.pg_unicode_fast),
          'NFC');
        """;
    public static readonly FoundationContract.Function NameFunction = new("CatalogNameKey", "input_name text", "text", "sql", "i", true, "s", false, NameFunctionBody);

    private static readonly long[] versions = [20141103140000, 20141111113000, 20160515072600, 20161029130000,
        20261105120000, 20261213010000, 20261213020000];
    public static long[] Versions => [.. versions];
    public static string[] MigrationTypes => [.. FoundationContract.MigrationTypes,
        "MyWHMS.Migrations.Postgres.PostgresDB_20261213_0100_MasterData",
        "MyWHMS.Migrations.Postgres.PostgresDB_20261213_0200_WarehouseAccess"];
    public static string[] NamedTables => ["Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory", "Tax"];
    public static string[] NumberedTables => ["Product", "Customer", "Vendor", "CustomerContact", "VendorContact"];
    public static string[] CatalogTableNames => ["Warehouse", "UnitMeasure", "ProductGroup", "CustomerGroup", "CustomerCategory", "VendorGroup", "VendorCategory",
        "Product", "ProductUnitConversion", "Customer", "CustomerContact", "Vendor", "VendorContact", "Tax", "CompanySettings", "NumberSequence", "UserWarehouseGrant"];
    public static int[] TrimCodePoints => [0x0009, 0x000A, 0x000B, 0x000C, 0x000D, 0x0020, 0x0085, 0x00A0, 0x1680,
        0x2000, 0x2001, 0x2002, 0x2003, 0x2004, 0x2005, 0x2006, 0x2007, 0x2008, 0x2009, 0x200A, 0x2028, 0x2029, 0x202F, 0x205F, 0x3000];

    public sealed record NameCase(string Id, string Left, string Right, bool Equal, string LeftKey, string RightKey);
    // Key answers are literal Unicode 16 expectations, never .NET lower/casefold/Normalize results.
    public static NameCase[] NameCases => [
        new("ascii-case", "EA", "ea", true, "ea", "ea"),
        new("accent-case", "\u00C1", "\u00E1", true, "\u00E1", "\u00E1"),
        new("accent-acute-distinct", "a", "\u00E1", false, "a", "\u00E1"),
        new("accent-breve-distinct", "a", "\u0103", false, "a", "\u0103"),
        new("accent-circumflex-distinct", "a", "\u00E2", false, "a", "\u00E2"),
        new("d-stroke-distinct", "d", "\u0111", false, "d", "\u0111"),
        new("vietnamese-nfc", "\u1EAF", "a\u0306\u0301", true, "\u1EAF", "\u1EAF"),
        new("acute-nfc", "\u00E9", "e\u0301", true, "\u00E9", "\u00E9"),
        new("combining-order", "a\u0301\u0323", "a\u0323\u0301", true, "\u1EA1\u0301", "\u1EA1\u0301"),
        new("interior-space", "A B", "AB", false, "a b", "ab"),
        new("zero-width-space", "\u200BEA\u200B", "ea", false, "\u200Bea\u200B", "ea"),
        new("bom-significant", "\uFEFFEA\uFEFF", "ea", false, "\uFEFFea\uFEFF", "ea"),
        new("sharp-s", "Stra\u00DFe", "STRASSE", true, "strasse", "strasse"),
        new("sigma-final", "\u03C3", "\u03C2", true, "\u03C3", "\u03C3"),
        new("sigma-capital", "\u03A3", "\u03C2", true, "\u03C3", "\u03C3"),
        new("folding-ligature", "\uFB00", "ff", true, "ff", "ff"),
        new("ascii-i", "I", "i", true, "i", "i"),
        new("dotted-i-nfc", "\u0130", "i\u0307", true, "i\u0307", "i\u0307"),
        new("dotted-i-distinct", "\u0130", "i", false, "i\u0307", "i"),
        new("dotless-i-distinct", "\u0131", "I", false, "\u0131", "i"),
        new("fullwidth-distinct", "\uFF21", "A", false, "\uFF41", "a"),
        new("greek-ypogegrammeni", "\u1FB7", "\u03B1\u0342\u0345", true, "\u1FB6\u03B9", "\u1FB6\u03B9"),
        new("greek-prefold-order", "\u03B1\u0345\u0301", "\u03B1\u0301\u0345", true, "\u03AC\u03B9", "\u03AC\u03B9"),
        new("literal-percent", "A%B", "a%b", true, "a%b", "a%b"),
        new("literal-underscore", "A_B", "a_b", true, "a_b", "a_b"),
        new("literal-backslash", "A\\B", "a\\b", true, "a\\b", "a\\b"),
        new("literal-apostrophe", "O'EA", "o'ea", true, "o'ea", "o'ea"),
        new("empty-whitespace", "", " \t\u3000", true, "", ""),
        .. TrimCodePoints.Select(cp => new NameCase("trim-U" + cp.ToString("X4"), char.ConvertFromUtf32(cp) + "EA" + char.ConvertFromUtf32(cp), "ea", true, "ea", "ea"))];

    private static FoundationContract.Column C(string name, string type, bool nullable = false, string? value = null) => new(name, type, nullable, "", value);
    private static FoundationContract.Column V(string name, int length, bool nullable = false, string? value = null) => C(name, "character varying(" + length + ")", nullable, value);
    private static FoundationContract.Column Id() => new("Id", "integer", false, "a");
    private static FoundationContract.Index U(string table, string column) => new("UX_" + table + "_" + column, true, column + " ASC");
    private static FoundationContract.Index NameIndex(string table) => new("UX_" + table + "_Name", true, "<expression> ASC", NameIndexExpression, NameComparisonCollation);
    private static FoundationContract.ForeignKey F(string table, string column, string target, string targetColumn = "Id", string delete = "a") =>
        new("FK_" + table + "_" + column, column, target, targetColumn, DeleteAction: delete);
    private static FoundationContract.Check K(string table, string name, string predicate) => new("CK_" + table + "_" + name, predicate);
    private static FoundationContract.Table Named(string table) => new(table, "Id", [Id(), V("Name", 120), V("Description", 500, true)], [NameIndex(table)], []);
    private static FoundationContract.Table Party(string table) => new(table, "Id", [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true),
        V("Street", 250), V("City", 100), V("State", 100), V("ZipCode", 30), V("Country", 100, true), V("PhoneNumber", 40), V("FaxNumber", 40, true),
        V("EmailAddress", 254), V("Website", 254, true), V("WhatsApp", 254, true), V("LinkedIn", 254, true), V("Facebook", 254, true),
        V("Instagram", 254, true), V("TwitterX", 254, true), V("TikTok", 254, true), C(table + "GroupId", "integer"), C(table + "CategoryId", "integer")],
        [U(table, "Number")], [F(table, table + "GroupId", table + "Group"), F(table, table + "CategoryId", table + "Category")]);
    private static FoundationContract.Table Contact(string party) => new(party + "Contact", "Id", [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true),
        V("JobTitle", 120), V("PhoneNumber", 40), V("EmailAddress", 254), C(party + "Id", "integer", true)],
        [U(party + "Contact", "Number")], [F(party + "Contact", party + "Id", party)]);

    public static FoundationContract.Table[] AddedTables => [
        .. NamedTables.Where(x => x != "Tax").Select(Named),
        new("Product", "Id", [Id(), V("Number", 32), V("Name", 120), V("Description", 500, true), C("Physical", "boolean", value: "true"),
            C("UnitPrice", "numeric(19,6)", value: "0"), C("BaseUnitMeasureId", "integer"), C("ProductGroupId", "integer")],
            [U("Product", "Number")], [F("Product", "BaseUnitMeasureId", "UnitMeasure"), F("Product", "ProductGroupId", "ProductGroup")],
            [K("Product", "UnitPrice", "\"UnitPrice\" >= 0 AND \"UnitPrice\" <> 'NaN'::numeric")]),
        new("ProductUnitConversion", "Id", [Id(), C("ProductId", "integer"), C("UnitMeasureId", "integer"), C("Factor", "numeric(19,9)")],
            [new("UX_ProductUnitConversion_ProductId_UnitMeasureId", true, "ProductId ASC,UnitMeasureId ASC")],
            [F("ProductUnitConversion", "ProductId", "Product"), F("ProductUnitConversion", "UnitMeasureId", "UnitMeasure")],
            [K("ProductUnitConversion", "Factor", "\"Factor\" > 0 AND \"Factor\" <> 'NaN'::numeric")]),
        Party("Customer"), Contact("Customer"), Party("Vendor"), Contact("Vendor"),
        new("Tax", "Id", [Id(), V("Name", 120), V("Description", 500, true), C("Percentage", "numeric(9,6)")], [NameIndex("Tax")], [],
            [K("Tax", "Percentage", "\"Percentage\" >= 0 AND \"Percentage\" <= 100")]),
        new("CompanySettings", "Id", [Id(), V("Name", 120), V("Description", 500, true), C("BaseCurrency", "character(3)", value: "'VND'::bpchar"),
            C("DisplayDecimals", "smallint", value: "0"), V("BusinessTimeZone", 100, value: "'Asia/Ho_Chi_Minh'::character varying"),
            V("Street", 250, true), V("City", 100, true), V("State", 100, true), V("ZipCode", 30, true), V("Country", 100, true),
            V("PhoneNumber", 40, true), V("FaxNumber", 40, true), V("EmailAddress", 254, true), V("Website", 254, true)], [], [],
            [K("CompanySettings", "Singleton", "\"Id\" = 1"), K("CompanySettings", "DisplayDecimals", "\"DisplayDecimals\" >= 0 AND \"DisplayDecimals\" <= 6")]),
        new("NumberSequence", "Id", [Id(), V("SequenceKey", 40), V("Prefix", 8), C("LastValue", "integer")],
            [U("NumberSequence", "SequenceKey"), U("NumberSequence", "Prefix")], [],
            [K("NumberSequence", "Prefix", "\"Prefix\" COLLATE \"C\" ~ '^[A-Z]+$'::text"), K("NumberSequence", "LastValue", "\"LastValue\" >= 0")]),
        new("UserWarehouseGrant", "Id", [Id(), C("UserId", "integer"), C("WarehouseId", "integer", true), C("AllWarehouses", "boolean", value: "false")],
            [new("UX_UserWarehouseGrant_UserId_WarehouseId", true, "UserId ASC,WarehouseId ASC", NullsNotDistinct: true)],
            [F("UserWarehouseGrant", "UserId", "Users", "UserId", "c"), F("UserWarehouseGrant", "WarehouseId", "Warehouse")],
            [K("UserWarehouseGrant", "Scope", "\"AllWarehouses\" AND \"WarehouseId\" IS NULL OR NOT \"AllWarehouses\" AND \"WarehouseId\" IS NOT NULL")])];
    public static FoundationContract.Table[] Tables => [.. FoundationContract.Tables, .. AddedTables];
    public sealed record SourceStage(int PrefixLength, long[] Versions, FoundationContract.Table[] Tables, bool NameFunction);
    public static SourceStage[] SourceStages => Enumerable.Range(0, 8).Select(prefix =>
    {
        if (prefix == 0) return new SourceStage(0, [], [], false);
        string[] names = prefix switch
        {
            1 => ["VersionInfo", "Users", "Languages"],
            2 => ["VersionInfo", "Users", "Languages", "UserPermissions", "Roles", "RolePermissions", "UserRoles"],
            3 => ["VersionInfo", "Users", "Languages", "UserPermissions", "Roles", "RolePermissions", "UserRoles", "UserPreferences"],
            _ => FoundationContract.Tables.Select(x => x.Name).ToArray()
        };
        var foundation = FoundationContract.Tables.Where(x => names.Contains(x.Name, StringComparer.Ordinal)).Select(table =>
            table.Name == "Users" && prefix < 5 ? table with
            {
                Columns = table.Columns.Where(x => x.Name is not ("NormalizedUsername" or "NormalizedEmail")).ToArray(),
                Indexes = table.Indexes.Where(x => x.Name is not ("IX_Users_NormalizedUsername" or "IX_Users_NormalizedEmail")).ToArray()
            } : table).ToArray();
        return new SourceStage(prefix, versions[..prefix], [.. foundation,
            .. (prefix >= 6 ? AddedTables.Where(x => prefix == 7 || x.Name != "UserWarehouseGrant") : [])], prefix >= 6);
    }).ToArray();
    public static string[] NumberSeeds => ["Product|PRD|0", "Customer|CST|0", "Vendor|VND|0", "CustomerContact|CC|0", "VendorContact|VC|0"];
    public static IReadOnlyDictionary<string, object?> CompanySeed => new ReadOnlyDictionary<string, object?>(new Dictionary<string, object?>
    {
        ["Id"] = 1, ["Name"] = "MyWHMS", ["Description"] = null, ["BaseCurrency"] = "VND", ["DisplayDecimals"] = (short)0,
        ["BusinessTimeZone"] = "Asia/Ho_Chi_Minh", ["Street"] = null, ["City"] = null, ["State"] = null, ["ZipCode"] = null,
        ["Country"] = null, ["PhoneNumber"] = null, ["FaxNumber"] = null, ["EmailAddress"] = null, ["Website"] = null
    });
    public static string[] EmptySeedTables => CatalogTableNames.Where(x => x is not ("CompanySettings" or "NumberSequence")).ToArray();

    public static string[] PermissionAdditions => ["MasterData:Read", "MasterData:Manage", "Settings:Read", "Settings:Manage", "Warehouse:View",
        "Warehouse:Create", "Warehouse:Update", "Warehouse:Delete", "Warehouse:Export", "Warehouse:ManageScope"];
    public static string[] AdminPermissions => ["Administration:Security", "Administration:Translation", .. PermissionAdditions];
    public static string[] OrdinaryPermissions => ["Administration:Translation", "Warehouse:View"];
    public static string[] FormColumns => ["MasterData.Warehouse", "MasterData.UnitMeasure", "MasterData.ProductGroup", "MasterData.Product", "MasterData.ProductUnitConversion",
        "MasterData.CustomerGroup", "MasterData.CustomerCategory", "MasterData.Customer", "MasterData.CustomerContact", "MasterData.VendorGroup", "MasterData.VendorCategory",
        "MasterData.Vendor", "MasterData.VendorContact", "Settings.Tax", "Settings.CompanySettings", "Settings.NumberSequence", "WarehouseSecurity.UserWarehouseGrant"];
    public static string[] LookupScripts => ["Lookup.MasterData.UnitMeasure", "Lookup.MasterData.ProductGroup", "Lookup.MasterData.CustomerGroup", "Lookup.MasterData.CustomerCategory",
        "Lookup.MasterData.VendorGroup", "Lookup.MasterData.VendorCategory", "Lookup.MasterData.Product", "Lookup.MasterData.Customer", "Lookup.MasterData.Vendor",
        "Lookup.MasterData.CustomerContact", "Lookup.MasterData.VendorContact", "Lookup.WarehouseSecurity.ScopeWarehouse", "Lookup.WarehouseSecurity.ScopeUser"];
    public static string[] DataScripts => [.. FoundationContract.DataScripts, .. FormColumns.SelectMany(x => new[] { "Form." + x, "Columns." + x }), .. LookupScripts];
    public static string[] ActionAdditions => FormColumns.SelectMany(module =>
    {
        var parts = module.Split('.');
        string[] actions = module switch
        {
            "Settings.CompanySettings" => ["Update", "Retrieve", "List", "ListExcel"],
            "Settings.NumberSequence" => ["Retrieve", "List", "ListExcel"],
            "WarehouseSecurity.UserWarehouseGrant" => ["Create", "Update", "Delete", "Retrieve", "List"],
            "MasterData.Warehouse" => ["Create", "Update", "Delete", "Retrieve", "List", "ListExcel", "Summary"],
            _ => ["Create", "Update", "Delete", "Retrieve", "List", "ListExcel"]
        };
        return new[] { $"MyWHMS.{parts[0]}.Pages.{parts[1]}Page/Index/GET" }
            .Concat(actions.Select(action => $"MyWHMS.{parts[0]}.Endpoints.{parts[1]}Endpoint/{action}/POST"));
    }).ToArray();
    public static (string Method, string Path)[] DeniedRoutes => [("POST", "/Services/Purchasing/PurchaseOrder/List"), ("GET", "/Reports/Warehouse/Print"),
        ("GET", "/Services/Mobile/V1/Bootstrap"), ("GET", "/DynamicData/Form.Membership.SignUp"), ("GET", "/DynJS.axd/Form.Membership.SignUp.js")];
    public static string[] ValidWarehouseQueries => ["", "?refreshWarehouseScope=false", "?refreshWarehouseScope=FALSE", "?refreshWarehouseScope=true", "?refreshWarehouseScope=TrUe"];
    public static string[] InvalidWarehouseQueries => ["?refreshWarehouseScope=false&refreshWarehouseScope=false", "?refreshWarehouseScope=", "?refreshWarehouseScope=invalid", "?refreshWarehouseScope=true&refreshWarehouseScope=false"];
    public static string[] SchemaStageChecks => [.. Enumerable.Range(0, 8).Select(prefix => "source-prefix/" + prefix), "duplicate-version", "version-gap", "unknown-version",
        "later-version-no-table", "business-without-versioninfo", "missing-prefix-object", "missing-current-table", "public-shadow", "partitioned-relation", "foreign-relation",
        "view-relation", "materialized-view-relation", "later-ledger-no-version", "later-operation-no-version", "confirmed-document-no-version", "preflight-before-migrate"];
    public static string[] ActiveHistoryChecks => ["active-full-stage-required", "active-later-version-no-table", "active-later-ledger-no-version", "active-later-operation-no-version",
        "active-confirmed-document-no-version", "active-missing-current-table", "active-public-shadow", "active-unexpected-relation-kind",
        .. new[] { "BaseUnitMeasureId", "Physical", "BaseCurrency", "BusinessTimeZone" }.SelectMany(columnName => new[] { "valid-change/" + columnName, "running-process-reject/" + columnName }),
        "rejection-preserves-values-and-counters", "caller-rollback-after-compatibility-error"];
    public static string[] ScopePersistenceChecks => ["admin-no-grant", "ordinary-no-grant", "specific-grant", "all-grant", "specific-and-all", "functional-permission-independent",
        "unauthorized-versus-missing", "list", "retrieve", "summary", "service-selection", "administrative-lookups", "no-superadmin-bypass", "all-grant-absent-warehouse-denied"];
    public static string[] ScopeHttpChecks => ["export", "session-scope", "same-cookie-role", "same-cookie-membership", "same-cookie-permission", "same-cookie-grant", "same-cookie-account"];
    public static string[] FocusedHarnessChecks => ["artifact-source-profile", "exact-toolchain-locks", "fixture-input-hashes", "closed-required-ledger", "checked-vector",
        "focused-ineligible", "all-owned-databases", "all-owned-processes", "scratch-ownership"];

    public sealed record FoundationMapping(string Assertion, string PG01, string PG02, string Owner);
    public static FoundationMapping[] FoundationMappings => [
        new("PG01-02/postgres-selection; PG01-04/migrate-fresh,versions; PG01-05/repeat-migrate", "Five shared types/IDs", "Seven exact types/IDs", "Task2"),
        new("PG01-03/schema-location; PG01-04/generated-identities", "9 tables including VersionInfo", "26 tables including VersionInfo, 25 owned identity sequences, no public shadow/application relations", "Task2"),
        new("PG01-04/columns/*,keys/*,expression-index-rejected", "Foundation shapes and no expression indexes", "Same foundation shapes plus PG02-01 shapes; exactly eight approved expressions and no other expression index", "Task2"),
        new("PG01-04/seed; PG01-05/*", "Fresh one-admin seed and populated repeat/start/restart", "Fresh seed remains separate from populated PG01 upgrade and current catalog sentinels", "Task2"),
        new("PG01-07/declared-action-policy,dynamic-policy,before-db-gate,forbidden-routes", "Foundation-only allowlist", "Exact catalog/scope additions; future capabilities remain closed", "Task7"),
        new("PG01-07/native-permission-policy,admin-envelope,ordinary-envelope", "Business keys filtered; translation-only ordinary envelope", "Restricted admin; twelve admin keys; ordinary translation and Warehouse:View; functional permission does not supply scope", "Task7"),
        new("PG01-07/warehouse-parameters,alternate-inputs,account-precedence", "Warehouse refresh true unavailable", "Single true/false query admitted; malformed/duplicate rejected; body cannot override; account precedence retained", "Tasks6/7"),
        new("PG01-07/admin-shell,dynamic-transports", "PostgresFoundation header and foundation landing", "PostgresCatalogs header; bounded catalog landing; both native dynamic transports", "Task7"),
        new("PG01-01/*; PG01-06/*; PG01-07/permission-*; PG01-08/*", "Provider/auth, 44 lifecycle checks, races and typed values", "Same assertion intent and original Ruling14 ownership; rerun on current assemblies", "Tasks2/7"),
        new("PG01-09/cleanup-main,processes-stopped,primary-process-cleanup,stalled-drain-bound", "One main database; all child processes drained", "Exact planned fresh/upgrade database vector; every created database/process owned and cleaned; original primary error/drain semantics", "Tasks1/2/9")];

    private static Dictionary<string, string[]> CumulativeFoundation() => new(StringComparer.Ordinal)
    {
        ["PG01-01"] = [.. FoundationContract.Required["PG01-01"]],
        ["PG01-02"] = [.. FoundationContract.Required["PG01-02"]],
        ["PG01-03"] = [.. FoundationContract.Required["PG01-03"]],
        ["PG01-04"] = [.. FoundationContract.Required["PG01-04"]],
        ["PG01-05"] = [.. FoundationContract.Required["PG01-05"]],
        ["PG01-06"] = [.. FoundationContract.Required["PG01-06"]],
        ["PG01-07"] = [.. FoundationContract.Required["PG01-07"]],
        ["PG01-08"] = [.. FoundationContract.Required["PG01-08"]],
        ["PG01-09"] = [.. FoundationContract.Required["PG01-09"]]
    };

    // Case ownership is frozen here before runtime implementations arrive.
    public static IReadOnlyDictionary<string, string> Owners => new ReadOnlyDictionary<string, string>(new Dictionary<string, string>
    {
        ["PG02-01"] = "Task2", ["PG02-02"] = "Task2", ["PG02-03"] = "Tasks4/7", ["PG02-04"] = "Task4", ["PG02-05"] = "Task5",
        ["PG02-06"] = "Tasks2/5/7", ["PG02-07"] = "Tasks6/7", ["PG02-08"] = "Tasks6/7", ["PG02-09"] = "Tasks2/3/7/8",
        ["PG02-10"] = "Task7", ["PG02-11"] = "Task8", ["PG02-12"] = "Task9", ["PG02-13"] = "Task9", ["PG02-14"] = "Tasks1/2/9"
    });
    private static Dictionary<string, string[]> AddedRequired() => new(StringComparer.Ordinal)
    {
        ["PG02-01"] = ["selected-types", "applied-versions", "unicode-preflight", "relation-census", "function-metadata", "function-body", "function-semantics", "no-triggers-or-namekey-columns",
            .. CatalogTableNames.SelectMany(table => new[] { "columns/" + table, "keys/" + table }),
            .. AddedTables.SelectMany(table => (table.Checks ?? []).Select(check => "check-definition/" + check.Name)),
            .. NamedTables.Select(table => "expression-index/" + table), "identity-ownership", "identity-allocation", "company-seed", "number-seeds", "empty-seeds", "seed-identity-state",
            "direct-unique", "direct-foreign-keys", "user-delete-cascade", "nulls-not-distinct", "direct-not-null", "numeric-overflow",
            .. AddedTables.SelectMany(table => (table.Checks ?? []).Select(check => "check-rejection/" + check.Name))],
        ["PG02-02"] = ["baseline-artifact", "baseline-real-migrate", "baseline-five-versions", "baseline-populated-sentinels", "upgrade-seven-versions", "upgrade-schema",
            "upgrade-foundation-rows", "upgrade-foundation-metadata", "upgrade-foundation-identities", "upgrade-versioninfo-preserved", "current-populated-catalogs",
            "current-repeat", "current-start", "current-restart", "distinct-process-identities", "baseline-process-released"],
        ["PG02-03"] = [.. CatalogTableNames.Where(x => x is not ("CompanySettings" or "NumberSequence")).Select(table => "native-crud/" + table),
            "joins", "nullable-contacts", "singleton-update", "singleton-create-delete-denied", "counter-read-only", "product-decimal-text", "factor-decimal-text", "tax-decimal-text",
            "native-validation-errors", "native-foreign-key-errors", .. NumberedTables.Select(table => "numbered-save/" + table)],
        ["PG02-04"] = [.. NumberedTables.Select(table => "namespace/" + table), "commit", "rollback", "downstream-save-failure", "missing-namespace", "exhausted-namespace", "concurrent-unique",
            "active-owner", "read-committed", "repeatable-read-rejected", "serializable-rejected",
            .. new[] { "native", "bound" }.SelectMany(binding => new[] { "commit", "dispose" }.SelectMany(completion =>
                new[] { "completed-owner", "successor-commit", "successor-rollback", "completion-callback" }.Select(check => binding + "/" + completion + "/" + check))), "caller-owns-completion"],
        ["PG02-05"] = ["preview-no-lock", "base-factor-one", "minimum-factor", "maximum-factor", "exact-conversion", "inexact-six-decimals", "overflow", "current-field-validation",
            "absent-conversion", "read-committed", "repeatable-read-rejected", "serializable-rejected", "stale-uow",
            .. new[] { "base-before-conversion", "conversion-before-base", "capture-before-factor-edit", "factor-edit-before-capture", "capture-before-delete", "delete-before-capture" }
                .SelectMany(race => new[] { race + "/commit", race + "/rollback" }), "server-blocking-observed"],
        ["PG02-06"] = [.. SchemaStageChecks, .. ActiveHistoryChecks],
        ["PG02-07"] = [.. ScopePersistenceChecks, .. ScopeHttpChecks],
        ["PG02-08"] = ["native-save", "create-requires-all-grant", "grant-patch-merge", "grant-user-cascade", "warehouse-delete-restrict", "sorted-distinct-targets", "mixed-target-denied-unchanged",
            "inactive-account", "invalid-targets", "read-committed", "repeatable-read-rejected", "serializable-rejected", "stale-uow",
            .. new[] { "grant-revocation", "account-deactivation", "warehouse-deletion" }.SelectMany(race => new[] { race + "/write-first-commit", race + "/write-first-rollback", race + "/revocation-first" }),
            "server-blocking-observed", "denied-rollback-cleanup"],
        ["PG02-09"] = [.. NameCases.Select(pair => "key/" + pair.Id), "runtime-trim-vector",
            .. NamedTables.SelectMany(table => new[] { "create-duplicate", "update-duplicate", "self-update", "display-spelling", "direct-insert", "direct-update" }.Select(check => table + "/" + check)),
            "concurrent-equivalent-inserts", "concurrent-equivalent-updates", "race-native-humanized-error", "equality-filter", "criteria-eq", "criteria-ne", "criteria-in", "criteria-not-in",
            "nested-criteria", "null-and-empty-array", "unreadable-field-rejected", "explicit-transform-native", "equals-quick-search", "literal-bound-values", "warehouse-scope-composition",
            "native-contains", "native-startswith", "native-like", "literal-wildcards-and-escape", "lookup-distinct-ids", "lookup-correct-spelling", "retrieve-by-id", "ordered-pagination"],
        ["PG02-10"] = ["permission-allowlist", "page-allowlist", "controller-identity", "action-method-allowlist", "form-columns-allowlist", "lookup-allowlist", "dynamic-json", "dynamic-script",
            "no-prefix-admission", "restricted-admin-envelope", "ordinary-warehouse-view-envelope", "capability-identity", "bounded-landing", "future-before-db-denied",
            "query-absent", "query-false", "query-true", "query-case-insensitive", "query-empty-rejected", "query-malformed-rejected", "query-duplicate-rejected",
            "body-form-route-cannot-override", "account-precedence", "native-cookie-antiforgery"],
        ["PG02-11"] = ["vi-product-decimal", "en-product-decimal", "vi-factor-decimal", "en-factor-decimal", "vi-tax-decimal", "en-tax-decimal", "lookup-accent-distinct-selection",
            "lookup-preserved-spelling", "scope-bootstrap", "scope-existing-cookie-revalidation", "scope-navigation", "workbook-independent-rows", "workbook-exact-decimals",
            "workbook-warehouse-scope", "workbook-name-spelling", "zero-page-errors", "console-error-accounting"],
        ["PG02-14"] = ["artifact-source-profile", "exact-toolchain-locks", "fixture-input-hashes", "baseline-source-artifact", "closed-required-ledger", "checked-vector",
            "focused-ineligible", "all-owned-databases", "all-owned-processes", "scratch-ownership", "original-primary-error", "bounded-process-drain"]
    };

    public static Dictionary<string, string[]> HostedRequired => new(StringComparer.Ordinal)
    {
        ["PG02-12"] = ["actual-hosted-candidate-source", "verified-hosted-baseline-source", "complete-full-fixture", "required-hosted-browser", "hosted-upgrade", "retained-raw-receipts"],
        ["PG02-13"] = ["sqlserver-windows-runtime", "sqlserver-linux-runtime", "affected-catalog-number-uom-scope", "affected-native-http-browser",
            "sqlserver-company-currency-history-freeze", "sqlserver-product-history-freeze", "historical-28-versions", "legacy-four-version-baseline", "unchanged-historical-migration-bytes"],
        ["PG02-14"] = ["source-map", "complete-impact-deltas", "independent-review", "hosted-job-reconciliation", "artifact-and-log-hash-reconciliation", "owned-resource-retirement", "separate-owner-acceptance", "separate-production-status"]
    };
    // Actual SQL Server business history, independent of PG02's valid no-history admission
    // and of migration versions/source bytes. Task9 must join real native receipts for both.
    public sealed record ExternalHistoryObligation(string Owner, string NativeContract, string EntryPoints, string[] RequiredEvidence);
    public static IReadOnlyDictionary<string, ExternalHistoryObligation> HostedHistoryEvidence =>
        new ReadOnlyDictionary<string, ExternalHistoryObligation>(new Dictionary<string, ExternalHistoryObligation>(StringComparer.Ordinal)
        {
            ["sqlserver-company-currency-history-freeze"] = new("Task9", "tests/inventory-core/Contracts/HistoricalInventoryContracts.cs",
                "Run/VerifyCurrencyHistory; CompanySettingsSaveHandler.UpdateAsync; QuantityPosting.Post",
                ["Actual source/artifact-bound SQL Server receipt, distinct master/poster SQL sessions and durable operation/ledger/balance observations",
                 "Master-first and posting-first blocking (1222), commit/rollback/retry, first-post rollback leaves no durable writes and permits a later currency edit",
                 "InventoryCurrencyLocked after first durable posting and after depletion to zero; operation currency and retained ledger agree with company currency",
                 "Direct currency UPDATE rejects with 547; unchanged currency/display precision saves preserve operation currencies and valued history",
                 "Native VerifyCurrencyHistory timezone checks remain included: InventoryTimeZoneLocked and direct SQL 51051 after durable history"]),
            ["sqlserver-product-history-freeze"] = new("Task9", "tests/inventory-core/Contracts/HistoricalInventoryContracts.cs",
                "Run/VerifyProductHistory for Physical and BaseUnitMeasureId; ProductSaveHandler.UpdateAsync; QuantityPosting.Post",
                ["Actual source/artifact-bound SQL Server receipt, both product attributes, distinct master/poster SQL sessions and durable ledger/balance observations",
                 "Master-first and posting-first blocking (1222), commit/rollback/retry, stale posting rejects with ProductNotPhysical or InventoryBaseUnitMismatch without durable effects",
                 "First-post rollback permits a later master edit; committed history and zero balance reject with InventoryPhysicalLocked or InventoryBaseUnitLocked",
                 "Direct historical attribute UPDATE rejects with 547; ledger retains original base unit/physical eligibility after depletion",
                 "Unchanged historical fields and unrelated Name edits save while preserving the historical master attributes"])
        });
    private static Dictionary<string, string[]> Full()
    {
        var full = CumulativeFoundation();
        foreach (var pair in AddedRequired()) full.Add(pair.Key, pair.Value);
        foreach (var group in new[] { "C", "L", "S", "N" })
        {
            var parent = CatalogHttpContract.Parent(group);
            full[parent.Case] = [.. full[parent.Case], parent.Id];
        }
        return full;
    }
    public static Dictionary<string, string[]> Required(PostgresCheckSet set)
    {
        if (!Enum.IsDefined(set)) throw new ArgumentOutOfRangeException(nameof(set));
        var full = Full();
        if (set == PostgresCheckSet.Full) return full;
        string[] cases = set switch
        {
            PostgresCheckSet.Schema => ["PG02-01", "PG02-02"],
            PostgresCheckSet.Names => ["PG02-09"],
            PostgresCheckSet.Catalog => ["PG02-03", "PG02-04"],
            PostgresCheckSet.Uom => ["PG02-05"],
            PostgresCheckSet.Scope => ["PG02-08"],
            PostgresCheckSet.Http => ["PG02-10"],
            PostgresCheckSet.Browser => ["PG02-11"],
            _ => throw new ArgumentOutOfRangeException(nameof(set))
        };
        var selected = cases.ToDictionary(@case => @case,
            @case => full[@case].Where(id => !id.StartsWith("http-", StringComparison.Ordinal)).ToArray(), StringComparer.Ordinal);
        // Explicit diagnostic ownership: schema does not wait for active history handlers,
        // and scope persistence does not claim the later native HTTP/cookie cases.
        if (set == PostgresCheckSet.Schema)
        {
            selected.Add("PG01-01", [.. full["PG01-01"]]);
            selected.Add("PG01-02", [.. full["PG01-02"]]);
            selected.Add("PG01-03", [.. full["PG01-03"]]);
            selected.Add("PG01-04", [.. full["PG01-04"]]);
            selected.Add("PG01-05", ["repeat-migrate", "repeat-preservation", "startup-preservation", "restart-preservation"]);
            selected.Add("PG01-08", ["inherited-timestamp"]);
            selected.Add("PG02-06", SchemaStageChecks);
        }
        if (set == PostgresCheckSet.Uom) selected.Add("PG02-06", ActiveHistoryChecks);
        if (set == PostgresCheckSet.Scope) selected.Add("PG02-07", ScopePersistenceChecks);
        if (set == PostgresCheckSet.Http)
        {
            selected.Add("PG01-05", ["restart-login-read"]);
            selected.Add("PG01-06", [.. full["PG01-06"]]);
            selected.Add("PG01-07", [.. full["PG01-07"]]);
            selected.Add("PG02-07", ScopeHttpChecks);
            foreach (var group in new[] { "C", "L", "S", "N" })
            {
                var parent = CatalogHttpContract.Parent(group);
                selected.Add(parent.Case, [parent.Id]);
            }
        }
        selected.Add("PG02-14", [.. FocusedHarnessChecks, .. (set == PostgresCheckSet.Schema ? new[] { "baseline-source-artifact" } : [])]);
        return selected;
    }
    public static string[] DatabasePurposes(PostgresCheckSet set) => set switch
    {
        PostgresCheckSet.Full => ["fresh", "upgrade", "scope", "names", "uom", "catalog", "http", "browser"],
        PostgresCheckSet.Schema => ["fresh", "upgrade"],
        PostgresCheckSet.Scope or PostgresCheckSet.Names or PostgresCheckSet.Uom or PostgresCheckSet.Catalog or
            PostgresCheckSet.Http or PostgresCheckSet.Browser => ["fresh"],
        _ => throw new ArgumentOutOfRangeException(nameof(set))
    };
    public static bool NeedsBaseline(PostgresStage stage, PostgresCheckSet set) => stage == PostgresStage.PG02 && set is PostgresCheckSet.Full or PostgresCheckSet.Schema;
}
