using System.Globalization;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;
using Serenity.Reporting;

namespace MyWHMS.Reports.Endpoints;

[Route("Services/Reports/WarehouseDocumentExport/{kind}/[action]")]
[ConnectionKey("Default"), ServiceAuthorize(WarehousePermissionKeys.View)]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class WarehouseDocumentExportEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Export, Override = false)]
    public async Task<FileContentResult> ListExcel(IUnitOfWork uow, [FromRoute] string kind, ListRequest request,
        [FromServices] IExcelExporter exporter, CancellationToken cancellationToken)
    {
        var table = await new WarehouseDocumentWorkbook(context, uow).List(kind, request, cancellationToken);
        return Export(exporter, table, kind + "-Documents.xlsx");
    }

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Export, Override = false)]
    public FileContentResult DetailExcel(IUnitOfWork uow, [FromRoute] string kind, WarehouseDocumentExcelRequest request,
        [FromServices] IExcelExporter exporter)
    {
        if (!long.TryParse(request.Id, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0)
            throw Unavailable();

        DocumentExportTable? table;
        try
        {
            table = new WarehouseDocumentWorkbook(context, uow).Detail(kind, id, request.Revision);
        }
        catch (ValidationError error) when (error.ErrorCode is "DocumentUnavailable" or "InventoryDocumentNotFound" or
            "TransferNotFound" or "WarehouseScopeDenied")
        {
            throw Unavailable();
        }
        return Export(exporter, table ?? throw Unavailable(), kind + "-Lines.xlsx");
    }

    private FileContentResult Export(IExcelExporter exporter, DocumentExportTable table, string fileName)
    {
        if (table.Rows.Count > WarehouseDocumentWorkbook.RowLimit)
            throw WarehouseDocumentWorkbook.Limit(context.Localizer);

        var columns = table.Columns.Select((title, index) => new ReportColumn
        {
            Name = index.ToString(CultureInfo.InvariantCulture),
            Title = title.ToString(context.Localizer),
            DataType = typeof(string)
        }).ToArray();
        var rows = table.Rows.Select(row => columns.Select((column, index) => (column.Name!, Value: row[index]))
            .ToDictionary(cell => cell.Item1, cell => cell.Value)).ToArray();
        return ExcelContentResult.Create(exporter.Export(rows, columns), fileName);
    }

    private ValidationError Unavailable() => new("DocumentUnavailable",
        WarehouseDocumentExportTexts.Unavailable.ToString(context.Localizer));
}

public sealed class WarehouseDocumentExcelRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}
