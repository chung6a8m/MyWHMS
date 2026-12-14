using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Http;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Common;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class PassiveSessionCheckAttribute : Attribute
{
}

internal static class SessionContext
{
    internal sealed record WarehouseChoice(int Id, string Name);

    internal static void IssueAntiforgeryCookie(HttpContext http, IAntiforgery antiforgery)
    {
        var tokens = antiforgery.GetAndStoreTokens(http);
        http.Response.Cookies.Append("CSRF-TOKEN", tokens.RequestToken!, new CookieOptions
        {
            HttpOnly = false,
            SameSite = SameSiteMode.Lax,
            Secure = http.Request.IsHttps
        });
    }

    internal static WarehouseChoice[] ReadWarehouses(string? userId, IPermissionService permissions,
        ISqlConnections connections)
    {
        if (!permissions.HasPermission(WarehousePermissionKeys.View) || !int.TryParse(userId, out var actor))
            return [];

        using var connection = connections.NewByKey("Default");
        var dialect = connection.GetDialect();
        var ordering = dialect.ServerType == "Postgres"
            ? "\nORDER BY scopeWarehouse.\"Name\", scopeWarehouse.\"Id\";"
            : "\nORDER BY scopeWarehouse.Name, scopeWarehouse.Id;";
        return [.. connection.Query<WarehouseChoice>(
            WarehouseScope.GetReadableWarehousesSql(dialect) + ordering,
            new { ScopeUserId = actor })];
    }
}
