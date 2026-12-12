using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using MyWHMS.Administration;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;
using System.Text.Json.Serialization;

namespace MyWHMS.Mobile;

public sealed class MobileBootstrapController : ControllerBase
{
    private sealed record SalesCapabilities(bool CanReadSalesDrafts, bool CanCreateSalesDraft, bool CanUpdateSalesDraft);

    private sealed record BootstrapResponse(int SchemaVersion, string ApiContractVersion, string UserId,
        string Username, string DisplayName, string[] Permissions, SalesCapabilities Capabilities,
        SessionContext.WarehouseChoice[] Warehouses,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? IssuedUtc,
        [property: JsonIgnore(Condition = JsonIgnoreCondition.Never)] DateTimeOffset? ExpiresUtc);

    [HttpGet("/Services/Mobile/V1/Bootstrap"), ServiceAuthorize, PassiveSessionCheck]
    public async Task<JsonResult> Bootstrap([FromServices] IAntiforgery antiforgery, [FromServices] UserDataScript userData,
        [FromServices] IPermissionService permissions, [FromServices] ISqlConnections connections)
    {
        var ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        var userId = ticket.Principal?.GetIdentifier();
        var account = userData.GetCurrentUserData();
        if (!ticket.Succeeded || string.IsNullOrEmpty(userId) || account.UserId is null)
        {
            var error = SessionRequestFilter.MakeError(HttpContext, "NotLoggedIn");
            return new JsonResult(error) { StatusCode = Response.StatusCode };
        }

        var warehouses = SessionContext.ReadWarehouses(userId, permissions, connections);
        var capabilities = new SalesCapabilities(permissions.HasPermission(WarehousePermissionKeys.View),
            permissions.HasPermission(WarehousePermissionKeys.Create), permissions.HasPermission(WarehousePermissionKeys.Update));
        SessionContext.IssueAntiforgeryCookie(HttpContext, antiforgery);
        Response.Headers.CacheControl = "no-store";
        return new JsonResult(new BootstrapResponse(1, "mobile-v1", userId, account.Username ?? "",
            account.DisplayName ?? "", [.. account.Permissions!.Keys.Order(StringComparer.Ordinal)], capabilities, warehouses,
            ticket.Properties?.IssuedUtc, ticket.Properties?.ExpiresUtc));
    }
}
