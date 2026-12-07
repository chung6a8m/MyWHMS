namespace MyWHMS.Common;

public sealed class StockOperationStatusResponse : ServiceResponse
{
    public string Outcome { get; set; } = "";
}

internal static class CommercialStockOperation
{
    internal static T Execute<T>(Func<T> command)
    {
        try
        {
            return command();
        }
        catch (ValidationError error) when (error.ErrorCode is not ("InventoryBusy" or "WarehouseScopeDenied" or "AccessDenied"))
        {
            // Let Serenity roll back the failed action. The browser also has to
            // check the binding under the current scope before retiring a tuple.
            error.Arguments = "MyWHMS.StockOperationRejected.v1";
            throw;
        }
    }
}
