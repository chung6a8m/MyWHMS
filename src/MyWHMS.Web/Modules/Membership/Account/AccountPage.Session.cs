using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Membership.Pages;

[AttributeUsage(AttributeTargets.Method)]
internal sealed class PassiveSessionCheckAttribute : Attribute
{
}

public partial class AccountPage
{
    private sealed record SessionWarehouse(int Id, string Name);

    [HttpGet, PassiveSessionCheck, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<JsonResult> SessionStatus(bool refreshToken, bool refreshAuthorization, bool refreshWarehouseScope,
        [FromServices] IAntiforgery antiforgery, [FromServices] Administration.UserDataScript userData,
        [FromServices] IPermissionService permissions, [FromServices] ISqlConnections connections,
        [FromServices] IActionDescriptorCollectionProvider actions)
    {
        var ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (refreshToken)
        {
            var tokens = antiforgery.GetAndStoreTokens(HttpContext);
            Response.Cookies.Append("CSRF-TOKEN", tokens.RequestToken!, new CookieOptions
            {
                HttpOnly = false,
                SameSite = SameSiteMode.Lax,
                Secure = Request.IsHttps
            });
        }
        var userId = ticket.Succeeded ? User.GetIdentifier() : "";
        var sameAccount = !string.IsNullOrEmpty(userId) &&
            string.Equals(Common.SessionRequestFilter.ExpectedAccount(Request), userId, StringComparison.Ordinal);
        SessionWarehouse[]? warehouses = null;
        if (refreshWarehouseScope && sameAccount)
        {
            warehouses = [];
            if (permissions.HasPermission(WarehousePermissionKeys.View) && int.TryParse(userId, out var actor))
            {
                using var connection = connections.NewByKey("Default");
                warehouses = [.. connection.Query<SessionWarehouse>(
                    WarehouseScope.ReadableWarehousesSql + "\nORDER BY scopeWarehouse.Name, scopeWarehouse.Id;",
                    new { ScopeUserId = actor })];
            }
        }
        return Json(new
        {
            UserId = userId,
            IssuedUtc = ticket.Properties?.IssuedUtc,
            ExpiresUtc = ticket.Properties?.ExpiresUtc,
            AccountInactive = HttpContext.Items.ContainsKey(Common.SessionRequestFilter.InactiveAccount),
            UserData = refreshAuthorization && sameAccount ? userData.GetCurrentUserData() : null,
            DeniedServiceActions = refreshAuthorization && sameAccount
                ? Common.SessionRequestFilter.DeniedServiceActions(actions, permissions) : null,
            Warehouses = warehouses
        });
    }
}
