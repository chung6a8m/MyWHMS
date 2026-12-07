using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using MyWHMS.MasterData;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Reports.Pages;

[PageAuthorize(WarehousePermissionKeys.View)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseReportPrintPage(IRequestContext context, ISqlConnections connections) : Controller
{
    [HttpGet, Route("Reports/Warehouse/Print")]
    public ActionResult Index([FromQuery] WarehouseReportRequest request)
    {
        if (!context.Permissions.HasPermission(WarehousePermissionKeys.Export))
            return Forbid();

        using var connection = connections.NewFor<WarehouseRow>();
        try
        {
            var result = new WarehouseReports(context).List(connection, request, export: true);
            return View(MVC.Views.Reports.WarehouseReportPrint, new WarehouseReportPrintModel(request.Report, result));
        }
        catch (ValidationError error)
        {
            return BadRequest(error.Message);
        }
    }
}

public sealed record WarehouseReportPrintModel(string? Report, WarehouseReportResponse Data)
{
    public string FormatCell(WarehouseReportColumn column, string? value)
    {
        if (value is null)
            return "—";

        var culture = CultureInfo.CurrentCulture;
        return column.Format switch
        {
            "Quantity" or "Money" => value.Replace(".", culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal),
            "Date" when DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
                DateTimeStyles.None, out var date) => date.ToString("d", culture),
            "Utc" when DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal, out var utc) =>
                    utc.ToString("d", culture) + " " + utc.ToString("HH:mm:ss.fffffff' UTC'", CultureInfo.InvariantCulture),
            _ => value
        };
    }
}

[NestedLocalTexts(Prefix = "Site.WarehouseReportPrint.")]
internal static class WarehouseReportPrintTexts
{
    public static readonly LocalText Stock = "Current stock";
    public static readonly LocalText Movements = "Inventory movements";
    public static readonly LocalText Transactions = "Inventory transactions";
    public static readonly LocalText Purchasing = "Purchase orders";
    public static readonly LocalText Sales = "Sales orders";
    public static readonly LocalText Currency = "Base currency";
    public static readonly LocalText Empty = "No rows match the report filters.";
    public static readonly LocalText Print = "Print or save as PDF";
}
