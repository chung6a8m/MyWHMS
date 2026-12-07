using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Serenity.Data;
using Serenity.Services;

namespace MyWHMS.Common;

/// <summary>Supplies transaction-bound units of work to business handlers.</summary>
public abstract class BusinessServiceEndpoint : ServiceEndpoint
{
    [NonAction]
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        base.OnActionExecuting(context);
        var parameter = context.ActionDescriptor.Parameters.FirstOrDefault(x => x.ParameterType == typeof(IUnitOfWork));
        if (parameter is not null && context.ActionArguments[parameter.Name] is UnitOfWork native)
            context.ActionArguments[parameter.Name] = new BusinessUnitOfWork(native);
    }
}
