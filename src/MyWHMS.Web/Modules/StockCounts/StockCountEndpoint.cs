using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.StockCounts.Endpoints;

[Route("Services/StockCounts/StockCount/[action]")]
[ConnectionKey(typeof(StockCountRow)), ServiceAuthorize]
public sealed class StockCountEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly StockCountWorkflow workflow = new(context);
    private readonly StockCountTransport transport = new(context.Localizer);

    [HttpPost, AuthorizeList(typeof(StockCountRow))]
    public Task<ListResponse<StockCountRow>> List(IDbConnection connection, ListRequest request,
        CancellationToken cancellationToken) =>
        new StockCountListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(StockCountRow))]
    public StockCountDetails Retrieve(IUnitOfWork uow, StockCountRequest request)
    {
        var id = transport.PositiveId(request.Id);
        workflow.LockAuthorized(uow, id, WarehousePermissionKeys.View);
        return new StockCountReader(transport).Retrieve(uow, id);
    }

    [HttpPost, AuthorizeCreate(typeof(StockCountRow))]
    public StockCountResponse Create(IUnitOfWork uow, StockCountSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return Save(uow, request, null, null);
    }

    [HttpPost, AuthorizeUpdate(typeof(StockCountRow))]
    public StockCountResponse Update(IUnitOfWork uow, StockCountSaveRequest request) =>
        Save(uow, request, transport.PositiveId(request.Id), transport.PositiveId(request.Revision));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public StockCountResponse Confirm(IUnitOfWork uow, StockCountRequest request) => Change(uow, request, StockCountAction.Confirm);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public StockCountResponse Cancel(IUnitOfWork uow, StockCountRequest request) => Change(uow, request, StockCountAction.Cancel);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockCountResponse Post(IUnitOfWork uow, StockCountOperationRequest request) => StockChange(uow, request, StockCountAction.Post);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockCountResponse Reverse(IUnitOfWork uow, StockCountOperationRequest request) => StockChange(uow, request, StockCountAction.Reverse);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectPost(IUnitOfWork uow, StockCountOperationRequest request) =>
        Inspect(uow, request, StockCountAction.Post);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverse(IUnitOfWork uow, StockCountOperationRequest request) =>
        Inspect(uow, request, StockCountAction.Reverse);

    private StockCountResponse Save(IUnitOfWork uow, StockCountSaveRequest request, long? id, long? revision)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new StockCountDraftLine(
            line.ProductId, line.UnitMeasureId, transport.ExactDecimal(line.CountedQuantity),
            line.BaseUnitCost is null ? null : transport.ExactDecimal(line.BaseUnitCost))).ToArray() ?? [];
        return StockCountResponse.From(workflow.Save(uow, id, revision, request.WarehouseId, transport.Date(request.DocumentDate), lines));
    }

    private StockCountResponse Change(IUnitOfWork uow, StockCountRequest request, StockCountAction action) =>
        StockCountResponse.From(workflow.Change(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), action));

    private StockCountResponse StockChange(IUnitOfWork uow, StockCountOperationRequest request,
        StockCountAction action) => CommercialStockOperation.Execute(() => StockCountResponse.From(workflow.Change(
            uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), action, request.OperationId, request.Reason)));

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, StockCountOperationRequest request, StockCountAction action) => new()
    {
        Outcome = workflow.Inspect(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            action, request.OperationId, request.Reason)
    };
}
