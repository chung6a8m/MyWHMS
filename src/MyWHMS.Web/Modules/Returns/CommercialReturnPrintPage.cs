using System.Globalization;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Returns.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CommercialReturnPrintPage(IRequestContext context, ISqlConnections connections) : Controller
{
    [HttpGet, Route("Returns/CommercialReturn/Print")]
    public ActionResult Index([FromQuery] string? id)
    {
        if (!context.User.IsLoggedIn())
            return Challenge();
        if (!context.Permissions.HasPermission(WarehousePermissionKeys.View) ||
            !context.Permissions.HasPermission(WarehousePermissionKeys.Export))
            return Forbid();

        using var connection = connections.NewFor<CommercialReturnRow>();
        using var work = BusinessUnitOfWork.Begin(connection);
        try
        {
            var data = new CommercialReturnReader(context).Retrieve(work, id, forPrint: true);
            work.Commit();
            return View(MVC.Views.Returns.CommercialReturnPrint, new CommercialReturnPrintModel(data));
        }
        catch (ValidationError error) when (error.ErrorCode is nameof(ReturnValidation.InvalidRequest) or
            nameof(ReturnValidation.DocumentUnavailable) or "WarehouseScopeDenied")
        {
            return NotFound();
        }
    }
}

public sealed record CommercialReturnPrintModel(CommercialReturnDetails Data)
{
    public bool HasBaseQuantity => Data.Lines.Any(line => line.BaseQuantity is not null);
    public bool HasPosting => Data.State is (int)InventoryDocumentState.Posted or (int)InventoryDocumentState.Reversed;
    public bool Reversed => Data.State == (int)InventoryDocumentState.Reversed;
    public string Date => DateOnly.ParseExact(Data.DocumentDate, "yyyy-MM-dd", CultureInfo.InvariantCulture)
        .ToString("d", CultureInfo.GetCultureInfo(CultureInfo.CurrentCulture.Name));

    public LocalText Kind => Data.Kind == CommercialReturns.PurchaseReturn ? ReturnUiTexts.PurchaseReturn : ReturnUiTexts.SalesReturn;

    public LocalText Status => (InventoryDocumentState)Data.State switch
    {
        InventoryDocumentState.Draft => ReturnUiTexts.Draft,
        InventoryDocumentState.Confirmed => ReturnUiTexts.Confirmed,
        InventoryDocumentState.Posted => ReturnUiTexts.Posted,
        InventoryDocumentState.Cancelled => ReturnUiTexts.Cancelled,
        InventoryDocumentState.Reversed => ReturnUiTexts.Reversed,
        _ => throw new InvalidOperationException("Unexpected return status.")
    };

    public static string Amount(string? value, string? unit) => value is null ? "—" :
        value.Replace(".", CultureInfo.CurrentCulture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal) + " " + unit;
}
