using MyWHMS.WarehouseSecurity;
using Serenity.Reporting;
using System.Data;
using System.Globalization;
using MyWHMS.Common;
using MyRow = MyWHMS.MasterData.WarehouseRow;

namespace MyWHMS.MasterData.Endpoints;

[Route("Services/MasterData/Warehouse/[action]")]
[ConnectionKey(typeof(MyRow)), ServiceAuthorize(typeof(MyRow))]
public class WarehouseEndpoint : BusinessServiceEndpoint
{
    [HttpPost, AuthorizeCreate(typeof(MyRow))]
    public Task<SaveResponse> Create(IUnitOfWork uow, SaveRequest<MyRow> request,
        [FromServices] IWarehouseSaveHandler handler, CancellationToken cancellationToken = default)
    {
        return handler.CreateAsync(uow, request, cancellationToken);
    }

    [HttpPost, AuthorizeUpdate(typeof(MyRow))]
    public Task<SaveResponse> Update(IUnitOfWork uow, SaveRequest<MyRow> request,
        [FromServices] IWarehouseSaveHandler handler, CancellationToken cancellationToken = default)
    {
        return handler.UpdateAsync(uow, request, cancellationToken);
    }

    [HttpPost, AuthorizeDelete(typeof(MyRow))]
    public Task<DeleteResponse> Delete(IUnitOfWork uow, DeleteRequest request,
        [FromServices] IWarehouseDeleteHandler handler, CancellationToken cancellationToken = default)
    {
        return handler.DeleteAsync(uow, request, cancellationToken);
    }

    [HttpPost, AuthorizeRetrieve(typeof(MyRow))]
    public Task<RetrieveResponse<MyRow>> Retrieve(IDbConnection connection, RetrieveRequest request,
        [FromServices] IWarehouseRetrieveHandler handler, CancellationToken cancellationToken = default)
    {
        return handler.RetrieveAsync(connection, request, cancellationToken);
    }

    [HttpPost, AuthorizeList(typeof(MyRow))]
    public Task<ListResponse<MyRow>> List(IDbConnection connection, ListRequest request,
        [FromServices] IWarehouseListHandler handler, CancellationToken cancellationToken = default)
    {
        return handler.ListAsync(connection, request, cancellationToken);
    }

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Export, Override = false)]
    public async Task<FileContentResult> ListExcel(IDbConnection connection, ListRequest request,
        [FromServices] IWarehouseListHandler handler,
        [FromServices] IExcelExporter exporter, CancellationToken cancellationToken = default)
    {
        var data = (await List(connection, request, handler, cancellationToken)).Entities;
        var bytes = exporter.Export(data, typeof(Columns.WarehouseColumns), request.ExportColumns);
        return ExcelContentResult.Create(bytes, "WarehouseList_" +
            DateTime.UtcNow.ToString("yyyyMMdd_HHmmss", CultureInfo.InvariantCulture) + ".xlsx");
    }

    [HttpPost, AuthorizeList(typeof(MyRow))]
    public async Task<WarehouseSummaryResponse> Summary(IDbConnection connection,
        [FromServices] IWarehouseListHandler handler, CancellationToken cancellationToken = default)
    {
        var result = await handler.ListAsync(connection, new ListRequest
        {
            Take = 1,
            ExcludeTotalCount = false,
            ColumnSelection = ColumnSelection.Lookup
        }, cancellationToken);

        return new WarehouseSummaryResponse { TotalCount = result.TotalCount };
    }
}

public sealed class WarehouseSummaryResponse : ServiceResponse
{
    public int TotalCount { get; set; }
}
