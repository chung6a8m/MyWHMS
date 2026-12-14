using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using MyWHMS.AppServices;
using Serenity.Abstractions;
using static PostgresFixture.CatalogHttpContext;

namespace PostgresFixture;

internal static class CatalogHttpCapabilityCases
{
    public static async Task Run(IServiceProvider services, CatalogHttpContext f)
    {
        var capability = new DatabaseCapabilities(new ProviderCases.Connections());
        var registeredKeys = services.GetRequiredService<IPermissionKeyLister>().ListPermissionKeys(includeRoles: false).ToArray();
        var admittedKeys = registeredKeys.Where(capability.IsPermissionAvailable).Order(StringComparer.Ordinal).ToArray();
        f.Receipt.Check("PG02-10", "permission-allowlist", admittedKeys.SequenceEqual(CatalogContract.AdminPermissions.Order(StringComparer.Ordinal)) &&
            !capability.IsPermissionAvailable("Warehouse:Future") && !capability.IsPermissionAvailable("MasterData:Future"),
            CatalogContract.AdminPermissions, admittedKeys);
        var actions = services.GetRequiredService<IActionDescriptorCollectionProvider>().ActionDescriptors.Items.OfType<ControllerActionDescriptor>().ToArray();
        var expected = CatalogContract.ActionAdditions.ToHashSet(StringComparer.Ordinal);
        var expectedPages = expected.Where(x => x.EndsWith("/Index/GET", StringComparison.Ordinal)).Order(StringComparer.Ordinal).ToArray();
        var moduleControllers = expected.Select(x => x[..x.LastIndexOf('/', x.LastIndexOf('/') - 1)]).ToHashSet(StringComparer.Ordinal);
        var observed = actions.Where(x => moduleControllers.Contains(x.ControllerTypeInfo.FullName!)).SelectMany(action =>
            new[] { "GET", "POST", "PUT", "DELETE", "PATCH" }.Where(method => capability.IsActionAvailable(action, method))
                .Select(method => action.ControllerTypeInfo.FullName + "/" + action.ActionName + "/" + method)).Order(StringComparer.Ordinal).ToArray();
        f.Receipt.Check("PG02-10", "page-allowlist", observed.Where(x => x.EndsWith("/GET", StringComparison.Ordinal)).SequenceEqual(expectedPages), expectedPages, observed);
        f.Receipt.Check("PG02-10", "controller-identity", expected.All(key => actions.Any(action => key.StartsWith(action.ControllerTypeInfo.FullName + "/" + action.ActionName + "/", StringComparison.Ordinal))) &&
            !capability.IsActionAvailable(typeof(MyWHMS.Membership.Pages.AccountPage), "Summary", "POST") &&
            !capability.IsActionAvailable(typeof(MyWHMS.MasterData.Endpoints.WarehouseEndpoint), "FutureAction", "POST"),
            "Every literal controller/action exists; same-name and future-action guesses do not admit", observed);
        f.Receipt.Check("PG02-10", "action-method-allowlist", observed.SequenceEqual(expected.Order(StringComparer.Ordinal)), expected.Order(StringComparer.Ordinal).ToArray(), observed);
        var forms = CatalogContract.FormColumns.SelectMany(x => new[] { "Form." + x, "Columns." + x }).ToArray();
        var formPolicy = forms.Select(name => new { name, json = capability.IsDynamicScriptAvailable(name, true), script = capability.IsDynamicScriptAvailable(name) }).ToArray();
        f.Receipt.Check("PG02-10", "form-columns-allowlist", formPolicy.Length == 34 && formPolicy.All(x => x.json && x.script), forms, formPolicy);
        var lookups = CatalogContract.LookupScripts.Select(name => new { name, json = capability.IsDynamicScriptAvailable(name, true), script = capability.IsDynamicScriptAvailable(name) }).ToArray();
        f.Receipt.Check("PG02-10", "lookup-allowlist", lookups.Length == 13 && lookups.All(x => x.json && x.script) &&
            !capability.IsDynamicScriptAvailable("Lookup.MasterData.Warehouse") && !capability.IsDynamicScriptAvailable("Lookup.Settings.Tax"), CatalogContract.LookupScripts, lookups);
        var forbiddenNames = new[] { "Form.MasterData.Future", "Columns.MasterData.Product.Future", "Lookup.MasterData.Product.Future", "Lookup.WarehouseSecurity.Future",
            "Lookup.MasterData.Warehouse", "Lookup.Settings.Tax", "RemoteData.Inventory.Future", "Form.Membership.SignUp", "LocalText.Site.en-US.Private" };
        var noPrefix = forbiddenNames.Select(name => new { name, json = capability.IsDynamicScriptAvailable(name, true), script = capability.IsDynamicScriptAvailable(name) }).ToArray();
        f.Receipt.Check("PG02-10", "no-prefix-admission", noPrefix.All(x => !x.json && !x.script), "No business namespace/prefix or invented lookup admission", noPrefix);
        foreach (var script in new[] { false, true })
        {
            List<object> results = []; bool pass = true;
            foreach (var name in forms.Concat(CatalogContract.LookupScripts))
            {
                var response = await f.Dynamic(f.Admin, name, script, "PG02-10/dynamic-" + (script ? "script" : "json"));
                var good = response.Result.Success && response.Result.Capability == null && (script
                    ? response.Result.ContentType is "text/javascript" or "application/javascript"
                    : response.Result.ContentType == "application/json");
                pass &= good; results.Add(new { name, passed = good, response.Observation });
            }
            var missing = await f.Dynamic(f.Admin, "LocalText.Site.pg02-missing.Public", script, "PG02-10/native-missing-script-boundary");
            var nativeBoundary = script ? NativeNotFound(missing.Result) : missing.Result.IsUnavailable(PostgresStage.PG02);
            pass &= nativeBoundary; results.Add(new { name = "LocalText.Site.pg02-missing.Public", passed = nativeBoundary, missing.Observation });
            f.Receipt.Check("PG02-10", script ? "dynamic-script" : "dynamic-json", pass,
                "34 property scripts and thirteen lookups; admitted missing JS is native text 404, script-only JSON retains capability denial", results);
        }
        var admin = await f.Status(f.Admin, "?refreshAuthorization=true");
        f.Receipt.Check("PG02-10", "restricted-admin-envelope", Envelope(admin, f.Database.AdminId, CatalogContract.AdminPermissions),
            new { isAdmin = false, permissions = CatalogContract.AdminPermissions }, new { admin.Observation, safeProjection = admin.Result.Json });
        using var ordinary = f.NewSession();
        var login = await ordinary.Login("pgordinary", f.Database.Password, f.Database.OrdinaryId, f.Token);
        var ordinaryStatus = await f.Status(ordinary, "?refreshAuthorization=true");
        f.Receipt.Check("PG02-10", "ordinary-warehouse-view-envelope", login.Success && Envelope(ordinaryStatus, f.Database.OrdinaryId, CatalogContract.OrdinaryPermissions),
            new { isAdmin = false, permissions = CatalogContract.OrdinaryPermissions }, new { ordinaryStatus.Observation, safeProjection = ordinaryStatus.Result.Json });
        var blocked = await f.Service(f.Admin, "Purchasing/PurchaseOrder/List", E(), "PG02-10/capability-identity");
        f.Receipt.Check("PG02-10", "capability-identity", blocked.Result.IsUnavailable(PostgresStage.PG02),
            new { status = 503, code = "CapabilityUnavailable", header = "PostgresCatalogs", cache = "no-store" }, blocked.Observation);
        var page = await f.Admin.Send("GET", "/", f.Token);
        var nativeCatalogLinks = Regex.Matches(page.Text, "href=[\"'](/(?:MasterData|Settings|WarehouseSecurity)/[^\"']*)[\"']")
            .Select(x => x.Groups[1].Value).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal).ToArray();
        f.Receipt.Check("PG02-10", "bounded-landing", page.Status == 200 && page.ContentType == "text/html" && nativeCatalogLinks.Length > 0 &&
            page.Text.Contains("PostgreSQL", StringComparison.Ordinal) && !page.Text.Contains("WarehouseDashboard", StringComparison.Ordinal) &&
            !page.Text.Contains("href=\"/Purchasing/", StringComparison.Ordinal) && page.Text.Contains("href=\"/Administration/User\"", StringComparison.Ordinal),
            "Restricted native catalog navigation and bounded PostgreSQL landing", new { page = page.Observation, nativeCatalogLinks });
        var before = await f.Snapshot(CatalogContract.CatalogTableNames); List<object> future = []; bool futurePass = true;
        foreach (var (method, path) in CatalogContract.DeniedRoutes)
        {
            var response = await f.Admin.Send(method, path, f.Token, method == "POST" ? E() : null);
            f.Evidence.CaptureLegacyBusiness(method, path, response);
            futurePass &= response.IsUnavailable(PostgresStage.PG02); future.Add(new { method, path, response = response.Observation });
        }
        var componentGate = f.Receipt.Assertions.Single(x => x.Case == "PG01-07" && x.Id == "before-db-gate");
        f.Receipt.Check("PG02-10", "future-before-db-denied", futurePass && before == await f.Snapshot(CatalogContract.CatalogTableNames) && componentGate.Passed,
            "Actual future routes deny; native middleware companion observed zero downstream/feature connection calls", new { future, before, component = componentGate });
        foreach (var (id, queries, warehouse) in new (string, string[], bool?)[]
        {
            ("query-absent", [""], false), ("query-false", ["?refreshWarehouseScope=false"], false), ("query-true", ["?refreshWarehouseScope=true"], true),
            ("query-case-insensitive", ["?refreshWarehouseScope=FALSE", "?refreshWarehouseScope=TrUe"], null),
            ("query-empty-rejected", ["?refreshWarehouseScope="], null), ("query-malformed-rejected", ["?refreshWarehouseScope=invalid"], null),
            ("query-duplicate-rejected", ["?refreshWarehouseScope=false&refreshWarehouseScope=false", "?refreshWarehouseScope=true&refreshWarehouseScope=false"], null)
        })
        {
            List<object> values = []; bool pass = true;
            foreach (var query in queries)
            {
                var response = await f.Status(f.Admin, query);
                var denied = id.EndsWith("rejected", StringComparison.Ordinal);
                var expectedWarehouse = warehouse ?? query.EndsWith("=TrUe", StringComparison.Ordinal);
                var hasWarehouse = response.Result.Json.TryGetProperty("Warehouses", out var warehouses);
                var good = denied ? response.Result.IsUnavailable(PostgresStage.PG02) : response.Result.Success && hasWarehouse == expectedWarehouse &&
                    (!hasWarehouse || warehouses.GetArrayLength() == 0); // No grant is seeded at this point.
                pass &= good; values.Add(new { query, passed = good, response.Observation, safeProjection = response.Result.Json });
            }
            f.Receipt.Check("PG02-10", id, pass, "One query bool only; no seeded scope; malformed/duplicate states deny", values);
        }
        var routeOverride = await f.Admin.Send("GET", "/Account/SessionStatus/true", f.Token);
        var alternate = f.Receipt.Assertions.Single(x => x.Case == "PG01-07" && x.Id == "alternate-inputs");
        f.Receipt.Check("PG02-10", "body-form-route-cannot-override", alternate.Passed && (routeOverride.Status is 404 or 405),
            "Actual JSON/form nonoverride companion and unmatched route value", new { alternate, route = routeOverride.Observation });
        var precedence = f.Receipt.Assertions.Single(x => x.Case == "PG01-07" && x.Id == "account-precedence");
        var dynamicPrecedence = await DynamicAccountPrecedence(f);
        f.Receipt.Check("PG02-10", "account-precedence", precedence.Passed && dynamicPrecedence.Passed,
            "Actual anonymous/inactive/wrong-account precedence in both dynamic transports and protected endpoints", new { precedence, dynamicPrecedence.Actual });
        var auth = f.Receipt.Assertions.Where(x => x.Case == "PG01-06").ToArray();
        f.Receipt.Check("PG02-10", "native-cookie-antiforgery", auth.Length == FoundationContract.Required["PG01-06"].Length && auth.All(x => x.Passed),
            "Complete current native foundation login/cookie/antiforgery/logout observations", auth);
    }
    private static bool NativeNotFound(HttpCases.Result response) => response.Status == 404 && response.Capability == null && response.Cache == "private, no-store" &&
        response.EntityBytes.SequenceEqual(System.Text.Encoding.UTF8.GetBytes("File not found!"));
    private static async Task<(bool Passed, object Actual)> DynamicAccountPrecedence(CatalogHttpContext f)
    {
        using var anonymous = f.NewSession(); var actor = await f.NewActor("dynamic transport boundary");
        List<object> observations = []; bool passed = true;
        foreach (var script in new[] { false, true })
        {
            var path = script ? "/DynJS.axd/Lookup.MasterData.UnitMeasure.js" : "/DynamicData/Lookup.MasterData.UnitMeasure";
            var unbound = await anonymous.Send("GET", path, f.Token, account: null);
            var bound = await anonymous.Send("GET", path, f.Token, account: actor.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var wrong = await f.Admin.Send("GET", path, f.Token, account: actor.Id.ToString(System.Globalization.CultureInfo.InvariantCulture));
            var denied = await actor.Session.Send("GET", path, f.Token);
            var bodies = new[] { unbound, bound, wrong, denied }.Select(response => f.Evidence.Capture("GET", path, "PG02-10/dynamic-account-precedence", response)).ToArray();
            var good = NativeNotFound(unbound) && Error(new(bound, bodies[1]), "NotLoggedIn", status: 401) && bound.SessionError == "NotLoggedIn" && bound.Cache == "no-store" &&
                Error(new(wrong, bodies[2]), "AccountChanged", status: 409) && wrong.SessionError == "AccountChanged" && wrong.Cache == "no-store" &&
                denied.Status == 403 && denied.EntityBytes.Length == 0 && denied.Cache == "private, no-store" && denied.Capability == null;
            passed &= good; observations.Add(new { path, good, originals = bodies, unbound = unbound.Observation, bound = bound.Observation, wrong = wrong.Observation, denied = denied.Observation });
        }
        var clients = new[] { actor.Session.Clone(), actor.Session.Clone() }; Exception? primary = null;
        try
        {
            var inactive = await f.Service(f.Admin, "Administration/User/Update", E(("EntityId", actor.Id), ("Entity", E(("IsActive", 0)))), "setup/dynamic-boundary-deactivate");
            if (!inactive.Result.Success) throw new InvalidOperationException("Native dynamic-boundary account deactivation failed.");
            for (int i = 0; i < clients.Length; i++)
            {
                var path = i == 0 ? "/DynamicData/Lookup.MasterData.UnitMeasure" : "/DynJS.axd/Lookup.MasterData.UnitMeasure.js";
                var response = await clients[i].Send("GET", path, f.Token);
                var body = f.Evidence.Capture("GET", path, "PG02-10/dynamic-inactive-precedence", response);
                var good = Error(new(response, body), "NotLoggedIn", status: 401) && response.SessionError == "AccountInactive" && response.Cache == "no-store" &&
                    response.RequestUsedInitialCookie && !response.ResponseHasAuthCookie;
                passed &= good; observations.Add(new { path, good, original = body, response = response.Observation });
            }
        }
        catch (Exception ex) { primary = ex; throw; }
        finally
        {
            foreach (var client in clients) client.Dispose();
            try
            {
                var active = await f.Service(f.Admin, "Administration/User/Update", E(("EntityId", actor.Id), ("Entity", E(("IsActive", 1)))), "cleanup/dynamic-boundary-reactivate");
                if (!active.Result.Success) throw new InvalidOperationException("Native dynamic-boundary account restoration failed.");
            }
            catch (Exception ex) { f.Receipt.CleanupFailures.Add(Receipt.Failure.From(ex)); if (primary == null) throw; }
        }
        return (passed, observations);
    }
    private static bool Envelope(Response response, int user, string[] expected) => response.Result.Success &&
        response.Result.Json.TryGetProperty("UserData", out var data) && data.GetProperty("UserId").GetInt32() == user &&
        !data.GetProperty("IsAdmin").GetBoolean() && !data.TryGetProperty("Roles", out _) &&
        data.GetProperty("Permissions").EnumerateObject().Where(x => x.Value.GetBoolean()).Select(x => x.Name).Order(StringComparer.Ordinal).SequenceEqual(expected.Order(StringComparer.Ordinal));
}
