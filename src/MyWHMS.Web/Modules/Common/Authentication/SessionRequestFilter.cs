using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Core.Infrastructure;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Infrastructure;
using Microsoft.Extensions.DependencyInjection;

namespace MyWHMS.Common;

internal sealed class SessionRequestFilter : IAuthorizationFilter, IAlwaysRunResultFilter, IOrderedFilter
{
    internal const string AccountHeader = "X-MyWHMS-Account";
    internal const string AccountQuery = "whmsAccount";
    internal const string ErrorHeader = "X-MyWHMS-Session-Error";
    internal static readonly object InactiveAccount = new();

    // MVC validates antiforgery before Serenity runs its resource filters.
    public int Order => int.MinValue;

    public void OnAuthorization(AuthorizationFilterContext context)
    {
        var http = context.HttpContext;
        if (!IsProtectedRequest(http, context.ActionDescriptor))
            return;

        if (BindingError(http) is { } code)
        {
            var error = MakeError(http, code);
            context.Result = new JsonResult(error) { StatusCode = http.Response.StatusCode };
        }
    }

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is IAntiforgeryValidationFailedResult && IsProtectedService(context))
        {
            var error = MakeError(context.HttpContext, "AntiforgeryRejected");
            context.Result = new JsonResult(error) { StatusCode = StatusCodes.Status400BadRequest };
        }
    }

    public void OnResultExecuted(ResultExecutedContext context)
    {
    }

    internal static string? ExpectedAccount(HttpRequest request) =>
        request.Headers.TryGetValue(AccountHeader, out var header) ? header.ToString() :
        request.Query.TryGetValue(AccountQuery, out var query) ? query.ToString() : null;

    internal static string? BindingError(HttpContext http)
    {
        if (!http.User.IsLoggedIn())
            return http.Items.ContainsKey(InactiveAccount) ? "AccountInactive" : "NotLoggedIn";
        return ExpectedAccount(http.Request) is { } expected &&
            !string.Equals(expected, http.User.GetIdentifier(), StringComparison.Ordinal) ? "AccountChanged" : null;
    }

    private static bool IsProtectedService(FilterContext context) =>
        context.ActionDescriptor is ControllerActionDescriptor action &&
        IsProtectedService(action);

    internal static bool IsProtectedRequest(HttpContext http, ActionDescriptor action) =>
        (action is ControllerActionDescriptor controller && IsProtectedService(controller)) ||
        (http.Request.Query.ContainsKey(AccountQuery) &&
            action.FilterDescriptors.Any(x => x.Filter is PageAuthorizeAttribute));

    internal static bool IsProtectedService(ControllerActionDescriptor action) =>
        EffectiveAuthorizers(action).Any(x => x.Permission != SpecialPermissionKeys.Public);

    private static IEnumerable<ServiceAuthorizeAttribute> EffectiveAuthorizers(ControllerActionDescriptor action)
    {
        var filters = action.FilterDescriptors
            .Select(x => x.Filter).OfType<ServiceAuthorizeAttribute>().ToArray();
        int effectiveStart = Array.FindLastIndex(filters, x => x.Override);
        return filters.Skip(Math.Max(0, effectiveStart));
    }

    internal static string[] DeniedServiceActions(IActionDescriptorCollectionProvider actions, IPermissionService permissions,
        Func<ControllerActionDescriptor, bool>? isAvailable = null)
    {
        return [.. actions.ActionDescriptors.Items.OfType<ControllerActionDescriptor>()
            .Where(x => x.AttributeRouteInfo?.Template is { } path &&
                path.StartsWith("Services/", StringComparison.OrdinalIgnoreCase) && !path.Contains('{') &&
                (isAvailable?.Invoke(x) == false || EffectiveAuthorizers(x).Any(filter => filter is not AuthorizeListAttribute &&
                    filter.Permission is not (SpecialPermissionKeys.Public or SpecialPermissionKeys.LoggedIn) &&
                    !permissions.HasPermission(filter.Permission))))
            .Select(x => x.AttributeRouteInfo!.Template!).Distinct(StringComparer.OrdinalIgnoreCase)];
    }

    internal static ServiceResponse MakeError(HttpContext http, string code)
    {
        http.Response.StatusCode = code == "AccountChanged" ? StatusCodes.Status409Conflict :
            code == "AntiforgeryRejected" ? StatusCodes.Status400BadRequest : StatusCodes.Status401Unauthorized;
        http.Response.Headers.CacheControl = "no-store";
        http.Response.Headers[ErrorHeader] = code;
        var localizer = http.RequestServices.GetRequiredService<ITextLocalizer>();
        string key = code == "NotLoggedIn" ? "Authorization.NotLoggedIn" : "Site.Session." + code;
        return new ServiceResponse
        {
            Error = new ServiceError
            {
                Code = code == "AccountInactive" ? "NotLoggedIn" : code,
                Message = localizer.Get(key)
            }
        };
    }
}
