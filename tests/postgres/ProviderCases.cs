using System.Data;
using System.Data.Common;
using System.Reflection;
using System.Security.Claims;
using System.Text.Json;
using FluentMigrator.Runner;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using MyWHMS.Administration;
using MyWHMS.AppServices;
using Npgsql;
using Serenity;
using Serenity.Abstractions;
using Serenity.Data;
using Serenity.Extensions;
using Serenity.Web;

namespace PostgresFixture;

internal static class ProviderCases
{
    internal sealed class Connections : ISqlConnections
    {
        public IConnectionString Connection { get; set; } = new ConnectionStringInfo("Default", "fixture-only", "Npgsql", PostgresDialect.Instance);
        public int Calls { get; private set; }
        public IConnectionString? TryGetConnectionString(string key) => Connection;
        public IEnumerable<IConnectionString> ListConnectionStrings() => [Connection];
        public IDbConnection New(string connectionString, string providerName, ISqlDialect dialect) { Calls++; throw new InvalidOperationException("Forbidden feature connection."); }
        public IDbConnection NewByKey(string key) { Calls++; throw new InvalidOperationException("Forbidden feature connection."); }
    }
    private sealed class UnknownDialect : SqlServer2012Dialect { public override string ServerType => "Unknown"; }

    public static async Task BeforeDatabase(IServiceProvider sp, Receipt receipt, CancellationToken token, bool includeCapabilities = true)
    {
        RowFieldsProvider.SetDefaultFrom(sp);
        var fake = new Connections();
        var migrations = new DataMigrations(sp.GetRequiredService<ITypeSource>(), fake,
            sp.GetRequiredService<IWebHostEnvironment>(), sp.GetRequiredService<IOptions<UserEntityOptions>>());
        List<object> retained = [];
        bool registrations = true;
        foreach (var (provider, dialect, runner) in new (string, ISqlDialect, string)[] {
            ("System.Data.SqlClient", SqlServer2000Dialect.Instance, "SqlServer"), ("System.Data.SqlClient", SqlServer2005Dialect.Instance, "SqlServer"),
            ("Microsoft.Data.SqlClient", SqlServer2008Dialect.Instance, "SqlServer"), ("Microsoft.Data.SqlClient", SqlServer2012Dialect.Instance, "SqlServer"),
            ("Npgsql", PostgresDialect.Instance, "Postgres"), ("System.Data.SQLite", SqliteDialect.Instance, "SQLite"), ("Microsoft.Data.Sqlite", SqliteDialect.Instance, "SQLite") })
        {
            fake.Connection = new ConnectionStringInfo("Default", "fixture-only", provider, dialect);
            var services = migrations.AddMigratorServices(new ServiceCollection(), "Default", fake.Connection);
            var passed = services.Any(x => !x.IsKeyedService && x.ImplementationType?.Assembly.GetName().Name == "FluentMigrator.Runner." + runner);
            registrations &= passed;
            retained.Add(new { provider, dialect = dialect.GetType().Name, runner, passed });
        }
        receipt.Check("PG01-01", "registration", registrations && fake.Calls == 0, "7 retained registration pairs; zero database/factory calls", new { retained, fake.Calls });
        List<object> rejected = []; bool allRejected = true;
        foreach (var (provider, dialect) in new (string, ISqlDialect)[] {
            ("FirebirdSql.Data.FirebirdClient", FirebirdDialect.Instance), ("MySqlConnector", MySqlDialect.Instance),
            ("Oracle.ManagedDataAccess.Client", OracleDialect.Instance), ("Microsoft.Data.SqlClient", new UnknownDialect()),
            ("Unknown.Provider", PostgresDialect.Instance), ("Npgsql", SqlServer2012Dialect.Instance), ("Microsoft.Data.SqlClient", PostgresDialect.Instance) })
        {
            fake.Connection = new ConnectionStringInfo("Default", "fixture-only", provider, dialect);
            var services = new ServiceCollection();
            var initialization = Reject(() => migrations.Initialize());
            var registration = Reject(() => migrations.AddMigratorServices(services, "Default", fake.Connection));
            allRejected &= initialization != null && registration != null && services.Count == 0;
            rejected.Add(new { provider, dialect = dialect.ServerType, initialization, registration, registeredServices = services.Count });
        }
        receipt.Check("PG01-01", "provider-rejections", allRejected && fake.Calls == 0, "Each mismatch rejected before factory/database/registration", new { rejected, fake.Calls });
        List<object> badSettings = []; bool settingsRejected = true;
        foreach (var tail in new[] { "", ";Search Path=public", ";Search Path=dbo,public", ";Search Path=dbo;Options=-c search_path=public" })
        {
            fake.Connection = new ConnectionStringInfo("Default", "Host=127.0.0.1;Database=fixture_only" + tail, "Npgsql", PostgresDialect.Instance);
            var result = Reject(() => migrations.Initialize(), "PostgreSQL requires Search Path=dbo");
            settingsRejected &= result != null; badSettings.Add(new { tail, error = result });
        }
        receipt.Check("PG01-01", "settings-rejections", settingsRejected && fake.Calls == 0, "Invalid search paths rejected before database/factory calls", new { badSettings, fake.Calls });
        foreach (var (provider, dialect, @case, id, expected) in new (string, ISqlDialect, string, string, long[])[] {
            ("Npgsql", PostgresDialect.Instance, "PG01-02", "postgres-selection", receipt.Stage == PostgresStage.PG01 ? FoundationContract.Versions : CatalogContract.Versions),
            ("Microsoft.Data.SqlClient", SqlServer2012Dialect.Instance, "PG01-02", "sqlserver-selection", FoundationContract.SqlVersions) })
        {
            fake.Connection = new ConnectionStringInfo("Default", "fixture-only", provider, dialect);
            using var services = migrations.AddMigratorServices(new ServiceCollection(), "Default", fake.Connection).BuildServiceProvider();
            var selected = services.GetRequiredService<IMigrationInformationLoader>().LoadMigrations();
            var types = selected.Values.Select(x => x.Migration.GetType().FullName!).ToArray();
            var expectedTypes = receipt.Stage == PostgresStage.PG01 ? FoundationContract.MigrationTypes : CatalogContract.MigrationTypes;
            receipt.Check(@case, id, selected.Keys.SequenceEqual(expected) && fake.Calls == 0 &&
                (provider != "Npgsql" || types.SequenceEqual(expectedTypes)),
                new { ids = expected, types = provider == "Npgsql" ? expectedTypes : null },
                new { ids = selected.Keys, types, databaseCalls = fake.Calls });
        }
        fake.Connection = new ConnectionStringInfo("Default", "fixture-only", "Npgsql", SqlServer2012Dialect.Instance);
        var mismatchServices = new ServiceCollection();
        var mismatch = Reject(() => migrations.AddMigratorServices(mismatchServices, "Default", fake.Connection));
        receipt.Check("PG01-02", "selection-rejection", mismatch != null && mismatchServices.Count == 0 && fake.Calls == 0,
            "Provider/stream mismatch rejected before selection/execution", new { error = mismatch, services = mismatchServices.Count, fake.Calls });
        if (includeCapabilities) await CapabilityProbes(sp, receipt, token);
    }
    private static Receipt.Failure? Reject(Action action, string message = "Unsupported migration provider or dialect")
    {
        try { action(); }
        catch (NotSupportedException ex) when (ex.Message.StartsWith(message, StringComparison.Ordinal) && !ex.Message.Contains("fixture-only", StringComparison.Ordinal))
        { return Receipt.Failure.From(ex); }
        return null;
    }
    public static async Task RealConnection(IServiceProvider sp, Receipt receipt, CancellationToken token)
    {
        var factory = DbProviderFactories.GetFactory("Npgsql");
        using var connection = sp.GetRequiredService<ISqlConnections>().NewByKey("Default");
        connection.Open();
        using var command = connection.CreateCommand();
        command.CommandText = "SELECT current_schema(),current_setting('server_version_num'),count(*) FROM \"Users\" GROUP BY current_schema(),current_setting('server_version_num')";
        using var reader = command.ExecuteReader(); reader.Read();
        receipt.Check("PG01-01", "real-provider", factory.GetType() == typeof(NpgsqlFactory) && connection.GetDialect().ServerType == "Postgres" &&
            reader.GetString(0) == "dbo" && reader.GetInt64(2) == 1, "Registered Npgsql factory + Serenity Postgres connection opens Users in dbo", new { factory = factory.GetType().FullName, dialect = connection.GetDialect().ServerType, schema = reader.GetString(0), count = reader.GetInt64(2) });
        var version = typeof(NpgsqlConnection).Assembly.GetName().Version!.ToString();
        var aspNetCore = Path.GetFileName(Path.GetDirectoryName(typeof(HttpContext).Assembly.Location));
        var driverInfo = typeof(NpgsqlConnection).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
        using var deps = JsonDocument.Parse(File.ReadAllText("MyWHMS.Web.deps.json"));
        var depsPinned = deps.RootElement.GetProperty("libraries").TryGetProperty("Npgsql/10.0.3", out _);
        receipt.Check("PG01-01", "driver-server", version == "10.0.3.0" && depsPinned && reader.GetString(1) == "180007" && Environment.Version.ToString() == "10.0.16" && aspNetCore == "10.0.16",
            new { driver = "10.0.3.0", serverVersionNumber = "180007", runtime = "10.0.16" },
            new { driver = version, driverInfo, driverSha256 = Receipt.Hash("Npgsql.dll"), depsPinned, serverVersionNumber = reader.GetString(1), runtime = Environment.Version.ToString(), aspNetCore });
        var options = sp.GetRequiredService<IOptions<UserEntityOptions>>().Value;
        receipt.Check("PG01-03", "user-metadata", options.TableName == "Users" && options.IdColumnName == "UserId" && UserRow.Fields.TableName == "Users",
            new { tableName = "Users", id = "UserId", runtimeResolution = "dbo" }, new { options.TableName, options.IdColumnName, rowTable = UserRow.Fields.TableName, runtimeResolution = reader.GetString(0) });
        await Task.CompletedTask;
    }
    internal static async Task CapabilityProbes(IServiceProvider sp, Receipt receipt, CancellationToken token)
    {
        var fake = new Connections();
        var pg = new DatabaseCapabilities(fake);
        var sql = new DatabaseCapabilities(new Connections { Connection = new ConnectionStringInfo("Default", "fixture-only", "Microsoft.Data.SqlClient", SqlServer2012Dialect.Instance) });
        var actions = sp.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
        var allowed = new HashSet<string>(StringComparer.Ordinal);
        void Add(Type controller, string method, params string[] names) { foreach (var name in names) allowed.Add(controller.FullName + "/" + name + "/" + method); }
        foreach (var page in new[] { typeof(MyWHMS.Common.Pages.DashboardPage), typeof(MyWHMS.Administration.Pages.UserPage), typeof(MyWHMS.Administration.Pages.RolePage), typeof(MyWHMS.Administration.Pages.LanguagePage) }) Add(page, "GET", "Index");
        Add(typeof(MyWHMS.Membership.Pages.AccountPage), "GET", "Login", "AccessDenied", "Signout", "KeepAlive", "SessionStatus");
        Add(typeof(MyWHMS.Membership.Pages.AccountPage), "POST", "Login", "Signout", "KeepAlive");
        foreach (var endpoint in new[] { typeof(MyWHMS.Administration.Endpoints.UserEndpoint), typeof(MyWHMS.Administration.Endpoints.RoleEndpoint), typeof(MyWHMS.Administration.Endpoints.LanguageEndpoint) }) Add(endpoint, "POST", "Create", "Update", "Delete", "Retrieve", "List");
        foreach (var endpoint in new[] { typeof(MyWHMS.Administration.Endpoints.UserPermissionEndpoint), typeof(MyWHMS.Administration.Endpoints.RolePermissionEndpoint), typeof(MyWHMS.Administration.Endpoints.UserRoleEndpoint) }) Add(endpoint, "POST", "List", "Update");
        Add(typeof(MyWHMS.Administration.Endpoints.UserPermissionEndpoint), "POST", "ListRolePermissions", "ListPermissionKeys");
        Add(typeof(Serenity.Extensions.Endpoints.UserPreferenceEndpoint), "POST", "Retrieve", "Update");
        if (receipt.Stage == PostgresStage.PG02) allowed.UnionWith(CatalogContract.ActionAdditions);
        var observed = new HashSet<string>(); var policyMatches = true; var sqlPreserved = true;
        foreach (var action in actions)
            foreach (var method in new[] { "GET", "POST", "PUT", "DELETE" })
            {
                var key = action.ControllerTypeInfo.FullName + "/" + action.ActionName + "/" + method;
                var actual = pg.IsActionAvailable(action, method);
                if (actual) observed.Add(key);
                policyMatches &= actual == allowed.Contains(key);
                sqlPreserved &= sql.IsActionAvailable(action, method);
            }
        receipt.Check("PG01-07", "declared-action-policy", policyMatches && observed.SetEquals(allowed) && sqlPreserved &&
            !pg.IsActionAvailable(typeof(MyWHMS.Membership.Pages.AccountPage), "FutureAction", "GET"), allowed.Order().ToArray(), new { allowed = observed.Order().ToArray(), sqlPreserved });
        var dataScripts = receipt.Stage == PostgresStage.PG01 ? FoundationContract.DataScripts : CatalogContract.DataScripts;
        var dynamicChecks = dataScripts.Select(name => new { name, json = pg.IsDynamicScriptAvailable(name, true), script = pg.IsDynamicScriptAvailable(name), expectedJson = true })
            .Concat(FoundationContract.ScriptOnly.Select(name => new { name, json = pg.IsDynamicScriptAvailable(name, true), script = pg.IsDynamicScriptAvailable(name), expectedJson = false })).ToArray();
        receipt.Check("PG01-07", "dynamic-policy", dynamicChecks.All(x => x.script && x.json == x.expectedJson) &&
            pg.IsDynamicScriptAvailable("Lookup.MasterData.UnitMeasure") == (receipt.Stage == PostgresStage.PG02) && !pg.IsDynamicScriptAvailable("Form.Membership.SignUp") &&
            !pg.IsDynamicScriptAvailable("LocalText.Site.en-US.Private"), new { data = dataScripts, scriptOnly = FoundationContract.ScriptOnly }, dynamicChecks);
        var session = actions.Single(x => x.ActionName == "SessionStatus");
        var bools = session.MethodInfo.GetParameters().Where(x => x.ParameterType == typeof(bool)).ToArray();
        receipt.Check("PG01-07", "query-binding", bools.Select(x => x.Name).SequenceEqual(new[] { "refreshToken", "refreshAuthorization", "refreshWarehouseScope" }) &&
            bools.All(x => x.GetCustomAttribute<FromQueryAttribute>() != null && session.Parameters.Single(p => p.Name == x.Name).BindingInfo?.BindingSource?.Id == "Query"),
            "All three flags explicitly bind from query", bools.Select(x => new { x.Name, queryAttribute = x.GetCustomAttribute<FromQueryAttribute>() != null }));
        var localizer = sp.GetRequiredService<ITextLocalizer>();
        List<object> gates = []; bool gatesPass = true;
        var denied = (receipt.Stage == PostgresStage.PG01 ? FoundationContract.DeniedRoutes : CatalogContract.DeniedRoutes)
            .Concat(FoundationContract.ScriptOnly.Select(x => ("GET", "/DynamicData/" + x)))
            .Concat((receipt.Stage == PostgresStage.PG01 ? FoundationContract.WarehouseQueries[3..] : CatalogContract.InvalidWarehouseQueries).Select(x => ("GET", "/Account/SessionStatus" + x)));
        foreach (var (method, path) in denied)
        {
            using var scope = sp.CreateScope();
            var context = new DefaultHttpContext { RequestServices = scope.ServiceProvider, User = new ClaimsPrincipal(new ClaimsIdentity([
                new Claim(ClaimTypes.Name, "admin"), new Claim(ClaimTypes.NameIdentifier, "1")], "Fixture")) };
            context.Response.Body = new MemoryStream(); context.Request.Method = method;
            var pathOnly = path.Split('?')[0]; context.Request.Path = pathOnly;
            if (path.Contains('?')) context.Request.QueryString = new QueryString(path[path.IndexOf('?')..]);
            context.Request.Headers["X-MyWHMS-Account"] = "1";
            var action = actions.SingleOrDefault(x => string.Equals("/" + x.AttributeRouteInfo?.Template?.TrimStart('/'), pathOnly, StringComparison.OrdinalIgnoreCase));
            if (action != null) context.SetEndpoint(new Endpoint(_ => Task.CompletedTask, new EndpointMetadataCollection(action), "fixture"));
            else if (!path.StartsWith("/DynamicData/") && !path.StartsWith("/DynJS.axd/")) throw new InvalidOperationException("Independent denied route has no real action: " + path);
            var downstream = 0;
            await new DatabaseCapabilityMiddleware(_ => { downstream++; fake.NewByKey("Default"); return Task.CompletedTask; }).Invoke(context, pg, localizer);
            var body = System.Text.Encoding.UTF8.GetString(((MemoryStream)context.Response.Body).ToArray());
            var pass = context.Response.StatusCode == 503 && body.Contains("CapabilityUnavailable", StringComparison.Ordinal) && downstream == 0 && fake.Calls == 0;
            gatesPass &= pass; gates.Add(new { method, path, status = context.Response.StatusCode, downstream, featureConnectionAttempts = fake.Calls, pass });
        }
        receipt.Check("PG01-07", "before-db-gate", gatesPass, "Production middleware returns capability 503 with zero feature delegate/connection calls for every denied route", gates);
        token.ThrowIfCancellationRequested();
    }

    public static void NativePermissions(IServiceProvider sp, PostgresDatabase database, Receipt receipt)
    {
        var accessor = sp.GetRequiredService<IHttpContextAccessor>();
        var previous = accessor.HttpContext;
        List<object> checks = []; var passed = true;
        try
        {
            foreach (var (name, id, supported) in new[] { ("admin", database.AdminId, "Administration:Security"), ("pgordinary", database.OrdinaryId, "Administration:Translation") })
            {
                using var scope = sp.CreateScope();
                accessor.HttpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider, User = new ClaimsPrincipal(new ClaimsIdentity([
                    new Claim(ClaimTypes.Name, name), new Claim(ClaimTypes.NameIdentifier, id.ToString(System.Globalization.CultureInfo.InvariantCulture))], "Fixture")) };
                var permissions = scope.ServiceProvider.GetRequiredService<IPermissionService>();
                var allowed = permissions.HasPermission(supported);
                var business = permissions.HasPermission("Warehouse:View");
                var conjunction = permissions.HasPermission(supported + "&Warehouse:View");
                var expectedBusiness = receipt.Stage == PostgresStage.PG02;
                passed &= allowed && business == expectedBusiness && conjunction == expectedBusiness;
                checks.Add(new { name, supported, allowed, business, conjunction });
            }
            receipt.Check("PG01-07", "native-permission-policy", passed, receipt.Stage == PostgresStage.PG01
                ? "Native permission evaluation preserves supported grants and rejects business keys/conjunction for admin and ordinary user"
                : "Native permission evaluation preserves supported grants and Warehouse:View/conjunction for both accounts; warehouse scope remains independently required", checks);
        }
        finally { accessor.HttpContext = previous; }
    }
}
