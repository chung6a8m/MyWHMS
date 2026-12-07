using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Adjustments.Endpoints;

[Route("Services/Adjustments/StockAdjustment/[action]")]
[ConnectionKey(typeof(StockAdjustmentRow)), ServiceAuthorize]
public sealed class StockAdjustmentEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly StockAdjustmentWorkflow workflow = new(context);
    private readonly StockAdjustmentTransport transport = new(context.Localizer);

    [HttpPost, AuthorizeList(typeof(StockAdjustmentRow))]
    public Task<ListResponse<StockAdjustmentRow>> List(IDbConnection connection, ListRequest request,
        CancellationToken cancellationToken) =>
        new StockAdjustmentListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(StockAdjustmentRow))]
    public StockAdjustmentDetails Retrieve(IUnitOfWork uow, StockAdjustmentRequest request)
    {
        var id = transport.PositiveId(request.Id);
        workflow.LockAuthorized(uow, id, WarehousePermissionKeys.View);
        return new StockAdjustmentReader(transport).Retrieve(uow, id);
    }

    [HttpPost, AuthorizeCreate(typeof(StockAdjustmentRow))]
    public StockAdjustmentResponse Create(IUnitOfWork uow, StockAdjustmentSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return Save(uow, request, null, null);
    }

    [HttpPost, AuthorizeUpdate(typeof(StockAdjustmentRow))]
    public StockAdjustmentResponse Update(IUnitOfWork uow, StockAdjustmentSaveRequest request) =>
        Save(uow, request, transport.PositiveId(request.Id), transport.PositiveId(request.Revision));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public StockAdjustmentResponse Confirm(IUnitOfWork uow, StockAdjustmentRequest request) =>
        Change(uow, request, StockAdjustmentAction.Confirm);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public StockAdjustmentResponse Cancel(IUnitOfWork uow, StockAdjustmentRequest request) =>
        Change(uow, request, StockAdjustmentAction.Cancel);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockAdjustmentResponse Post(IUnitOfWork uow, StockAdjustmentOperationRequest request) =>
        StockChange(uow, request, StockAdjustmentAction.Post);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockAdjustmentResponse Reverse(IUnitOfWork uow, StockAdjustmentOperationRequest request) =>
        StockChange(uow, request, StockAdjustmentAction.Reverse);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectPost(IUnitOfWork uow, StockAdjustmentOperationRequest request) =>
        Inspect(uow, request, StockAdjustmentAction.Post);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverse(IUnitOfWork uow, StockAdjustmentOperationRequest request) =>
        Inspect(uow, request, StockAdjustmentAction.Reverse);

    private StockAdjustmentResponse Save(IUnitOfWork uow, StockAdjustmentSaveRequest request, long? id, long? revision)
    {
        if (request.Kind is < (int)StockAdjustmentKind.Positive or > (int)StockAdjustmentKind.Scrap)
            throw transport.Invalid();

        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new StockAdjustmentDraftLine(
            line.WarehouseId, line.ProductId, line.UnitMeasureId, transport.ExactDecimal(line.Quantity),
            line.BaseUnitCost is null ? null : transport.ExactDecimal(line.BaseUnitCost))).ToArray() ?? [];
        return StockAdjustmentResponse.From(workflow.Save(uow, id, revision, (StockAdjustmentKind)request.Kind,
            transport.Date(request.DocumentDate), request.ScrapWarehouseId, request.Reason, lines));
    }

    private StockAdjustmentResponse Change(IUnitOfWork uow, StockAdjustmentRequest request, StockAdjustmentAction action) =>
        StockAdjustmentResponse.From(workflow.Change(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), action));

    private StockAdjustmentResponse StockChange(IUnitOfWork uow, StockAdjustmentOperationRequest request,
        StockAdjustmentAction action) => CommercialStockOperation.Execute(() => StockAdjustmentResponse.From(workflow.Change(
            uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), action, request.OperationId, request.Reason)));

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, StockAdjustmentOperationRequest request,
        StockAdjustmentAction action) => new()
    {
        Outcome = workflow.Inspect(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            action, request.OperationId, request.Reason)
    };
}
