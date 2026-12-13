using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using MyWHMS.Administration.Endpoints;
using MyWHMS.Administration.Pages;
using MyWHMS.Common.Pages;
using MyWHMS.Membership.Pages;
using Serenity.Extensions.Endpoints;

namespace MyWHMS.AppServices;

/// <summary>
/// The code-owned PostgreSQL foundation boundary. Enabling a capability requires its
/// provider migrations and acceptance evidence; configuration cannot widen this policy.
/// </summary>
public sealed class DatabaseCapabilities
{
    public DatabaseCapabilities(ISqlConnections connections)
    {
        var connection = connections.TryGetConnectionString(DefaultConnectionAttribute.Key) ??
            throw new InvalidOperationException("The Default database connection is required.");
        IsPostgresFoundation = DatabaseProviderPolicy.ValidateProvider(connection) == ServerType.Postgres;
    }

    public bool IsPostgresFoundation { get; }

    public bool IsPermissionAvailable(string permission) => !IsPostgresFoundation ||
        permission is SpecialPermissionKeys.Public or SpecialPermissionKeys.LoggedIn ||
        string.Equals(permission, Administration.PermissionKeys.Security, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(permission, Administration.PermissionKeys.Translation, StringComparison.OrdinalIgnoreCase);

    private static readonly Type[] pages =
    [
        typeof(DashboardPage), typeof(UserPage), typeof(RolePage), typeof(LanguagePage)
    ];

    private static readonly HashSet<string> navigationUrls = new(pages.Select(type =>
        NavigationItemAttribute.GetUrlFromController(type, "Index")!.TrimEnd('/')), StringComparer.OrdinalIgnoreCase);

    public bool IsNavigationAvailable(NavigationItemAttribute item) => !IsPostgresFoundation ||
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
        return result;
    }

    public bool IsActionAvailable(Type controller, string action, string method) =>
        !IsPostgresFoundation || actions.Contains((controller, action, method.ToUpperInvariant()));

    public bool IsActionAvailable(ControllerActionDescriptor action, string method) =>
        IsActionAvailable(action.ControllerTypeInfo.AsType(), action.ActionName, method);

    public bool IsRequestAvailable(HttpContext context)
    {
        if (!IsPostgresFoundation)
            return true;

        if (GetDynamicScriptName(context.Request, out var json) is { } script)
            return HttpMethods.IsGet(context.Request.Method) && IsDynamicScriptAvailable(script, json);

        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action == null)
            return true; // Unmatched routes and methods retain the native 404/405 response.
        if (!IsActionAvailable(action, context.Request.Method))
            return false;

        // Bind more narrowly than MVC's bool binder: ambiguous/malformed requests cannot
        // accidentally enter the warehouse refresh path in this identity-only increment.
        return action.ControllerTypeInfo.AsType() != typeof(AccountPage) || action.ActionName != "SessionStatus" ||
            !context.Request.Query.TryGetValue("refreshWarehouseScope", out var refresh) ||
            (refresh.Count == 1 && string.Equals(refresh[0], "false", StringComparison.OrdinalIgnoreCase));
    }

    // Native DataScript, LookupScript, PropertyItemsScript and RegisteredScripts implement
    // IGetScriptData. These individual names support both JSON data and DynJS script forms.
    private static readonly HashSet<string> dataScripts = new(StringComparer.OrdinalIgnoreCase)
    {
        "RemoteData.UserData", "RemoteData.Administration.PermissionKeys", "RemoteData.Administration.ImplicitPermissions",
        "Lookup.Administration.Language", "Lookup.Administration.Role", "Lookup.Administration.User",
        "Form.Membership.Login", "Form.Administration.User", "Form.Administration.Role", "Form.Administration.Language",
        "Columns.Administration.User", "Columns.Administration.Role", "Columns.Administration.Language", "RegisteredScripts"
    };

    // Native bundle types and LocalTextScript do not implement IGetScriptData.
    private static readonly HashSet<string> scriptOnly = new(StringComparer.OrdinalIgnoreCase)
    {
        "ColumnAndFormBundle", "Bundle.Base", "CssBundle.Base", "CssBundle.Base.rtl",
        "Bundle.LayoutScriptFiles", "CssBundle.LayoutCssFiles"
    };

    public bool IsDynamicScriptAvailable(string name, bool json = false)
    {
        if (!IsPostgresFoundation || dataScripts.Contains(name))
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
