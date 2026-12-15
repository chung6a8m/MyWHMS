using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Serenity.Data;
using Serenity.Services;

namespace MyWHMS.Common;

/// <summary>Supplies transaction-bound units of work to business handlers.</summary>
public abstract class BusinessServiceEndpoint : ServiceEndpoint
{
    private BusinessUnitOfWork? boundOwner;

    [NonAction]
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        base.OnActionExecuting(context);
        var parameter = context.ActionDescriptor.Parameters.FirstOrDefault(x => x.ParameterType == typeof(IUnitOfWork));
        if (parameter is not null && context.ActionArguments[parameter.Name] is UnitOfWork native)
        {
            boundOwner = new BusinessUnitOfWork(native);
            context.ActionArguments[parameter.Name] = boundOwner;
        }
    }

    private void RejectPoisonedCompletion(ActionExecutedContext context)
    {
        // ServiceEndpoint completes its private native UnitOfWork directly,
        // bypassing the wrapper's Commit methods. Force its rollback branch
        // even when an action caught the provider failure and returned success.
        if (boundOwner?.RollbackRequiredFailure is { } failure)
        {
            context.Exception ??= failure;
            context.ExceptionHandled = false;
        }
    }

    [NonAction]
    public override void OnActionExecuted(ActionExecutedContext context)
    {
        RejectPoisonedCompletion(context);
        try { base.OnActionExecuted(context); }
        finally { boundOwner = null; }
    }

    [NonAction]
    protected override async Task OnActionExecutedAsync(ActionExecutedContext context)
    {
        RejectPoisonedCompletion(context);
        try { await base.OnActionExecutedAsync(context); }
        finally { boundOwner = null; }
    }
}
