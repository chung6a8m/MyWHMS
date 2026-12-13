using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Controllers;
using MyWHMS.Common;

namespace MyWHMS.AppServices;

/// <summary>Runs after authentication/routing and before MVC resource filters and dynamic scripts.</summary>
public sealed class DatabaseCapabilityMiddleware(RequestDelegate next)
{
    public const string ErrorCode = "CapabilityUnavailable";
    public const string ErrorHeader = "X-MyWHMS-Capability";

    public async Task Invoke(HttpContext context, DatabaseCapabilities capabilities, ITextLocalizer localizer)
    {
        if (capabilities.IsRequestAvailable(context))
        {
            await next(context);
            return;
        }

        var action = context.GetEndpoint()?.Metadata.GetMetadata<ControllerActionDescriptor>();
        if (action != null && SessionRequestFilter.IsProtectedRequest(context, action) &&
            SessionRequestFilter.BindingError(context) is { } code)
        {
            // Retain the existing service and account-bound page/download session contract.
            await WriteError(context, SessionRequestFilter.MakeError(context, code));
            return;
        }

        if (!context.User.IsLoggedIn())
        {
            if (action?.FilterDescriptors.Any(x => x.Filter is PageAuthorizeAttribute { Permission: not SpecialPermissionKeys.Public }) == true)
            {
                await context.ChallengeAsync();
                return;
            }
            if (DatabaseCapabilities.GetDynamicScriptName(context.Request) != null)
            {
                // Native dynamic-script authorization conceals protected script names.
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                context.Response.Headers.CacheControl = "private, no-store";
                await context.Response.WriteAsync("File not found!");
                return;
            }
        }

        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
        context.Response.Headers.CacheControl = "no-store";
        context.Response.Headers[ErrorHeader] = "PostgresFoundation";
        await WriteError(context, new ServiceResponse
        {
            Error = new ServiceError
            {
                Code = ErrorCode,
                Message = DatabaseCapabilityTexts.Unavailable.ToString(localizer)
            }
        });
    }

    private static Task WriteError(HttpContext context, ServiceResponse response)
    {
        context.Response.ContentType = "application/json; charset=utf-8";
        return context.Response.WriteAsync(JSON.Stringify(response));
    }
}
