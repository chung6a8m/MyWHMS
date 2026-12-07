using System.Data;
using MyWHMS.WarehouseSecurity;
using Serenity.Reporting;

namespace MyWHMS.Reports.Endpoints;

[Route("Services/Reports/WarehouseReport/[action]")]
[ConnectionKey("Default"), ServiceAuthorize(WarehousePermissionKeys.View)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseReportEndpoint(IRequestContext context) : ServiceEndpoint
{
    private readonly WarehouseReports reports = new(context);

    [HttpPost]
    public WarehouseReportResponse List(IDbConnection connection, WarehouseReportRequest request) => reports.List(connection, request);

    [HttpPost]
    public WarehouseReportOptionsResponse Options(IDbConnection connection, ServiceRequest request) => reports.Options(connection);

    [HttpPost]
    public WarehouseDashboardResponse Dashboard(IDbConnection connection, WarehouseReportRequest request) => reports.Dashboard(connection, request);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Export, Override = false)]
    public FileContentResult Export(IDbConnection connection, WarehouseReportRequest request, [FromServices] IExcelExporter exporter)
    {
        var result = reports.List(connection, request, export: true);
        var inventoryReport = request.Report is "Stock" or "Movements" or "Transactions";
        var columns = result.Columns.Select(column => new ReportColumn
        {
            Name = column.Key,
            Title = inventoryReport && column.Format == "Money" ? $"{column.Title} ({result.Currency})" : column.Title,
            DataType = typeof(string)
        }).ToArray();

        // Excel numeric cells cannot represent all six decimal places of a warehouse amount.
        var records = result.Rows.Select(row => columns.Select((column, index) => (column.Name!, Value: row.Values[index]))
            .ToDictionary(cell => cell.Item1, cell => cell.Value)).ToArray();
        var bytes = exporter.Export(records, columns);
        return ExcelContentResult.Create(bytes, "Warehouse-" + request.Report + ".xlsx");
    }
}
