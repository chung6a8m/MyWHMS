using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using MyWHMS.Administration.Endpoints;
using MyWHMS.Administration.Pages;
using MyWHMS.Common.Pages;
using MyWHMS.MasterData;
using MyWHMS.MasterData.Endpoints;
using MyWHMS.MasterData.Pages;
using MyWHMS.Membership.Pages;
using MyWHMS.Settings;
using MyWHMS.Settings.Endpoints;
using MyWHMS.Settings.Pages;
using MyWHMS.WarehouseSecurity;
using MyWHMS.WarehouseSecurity.Endpoints;
using MyWHMS.WarehouseSecurity.Pages;
using Serenity.Extensions.Endpoints;

namespace MyWHMS.AppServices;

/// <summary>
/// The code-owned PostgreSQL catalog boundary. Enabling a capability requires its
/// provider migrations and acceptance evidence; configuration cannot widen this policy.
/// </summary>
public sealed class DatabaseCapabilities
{
    public DatabaseCapabilities(ISqlConnections connections)
    {
        var connection = connections.TryGetConnectionString(DefaultConnectionAttribute.Key) ??
            throw new InvalidOperationException("The Default database connection is required.");
        IsRestrictedPostgres = DatabaseProviderPolicy.ValidateProvider(connection) == ServerType.Postgres;
    }

    public bool IsRestrictedPostgres { get; }

    private static readonly HashSet<string> permissions = new(StringComparer.OrdinalIgnoreCase)
    {
        Administration.PermissionKeys.Security, Administration.PermissionKeys.Translation,
        MasterDataPermissionKeys.Read, MasterDataPermissionKeys.Manage,
        SettingsPermissionKeys.Read, SettingsPermissionKeys.Manage,
        WarehousePermissionKeys.View, WarehousePermissionKeys.Create, WarehousePermissionKeys.Update,
        WarehousePermissionKeys.Delete, WarehousePermissionKeys.Export, WarehousePermissionKeys.ManageScope
    };

    public bool IsPermissionAvailable(string permission) => !IsRestrictedPostgres ||
        permission is SpecialPermissionKeys.Public or SpecialPermissionKeys.LoggedIn ||
        permissions.Contains(permission);

    private static readonly Type[] pages =
    [
        typeof(DashboardPage), typeof(UserPage), typeof(RolePage), typeof(LanguagePage),
        typeof(WarehousePage), typeof(UnitMeasurePage), typeof(ProductGroupPage), typeof(ProductPage), typeof(ProductUnitConversionPage),
        typeof(CustomerGroupPage), typeof(CustomerCategoryPage), typeof(CustomerPage), typeof(CustomerContactPage),
        typeof(VendorGroupPage), typeof(VendorCategoryPage), typeof(VendorPage), typeof(VendorContactPage),
        typeof(TaxPage), typeof(CompanySettingsPage), typeof(NumberSequencePage), typeof(UserWarehouseGrantPage)
    ];

    private static readonly HashSet<string> navigationUrls = new(pages.Select(type =>
        NavigationItemAttribute.GetUrlFromController(type, "Index")!.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);

    public bool IsNavigationAvailable(NavigationItemAttribute item) => !IsRestrictedPostgres ||
        string.IsNullOrEmpty(item.Url) || navigationUrls.Contains(item.Url.TrimEnd('/'));

    private static readonly HashSet<(Type Controller, string Action, string Method)> actions = CreateActions();

    private static HashSet<(Type, string, string)> CreateActions()
    {
        HashSet<(Type, string, string)> result = [];
        void add(Type controller, string method, params string[] names)
        {
            foreach (var action in names)
                result.Add((controller, action, method));
        }

        foreach (var page in pages)
            add(page, "GET", "Index");
        add(typeof(AccountPage), "GET", "Login", "AccessDenied", "Signout", "KeepAlive", "SessionStatus");
        add(typeof(AccountPage), "POST", "Login", "Signout", "KeepAlive");
        foreach (var endpoint in new[] { typeof(UserEndpoint), typeof(RoleEndpoint), typeof(LanguageEndpoint) })
            add(endpoint, "POST", "Create", "Update", "Delete", "Retrieve", "List");
        foreach (var endpoint in new[] { typeof(UserPermissionEndpoint), typeof(RolePermissionEndpoint), typeof(UserRoleEndpoint) })
            add(endpoint, "POST", "List", "Update");
        add(typeof(UserPermissionEndpoint), "POST", "ListRolePermissions", "ListPermissionKeys");
        add(typeof(UserPreferenceEndpoint), "POST", "Retrieve", "Update");
        foreach (var endpoint in new[]
        {
            typeof(WarehouseEndpoint), typeof(UnitMeasureEndpoint), typeof(ProductGroupEndpoint), typeof(ProductEndpoint), typeof(ProductUnitConversionEndpoint),
            typeof(CustomerGroupEndpoint), typeof(CustomerCategoryEndpoint), typeof(CustomerEndpoint), typeof(CustomerContactEndpoint),
            typeof(VendorGroupEndpoint), typeof(VendorCategoryEndpoint), typeof(VendorEndpoint), typeof(VendorContactEndpoint), typeof(TaxEndpoint)
        })
            add(endpoint, "POST", "Create", "Update", "Delete", "Retrieve", "List", "ListExcel");
        add(typeof(WarehouseEndpoint), "POST", "Summary");
        add(typeof(CompanySettingsEndpoint), "POST", "Update", "Retrieve", "List", "ListExcel");
        add(typeof(NumberSequenceEndpoint), "POST", "Retrieve", "List", "ListExcel");
        add(typeof(UserWarehouseGrantEndpoint), "POST", "Create", "Update", "Delete", "Retrieve", "List");
        return result;
    }

    public bool IsActionAvailable(Type controller, string action, string method) =>
        !IsRestrictedPostgres || actions.Contains((controller, action, method.ToUpperInvariant()));

    public bool IsActionAvailable(ControllerActionDescriptor action, string method) =>
        IsActionAvailable(action.ControllerTypeInfo.AsType(), action.ActionName, method);

    public bool IsRequestAvailable(HttpContext context)
    {
        if (!IsRestrictedPostgres)
            return true;

        if (GetDynamicScriptName(context.Request, out var json) is { } script)
            return HttpMethods.IsGet(context.Request.Method) && IsDynamicScriptAvailable(script, json);

        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action == null)
            return true; // Unmatched routes and methods retain the native 404/405 response.
        if (!IsActionAvailable(action, context.Request.Method))
            return false;

        // Keep the native query-only binding; ambiguous or malformed values cannot
        // select a warehouse refresh through MVC's more permissive bool binder.
        return action.ControllerTypeInfo.AsType() != typeof(AccountPage) || action.ActionName != "SessionStatus" ||
            !context.Request.Query.TryGetValue("refreshWarehouseScope", out var refresh) ||
            (refresh.Count == 1 && (string.Equals(refresh[0], "false", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(refresh[0], "true", StringComparison.OrdinalIgnoreCase)));
    }

    // Native DataScript, LookupScript, PropertyItemsScript and RegisteredScripts implement
    // IGetScriptData. These individual names support both JSON data and DynJS script forms.
    private static readonly HashSet<string> dataScripts = new(StringComparer.OrdinalIgnoreCase)
    {
        "RemoteData.UserData", "RemoteData.Administration.PermissionKeys", "RemoteData.Administration.ImplicitPermissions",
        "Lookup.Administration.Language", "Lookup.Administration.Role", "Lookup.Administration.User",
        "Form.Membership.Login", "Form.Administration.User", "Form.Administration.Role", "Form.Administration.Language",
        "Columns.Administration.User", "Columns.Administration.Role", "Columns.Administration.Language", "RegisteredScripts",
        "Form.MasterData.Warehouse", "Columns.MasterData.Warehouse",
        "Form.MasterData.UnitMeasure", "Columns.MasterData.UnitMeasure",
        "Form.MasterData.ProductGroup", "Columns.MasterData.ProductGroup",
        "Form.MasterData.Product", "Columns.MasterData.Product",
        "Form.MasterData.ProductUnitConversion", "Columns.MasterData.ProductUnitConversion",
        "Form.MasterData.CustomerGroup", "Columns.MasterData.CustomerGroup",
        "Form.MasterData.CustomerCategory", "Columns.MasterData.CustomerCategory",
        "Form.MasterData.Customer", "Columns.MasterData.Customer",
        "Form.MasterData.CustomerContact", "Columns.MasterData.CustomerContact",
        "Form.MasterData.VendorGroup", "Columns.MasterData.VendorGroup",
        "Form.MasterData.VendorCategory", "Columns.MasterData.VendorCategory",
        "Form.MasterData.Vendor", "Columns.MasterData.Vendor",
        "Form.MasterData.VendorContact", "Columns.MasterData.VendorContact",
        "Form.Settings.Tax", "Columns.Settings.Tax",
        "Form.Settings.CompanySettings", "Columns.Settings.CompanySettings",
        "Form.Settings.NumberSequence", "Columns.Settings.NumberSequence",
        "Form.WarehouseSecurity.UserWarehouseGrant", "Columns.WarehouseSecurity.UserWarehouseGrant",
        "Lookup.MasterData.UnitMeasure", "Lookup.MasterData.ProductGroup",
        "Lookup.MasterData.CustomerGroup", "Lookup.MasterData.CustomerCategory",
        "Lookup.MasterData.VendorGroup", "Lookup.MasterData.VendorCategory",
        "Lookup.MasterData.Product", "Lookup.MasterData.Customer", "Lookup.MasterData.Vendor",
        "Lookup.MasterData.CustomerContact", "Lookup.MasterData.VendorContact",
        "Lookup.WarehouseSecurity.ScopeWarehouse", "Lookup.WarehouseSecurity.ScopeUser"
    };

    // Native bundle types and LocalTextScript do not implement IGetScriptData.
    private static readonly HashSet<string> scriptOnly = new(StringComparer.OrdinalIgnoreCase)
    {
        "ColumnAndFormBundle", "Bundle.Base", "CssBundle.Base", "CssBundle.Base.rtl",
        "Bundle.LayoutScriptFiles", "CssBundle.LayoutCssFiles"
    };

    public bool IsDynamicScriptAvailable(string name, bool json = false)
    {
        if (!IsRestrictedPostgres || dataScripts.Contains(name))
            return true;
        if (json)
            return false;
        if (scriptOnly.Contains(name))
            return true;
        // Site local-text packages contain metadata only. No database lookup is admitted
        // through a prefix rule; all data scripts and lookups are individually enumerated.
        var parts = name.Split('.');
        return parts.Length == 4 && parts[0] == "LocalText" && parts[1] == "Site" && parts[3] == "Public";
    }

    public static string? GetDynamicScriptName(HttpRequest request) => GetDynamicScriptName(request, out _);

    private static string? GetDynamicScriptName(HttpRequest request, out bool json)
    {
        var path = request.Path.Value ?? "";
        json = path.StartsWith("/DynamicData/", StringComparison.OrdinalIgnoreCase);
        if (json)
            return path["/DynamicData/".Length..];
        if (!path.StartsWith("/DynJS.axd/", StringComparison.OrdinalIgnoreCase))
            return null;
        var name = path["/DynJS.axd/".Length..];
        return name.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ? name[..^3] :
            name.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
    }
}
