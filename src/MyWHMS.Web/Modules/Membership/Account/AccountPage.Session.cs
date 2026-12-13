using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using MyWHMS.Common;

namespace MyWHMS.Membership.Pages;

public partial class AccountPage
{
    [HttpGet, PassiveSessionCheck, ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<JsonResult> SessionStatus([FromQuery] bool refreshToken, [FromQuery] bool refreshAuthorization,
        [FromQuery] bool refreshWarehouseScope,
        [FromServices] IAntiforgery antiforgery, [FromServices] Administration.UserDataScript userData,
        [FromServices] IPermissionService permissions, [FromServices] ISqlConnections connections,
        [FromServices] IActionDescriptorCollectionProvider actions,
        [FromServices] AppServices.DatabaseCapabilities capabilities)
    {
        var ticket = await HttpContext.AuthenticateAsync(CookieAuthenticationDefaults.AuthenticationScheme);
        if (refreshToken)
            SessionContext.IssueAntiforgeryCookie(HttpContext, antiforgery);
        var userId = ticket.Succeeded ? User.GetIdentifier() : "";
        var sameAccount = !string.IsNullOrEmpty(userId) &&
            string.Equals(Common.SessionRequestFilter.ExpectedAccount(Request), userId, StringComparison.Ordinal);
        var warehouses = refreshWarehouseScope && sameAccount
            ? SessionContext.ReadWarehouses(userId, permissions, connections) : null;
        return Json(new
        {
            UserId = userId,
            IssuedUtc = ticket.Properties?.IssuedUtc,
            ExpiresUtc = ticket.Properties?.ExpiresUtc,
            AccountInactive = HttpContext.Items.ContainsKey(Common.SessionRequestFilter.InactiveAccount),
            UserData = refreshAuthorization && sameAccount ? userData.GetCurrentUserData() : null,
            DeniedServiceActions = refreshAuthorization && sameAccount
                ? Common.SessionRequestFilter.DeniedServiceActions(actions, permissions,
                    action => capabilities.IsActionAvailable(action, "POST")) : null,
            Warehouses = warehouses
        });
    }
}
