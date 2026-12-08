using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Transfers.Endpoints;

[Route("Services/Transfers/WarehouseTransfer/[action]")]
[ConnectionKey(typeof(WarehouseTransferRow)), ServiceAuthorize]
public sealed class WarehouseTransferEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly TransferWorkflow workflow = new(context);
    private readonly TransferTransport transport = new(context.Localizer);

    [HttpPost, AuthorizeList(typeof(WarehouseTransferRow))]
    public Task<ListResponse<WarehouseTransferRow>> List(IDbConnection connection, ListRequest request,
        CancellationToken cancellationToken) =>
        new WarehouseTransferListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(WarehouseTransferRow))]
    public WarehouseTransferDetails Retrieve(IUnitOfWork uow, WarehouseTransferRequest request)
    {
        var id = transport.PositiveId(request.Id);
        workflow.LockAuthorized(uow, id, WarehousePermissionKeys.View);
        return new WarehouseTransferReader(new WarehouseScope(context), transport).Retrieve(uow, id,
            includeReceiptHistory: context.Permissions.HasPermission(WarehousePermissionKeys.Export));
    }

    [HttpPost, AuthorizeCreate(typeof(WarehouseTransferRow))]
    public WarehouseTransferResponse Create(IUnitOfWork uow, WarehouseTransferSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return Save(uow, request, null, null);
    }

    [HttpPost, AuthorizeUpdate(typeof(WarehouseTransferRow))]
    public WarehouseTransferResponse Update(IUnitOfWork uow, WarehouseTransferSaveRequest request) =>
        Save(uow, request, transport.PositiveId(request.Id), transport.PositiveId(request.Revision));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public WarehouseTransferResponse Confirm(IUnitOfWork uow, WarehouseTransferRequest request) =>
        Change(uow, request, TransferAction.Confirm);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public WarehouseTransferResponse Cancel(IUnitOfWork uow, WarehouseTransferRequest request) =>
        Change(uow, request, TransferAction.Cancel);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public WarehouseTransferResponse Dispatch(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        StockChange(uow, request, TransferAction.Dispatch);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public WarehouseTransferResponse Receive(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        StockChange(uow, request, TransferAction.Receive);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public WarehouseTransferResponse ReverseReceipt(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        StockChange(uow, request, TransferAction.ReverseReceipt);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public WarehouseTransferResponse ReverseDispatch(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        StockChange(uow, request, TransferAction.ReverseDispatch);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectDispatch(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        Inspect(uow, request, TransferAction.Dispatch);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectReceive(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        Inspect(uow, request, TransferAction.Receive);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverseReceipt(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        Inspect(uow, request, TransferAction.ReverseReceipt);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverseDispatch(IUnitOfWork uow, WarehouseTransferOperationRequest request) =>
        Inspect(uow, request, TransferAction.ReverseDispatch);

    private WarehouseTransferResponse Save(IUnitOfWork uow, WarehouseTransferSaveRequest request, long? id, long? revision)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new TransferDraftLine(
            line.ProductId, line.UnitMeasureId, transport.Quantity(line.Quantity))).ToArray() ?? [];
        return WarehouseTransferResponse.From(workflow.Save(uow, id, revision, request.SourceWarehouseId,
            request.DestinationWarehouseId, transport.Date(request.DocumentDate), lines));
    }

    private WarehouseTransferResponse Change(IUnitOfWork uow, WarehouseTransferRequest request, TransferAction action) =>
        WarehouseTransferResponse.From(workflow.Change(uow, transport.PositiveId(request.Id),
            transport.PositiveId(request.Revision), action));

    private WarehouseTransferResponse StockChange(IUnitOfWork uow, WarehouseTransferOperationRequest request,
        TransferAction action) => CommercialStockOperation.Execute(() => WarehouseTransferResponse.From(workflow.Change(
            uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), action, request.OperationId,
            request.Reason, ReceiptDate(request))));

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, WarehouseTransferOperationRequest request,
        TransferAction action) => new()
    {
        Outcome = workflow.Inspect(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            action, request.OperationId, request.Reason, ReceiptDate(request))
    };

    private DateOnly? ReceiptDate(WarehouseTransferOperationRequest request) =>
        request.ReceiptDate is null ? null : transport.Date(request.ReceiptDate);
}
