using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Returns.Endpoints;

[Route("Services/Returns/CommercialReturn/[action]")]
[ConnectionKey(typeof(CommercialReturnRow)), ServiceAuthorize]
public sealed class CommercialReturnEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly CommercialReturns returns = new(context);
    private readonly CommercialReturnReader reader = new(context);
    private readonly ReturnTransport transport = new(context.Localizer);

    [HttpPost, AuthorizeList(typeof(CommercialReturnRow))]
    public Task<ListResponse<CommercialReturnRow>> List(IDbConnection connection, ListRequest request, CancellationToken cancellationToken) =>
        new CommercialReturnListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(CommercialReturnRow))]
    public CommercialReturnDetails Retrieve(IUnitOfWork uow, CommercialReturnRequest request) => reader.Retrieve(uow, request.Id);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.View)]
    public Task<ListResponse<CommercialReturnSourceView>> SourceList(IDbConnection connection,
        CommercialReturnSourceListRequest request, CancellationToken cancellationToken) => reader.Sources(connection, request, cancellationToken);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.View)]
    public ListResponse<CommercialReturnSourceLineView> SourceLines(IUnitOfWork uow, CommercialReturnSourceRequest request) =>
        reader.SourceLines(uow, request);

    [HttpPost, AuthorizeCreate(typeof(CommercialReturnRow))]
    public CommercialReturnResponse Create(IUnitOfWork uow, CommercialReturnSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return CommercialReturnResponse.From(returns.Save(uow, null, null, Draft(request)));
    }

    [HttpPost, AuthorizeUpdate(typeof(CommercialReturnRow))]
    public CommercialReturnResponse Update(IUnitOfWork uow, CommercialReturnSaveRequest request) => CommercialReturnResponse.From(
        returns.Save(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), Draft(request)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public CommercialReturnResponse Confirm(IUnitOfWork uow, CommercialReturnRequest request) => CommercialReturnResponse.From(
        returns.Confirm(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public CommercialReturnResponse Cancel(IUnitOfWork uow, CommercialReturnRequest request) => CommercialReturnResponse.From(
        returns.Cancel(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public CommercialReturnResponse Post(IUnitOfWork uow, CommercialReturnOperationRequest request) => CommercialStockOperation.Execute(() =>
        CommercialReturnResponse.From(returns.Post(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), request.OperationId)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public CommercialReturnResponse Reverse(IUnitOfWork uow, CommercialReturnOperationRequest request) => CommercialStockOperation.Execute(() =>
        CommercialReturnResponse.From(returns.Reverse(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason ?? "")));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectPost(IUnitOfWork uow, CommercialReturnOperationRequest request) => Inspect(uow, request, reverse: false);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverse(IUnitOfWork uow, CommercialReturnOperationRequest request) => Inspect(uow, request, reverse: true);

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, CommercialReturnOperationRequest request, bool reverse) =>
        new() { Outcome = returns.Inspect(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason, reverse) };

    private CommercialReturnDraft Draft(CommercialReturnSaveRequest request)
    {
        if (!CommercialReturns.IsReturnKind(request.Kind))
            throw transport.Invalid();
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new CommercialReturnDraftLine(
            transport.PositiveId(line.SourceLineId), line.UnitMeasureId, transport.ExactQuantity(line.Quantity))).ToArray() ?? [];
        return new(request.Kind!, transport.PositiveId(request.SourceId), transport.Date(request.DocumentDate), lines);
    }
}
