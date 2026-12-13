namespace PostgresFixture;

// Independent source-reviewed oracle. See README.md for the pinned source trace.
// Never obtain expected migrations, columns or required cases from the tested database/assembly.
internal static class FoundationContract
{
    public static readonly long[] Versions = [20141103140000, 20141111113000, 20160515072600, 20161029130000, 20261105120000];
    public static readonly string[] MigrationTypes = [
        "MyWHMS.Migrations.DefaultDB.DefaultDB_20141103_1400_Initial",
        "MyWHMS.Migrations.DefaultDB.DefaultDB_20141111_1130_Permissions",
        "MyWHMS.Migrations.DefaultDB.DefaultDB_20160515_0726_UserPreferences",
        "MyWHMS.Migrations.DefaultDB.DefaultDB_20161029_1300_ExceptionLog",
        "MyWHMS.Migrations.DefaultDB.DefaultDB_20261105_1200_NormalizedUsernameAndEmail"];
    public static readonly long[] SqlVersions = [
        20141103140000, 20141111113000, 20160515072600, 20161029130000, 20261105120000,
        20261207010000, 20261207020000, 20261207030000, 20261207040000, 20261207050000, 20261207060000,
        20261207070000, 20261207080000, 20261207090000, 20261207100000, 20261207110000, 20261207120000,
        20261207130000, 20261207140000, 20261207150000, 20261207160000, 20261207170000, 20261207180000,
        20261207190000, 20261207200000, 20261207210000, 20261207220000, 20261207230000];

    public record Column(string Name, string Type, bool Nullable = false, string Identity = "", string? Default = null);
    // New observation fields retain PG01's original defaults and expected values.
    public record Index(string Name, bool Unique, string Columns, string? Expression = null, string? Collation = null, bool NullsNotDistinct = false);
    public record ForeignKey(string Name, string Column, string Target, string TargetColumn,
        string UpdateAction = "a", string DeleteAction = "a", bool Deferrable = false, bool InitiallyDeferred = false, bool Validated = true);
    public record Check(string Name, string Predicate, bool Validated = true, bool Deferrable = false, bool InitiallyDeferred = false);
    public record Function(string Name, string Arguments, string Result, string Language, string Volatility, bool Strict,
        string Parallel, bool SecurityDefiner, string Body);
    public record Table(string Name, string? PrimaryKey, Column[] Columns, Index[] Indexes, ForeignKey[] ForeignKeys, Check[]? Checks = null);
    static Column C(string name, string type, bool nullable = false, string? value = null) => new(name, type, nullable, "", value);
    static Column I(string name, string type = "integer") => new(name, type, false, "a");
    static Index X(string name, bool unique, string columns) => new(name, unique, columns);
    static ForeignKey F(string name, string column, string target, string targetColumn) => new(name, column, target, targetColumn);
    public static readonly Table[] Tables = [
        new("VersionInfo", null,
            [C("Version", "bigint"), C("AppliedOn", "timestamp without time zone", true), C("Description", "character varying(1024)", true)],
            [X("UC_Version", true, "Version ASC")], []),
        new("Users", "UserId", [I("UserId"), C("Username", "character varying(100)"), C("DisplayName", "character varying(100)"),
            C("Email", "character varying(100)", true), C("Source", "character varying(4)"), C("PasswordHash", "character varying(86)"),
            C("PasswordSalt", "character varying(10)"), C("LastDirectoryUpdate", "timestamp without time zone", true),
            C("UserImage", "character varying(100)", true), C("InsertDate", "timestamp without time zone"), C("InsertUserId", "integer"),
            C("UpdateDate", "timestamp without time zone", true), C("UpdateUserId", "integer", true), C("IsActive", "smallint", value: "1"),
            C("NormalizedUsername", "character varying(100)"), C("NormalizedEmail", "character varying(100)", true)],
            [X("IX_Users_Username", true, "Username ASC"), X("IX_Users_NormalizedUsername", true, "NormalizedUsername ASC"),
                X("IX_Users_NormalizedEmail", false, "NormalizedEmail ASC")], []),
        new("Languages", "Id", [I("Id"), C("LanguageId", "character varying(10)"), C("LanguageName", "character varying(50)")],
            [X("IX_Languages_LanguageId", true, "LanguageId ASC")], []),
        new("Roles", "RoleId", [I("RoleId"), C("RoleName", "character varying(100)")], [], []),
        new("UserPermissions", "UserPermissionId", [I("UserPermissionId", "bigint"), C("UserId", "integer"),
            C("PermissionKey", "character varying(100)"), C("Granted", "boolean", value: "true")],
            [X("UQ_UserPerm_UserId_PermKey", true, "UserId ASC,PermissionKey ASC")],
            [F("FK_UserPermissions_UserId", "UserId", "Users", "UserId")]),
        new("RolePermissions", "RolePermissionId", [I("RolePermissionId", "bigint"), C("RoleId", "integer"), C("PermissionKey", "character varying(100)")],
            [X("UQ_RolePerm_RoleId_PermKey", true, "RoleId ASC,PermissionKey ASC")],
            [F("FK_RolePermissions_RoleId", "RoleId", "Roles", "RoleId")]),
        new("UserRoles", "UserRoleId", [I("UserRoleId", "bigint"), C("UserId", "integer"), C("RoleId", "integer")],
            [X("UQ_UserRoles_UserId_RoleId", true, "UserId ASC,RoleId ASC"), X("IX_UserRoles_RoleId_UserId", false, "RoleId ASC,UserId ASC")],
            [F("FK_UserRoles_UserId", "UserId", "Users", "UserId"), F("FK_UserRoles_RoleId", "RoleId", "Roles", "RoleId")]),
        new("UserPreferences", "UserPreferenceId", [I("UserPreferenceId"), C("UserId", "integer"), C("PreferenceType", "character varying(50)"),
            C("Name", "character varying(150)"), C("Value", "text", true)],
            [X("IX_UserPref_UID_PrefType_Name", true, "UserId ASC,PreferenceType ASC,Name ASC")], []),
        new("Exceptions", "Id", [I("Id", "bigint"), C("GUID", "uuid"), C("ApplicationName", "character varying(50)"),
            C("MachineName", "character varying(50)"), C("CreationDate", "timestamp without time zone"), C("Type", "character varying(100)"),
            C("IsProtected", "boolean", value: "true"), C("Host", "character varying(100)", true), C("Url", "character varying(500)", true),
            C("HTTPMethod", "character varying(10)", true), C("IPAddress", "character varying(40)", true), C("Source", "character varying(100)", true),
            C("Message", "character varying(1000)", true), C("Detail", "text", true), C("StatusCode", "integer", true), C("SQL", "text", true),
            C("DeletionDate", "timestamp without time zone", true), C("FullJson", "text", true), C("ErrorHash", "integer", true), C("DuplicateCount", "integer", value: "1")],
            [X("IX_Exceptions_GUID_App_Del_Cre", false, "GUID ASC,ApplicationName ASC,DeletionDate ASC,CreationDate DESC"),
                X("IX_Exceptions_Hash_App_Cre_Del", false, "ErrorHash ASC,ApplicationName ASC,CreationDate DESC,DeletionDate ASC"),
                X("IX_Exceptions_App_Del_Cre", false, "ApplicationName ASC,DeletionDate ASC,CreationDate DESC")], [])];

    public static readonly string[] Languages = ["de|German", "en|English", "es|Spanish", "fa|Farsi", "it|Italian", "pt|Portuguese",
        "pt-BR|Portuguese (Brazil)", "ru|Russian", "tr|Turkish", "vi-VN|Vietnamese (Vietnam)", "zh-CN|Chinese (Simplified)"];
    public static readonly string[] DataScripts = ["RemoteData.UserData", "RemoteData.Administration.PermissionKeys",
        "RemoteData.Administration.ImplicitPermissions", "Lookup.Administration.Language", "Lookup.Administration.Role",
        "Lookup.Administration.User", "Form.Membership.Login", "Form.Administration.User", "Form.Administration.Role",
        "Form.Administration.Language", "Columns.Administration.User", "Columns.Administration.Role", "Columns.Administration.Language", "RegisteredScripts"];
    public static readonly string[] ScriptOnly = ["ColumnAndFormBundle", "Bundle.Base", "CssBundle.Base", "CssBundle.Base.rtl",
        "Bundle.LayoutScriptFiles", "CssBundle.LayoutCssFiles", "LocalText.Site.en-US.Public"];
    public static readonly string[] WarehouseQueries = ["", "?refreshWarehouseScope=false", "?refreshWarehouseScope=FALSE",
        "?refreshWarehouseScope=true", "?refreshWarehouseScope=false&refreshWarehouseScope=false", "?refreshWarehouseScope=", "?refreshWarehouseScope=invalid"];
    public static readonly (string Method, string Path)[] DeniedRoutes = [
        ("POST", "/Services/MasterData/UnitMeasure/List"), ("POST", "/Services/MasterData/Product/Create"),
        ("POST", "/Services/WarehouseSecurity/UserWarehouseGrant/Update"), ("POST", "/Services/Purchasing/PurchaseOrder/List"),
        ("GET", "/MasterData/Product"), ("GET", "/Reports/Warehouse/Print"),
        ("GET", "/Services/Mobile/V1/Bootstrap"), ("GET", "/DynamicData/Lookup.MasterData.UnitMeasure"),
        ("GET", "/DynJS.axd/Lookup.MasterData.UnitMeasure.js")];

    public static readonly Dictionary<string, string[]> Required = new()
    {
        ["PG01-01"] = ["registration", "provider-rejections", "settings-rejections", "real-provider", "driver-server"],
        ["PG01-02"] = ["postgres-selection", "sqlserver-selection", "selection-rejection"],
        ["PG01-03"] = ["schema-search-path", "schema-location", "user-metadata"],
        ["PG01-04"] = ["migrate-fresh", "versions", .. Tables.SelectMany(t => new[] { "columns/" + t.Name, "keys/" + t.Name }),
            "generated-identities", "seed", "identity-allocation", "unique-constraints", "foreign-keys", "expression-index-rejected"],
        ["PG01-05"] = ["repeat-migrate", "repeat-preservation", "startup-preservation", "restart-preservation", "restart-login-read"],
        ["PG01-06"] = ["login-page-dependencies", "anonymous-denied", "bad-login", "admin-login", "session-csrf", "authenticated-read",
            "csrf-missing", "csrf-invalid", "account-mismatch", "passive-session", "logout", "ordinary-login-read"],
        ["PG01-07"] = ["declared-action-policy", "dynamic-policy", "query-binding", "before-db-gate", "native-permission-policy",
            "admin-envelope", "ordinary-envelope", "forbidden-routes", "warehouse-parameters", "alternate-inputs", "account-precedence",
            "dynamic-transports", "admin-shell", "user-permission-mutation", "role-permission-set",
            .. new[] { "user", "role" }.SelectMany(kind => new[] { "addition", "replacement", "empty-no-op", "case-no-op", "rollback", "rejections" }.Select(scenario => "permission-concurrency/" + kind + "/" + scenario)),
            .. new[] { "user", "role" }.SelectMany(kind => new[] { "native", "bound" }.SelectMany(binding => new[] { "commit", "dispose" }.SelectMany(completion =>
                new[] { "empty/rejected", "empty/successor-commit", "replacement/rejected", "replacement/successor-rollback" }
                    .Select(check => "permission-lifecycle/" + kind + "/" + binding + "/" + completion + "/" + check)))),
            .. new[] { "user", "role" }.SelectMany(kind => new[] { "unbound/empty", "unbound/replacement", "endpoint/commit", "endpoint/commit-callback", "endpoint/rollback", "endpoint/rollback-callback" }
                .Select(check => "permission-lifecycle/" + kind + "/" + check))],
        ["PG01-08"] = ["probe-schema", "numeric", "date-time", "bigint-uuid-boolean", "timezone", "numeric-overflow", "inherited-timestamp"],
        ["PG01-09"] = ["cleanup-guard", "command-failure", "deliberate-failure", "receipt-completeness", "cleanup-main", "processes-stopped", "primary-process-cleanup", "stalled-drain-bound"]
    };
    public static readonly Dictionary<string, string[]> ReviewFixesRequired = new()
    {
        ["PG01-03"] = ["schema-search-path", "schema-location"],
        ["PG01-04"] = ["migrate-fresh", "versions", .. Tables.SelectMany(t => new[] { "columns/" + t.Name, "keys/" + t.Name }), "generated-identities", "expression-index-rejected"],
        ["PG01-05"] = ["repeat-migrate", "repeat-preservation"],
        ["PG01-09"] = ["command-failure", "primary-process-cleanup", "stalled-drain-bound", "cleanup-main", "processes-stopped"]
    };
}
