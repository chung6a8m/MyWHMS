using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing.Endpoints;

[Route("Services/Purchasing/PurchaseOrder/[action]")]
[ConnectionKey(typeof(PurchaseOrderRow)), ServiceAuthorize]
public sealed class PurchaseOrderEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly PurchasingTransport transport = new(context.Localizer);
    private readonly PurchaseOrders purchase = new(context);

    [HttpPost, AuthorizeList(typeof(PurchaseOrderRow))]
    public Task<ListResponse<PurchaseOrderRow>> List(IDbConnection connection, ListRequest request, CancellationToken cancellationToken) =>
        new PurchaseOrderListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(PurchaseOrderRow))]
    public PurchaseOrderDetails Retrieve(IUnitOfWork uow, PurchasingDocumentRequest request) => new PurchasingDetails(context).Order(uow, request.Id);

    [HttpPost, AuthorizeCreate(typeof(PurchaseOrderRow))]
    public PurchasingDocumentResponse Create(IUnitOfWork uow, PurchaseOrderSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return PurchasingDocumentResponse.From(purchase.Save(uow, null, null, Draft(request)));
    }

    [HttpPost, AuthorizeUpdate(typeof(PurchaseOrderRow))]
    public PurchasingDocumentResponse Update(IUnitOfWork uow, PurchaseOrderSaveRequest request) => PurchasingDocumentResponse.From(
        purchase.Save(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), Draft(request)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public PurchasingDocumentResponse Confirm(IUnitOfWork uow, PurchasingDocumentRequest request) => PurchasingDocumentResponse.From(
        purchase.Confirm(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public PurchasingDocumentResponse Cancel(IUnitOfWork uow, PurchasingDocumentRequest request) => PurchasingDocumentResponse.From(
        purchase.Cancel(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Close)]
    public PurchasingDocumentResponse Close(IUnitOfWork uow, PurchasingDocumentRequest request) => PurchasingDocumentResponse.From(
        purchase.Close(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    private PurchaseOrderDraft Draft(PurchaseOrderSaveRequest request)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new PurchaseOrderDraftLine(
            transport.PositiveId(line.LineId), line.ProductId, line.UnitMeasureId, transport.Decimal19(line.Quantity),
            transport.Decimal19(line.UnitPrice))).ToArray() ?? [];
        return new(request.WarehouseId, request.VendorId, transport.Date(request.OrderDate), request.TaxId, lines);
    }
}

[Route("Services/Purchasing/PurchaseReceipt/[action]")]
[ConnectionKey(typeof(PurchaseReceiptRow)), ServiceAuthorize]
public sealed class PurchaseReceiptEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly PurchasingTransport transport = new(context.Localizer);
    private readonly PurchaseOrders purchase = new(context);

    [HttpPost, AuthorizeList(typeof(PurchaseReceiptRow))]
    public Task<ListResponse<PurchaseReceiptRow>> List(IDbConnection connection, ListRequest request, CancellationToken cancellationToken) =>
        new PurchaseReceiptListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(PurchaseReceiptRow))]
    public PurchaseReceiptDetails Retrieve(IUnitOfWork uow, PurchasingDocumentRequest request) => new PurchasingDetails(context).Receipt(uow, request.Id);

    [HttpPost, AuthorizeCreate(typeof(PurchaseReceiptRow))]
    public PurchaseReceiptCommandResponse Create(IUnitOfWork uow, PurchaseReceiptSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return PurchaseReceiptCommandResponse.From(purchase.SaveReceipt(uow, null, null, Draft(request)));
    }

    [HttpPost, AuthorizeUpdate(typeof(PurchaseReceiptRow))]
    public PurchaseReceiptCommandResponse Update(IUnitOfWork uow, PurchaseReceiptSaveRequest request) => PurchaseReceiptCommandResponse.From(
        purchase.SaveReceipt(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), Draft(request)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public PurchaseReceiptCommandResponse Confirm(IUnitOfWork uow, PurchasingDocumentRequest request) => PurchaseReceiptCommandResponse.From(
        purchase.ConfirmReceipt(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public PurchaseReceiptCommandResponse Cancel(IUnitOfWork uow, PurchasingDocumentRequest request) => PurchaseReceiptCommandResponse.From(
        purchase.CancelReceipt(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public PurchaseReceiptCommandResponse Post(IUnitOfWork uow, PurchaseReceiptOperationRequest request) => CommercialStockOperation.Execute(() =>
        PurchaseReceiptCommandResponse.From(purchase.PostReceipt(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), request.OperationId)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public PurchaseReceiptCommandResponse Reverse(IUnitOfWork uow, PurchaseReceiptOperationRequest request) => CommercialStockOperation.Execute(() =>
        PurchaseReceiptCommandResponse.From(purchase.ReverseReceipt(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason ?? "")));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectPost(IUnitOfWork uow, PurchaseReceiptOperationRequest request) =>
        Inspect(uow, request, reverse: false);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverse(IUnitOfWork uow, PurchaseReceiptOperationRequest request) =>
        Inspect(uow, request, reverse: true);

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, PurchaseReceiptOperationRequest request, bool reverse) =>
        new() { Outcome = purchase.InspectReceiptOperation(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason, reverse) };

    private PurchaseReceiptDraft Draft(PurchaseReceiptSaveRequest request)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new PurchaseReceiptDraftLine(
            transport.PositiveId(line.LineId), transport.PositiveId(line.PurchaseOrderLineId), line.UnitMeasureId,
            transport.Decimal19(line.Quantity))).ToArray() ?? [];
        return new(transport.PositiveId(request.PurchaseOrderId), transport.Date(request.DocumentDate), lines);
    }
}
