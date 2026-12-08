using System.Globalization;
using MyWHMS.Common;
using MyWHMS.Inventory;
using MyWHMS.MasterData;
using MyWHMS.Purchasing;
using MyWHMS.Transfers;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Reports.Pages;

[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseDocumentPrintPage(IRequestContext context, ISqlConnections connections) : Controller
{
    [HttpGet, Route("Reports/Documents/Print/{kind}")]
    public ActionResult Index(string kind, [FromQuery] string? id, [FromQuery] string? revision)
    {
        if (!context.User.IsLoggedIn())
            return Challenge();
        if (!context.Permissions.HasPermission(WarehousePermissionKeys.View) ||
            !context.Permissions.HasPermission(WarehousePermissionKeys.Export))
            return Forbid();
        if (!long.TryParse(id, NumberStyles.None, CultureInfo.InvariantCulture, out var documentId) || documentId <= 0)
            return NotFound();

        using var connection = connections.NewFor<WarehouseRow>();
        using var work = BusinessUnitOfWork.Begin(connection);
        try
        {
            var model = new WarehouseDocumentPrintData(context, work).Read(kind, documentId, revision);
            if (model is null)
                return NotFound();
            work.Commit();
            return View(MVC.Views.Reports.WarehouseDocumentPrint, model);
        }
        catch (ValidationError error) when (error.ErrorCode is nameof(PurchasingUiTexts.DocumentUnavailable) or
            nameof(InventoryDocumentTexts.InventoryDocumentNotFound) or nameof(TransferValidationTexts.TransferNotFound) or
            "WarehouseScopeDenied")
        {
            return NotFound();
        }
    }
}

public sealed record WarehouseDocumentPrintModel(
    string Title,
    (LocalText Label, string? Value)[] Facts,
    LocalText[] Columns,
    string?[][] Lines,
    LocalText? Note = null)
{
    public int[] VisibleColumns => Enumerable.Range(0, Columns.Length)
        .Where(index => Lines.Any(line => line[index] is not null)).ToArray();
}
