using System.Data;
using MyWHMS.Common;
using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales.Endpoints;

[Route("Services/Sales/SalesOrder/[action]")]
[ConnectionKey(typeof(SalesOrderRow)), ServiceAuthorize]
public sealed class SalesOrderEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly SalesTransport transport = new(context.Localizer);
    private readonly SalesOrders sales = new(context);

    [HttpPost, AuthorizeList(typeof(SalesOrderRow))]
    public Task<ListResponse<SalesOrderRow>> List(IDbConnection connection, ListRequest request, CancellationToken cancellationToken) =>
        new SalesOrderListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(SalesOrderRow))]
    public SalesOrderDetails Retrieve(IUnitOfWork uow, SalesDocumentRequest request) => new SalesDetails(context).Order(uow, request.Id);

    [HttpPost, AuthorizeCreate(typeof(SalesOrderRow))]
    public SalesDocumentResponse Create(IUnitOfWork uow, SalesOrderSaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return SalesDocumentResponse.From(sales.Save(uow, null, null, Draft(request)));
    }

    [HttpPost, AuthorizeUpdate(typeof(SalesOrderRow))]
    public SalesDocumentResponse Update(IUnitOfWork uow, SalesOrderSaveRequest request) => SalesDocumentResponse.From(
        sales.Save(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), Draft(request)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public SalesDocumentResponse Confirm(IUnitOfWork uow, SalesDocumentRequest request) => SalesDocumentResponse.From(
        sales.Confirm(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public SalesDocumentResponse Cancel(IUnitOfWork uow, SalesDocumentRequest request) => SalesDocumentResponse.From(
        sales.Cancel(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Close)]
    public SalesDocumentResponse Close(IUnitOfWork uow, SalesDocumentRequest request) => SalesDocumentResponse.From(
        sales.Close(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    private SalesOrderDraft Draft(SalesOrderSaveRequest request)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new SalesOrderDraftLine(
            transport.PositiveId(line.LineId), line.ProductId, line.UnitMeasureId, transport.Decimal19(line.Quantity),
            transport.Decimal19(line.UnitPrice))).ToArray() ?? [];
        return new(request.WarehouseId, request.CustomerId, transport.Date(request.OrderDate), request.TaxId, lines);
    }
}

[Route("Services/Sales/SalesDelivery/[action]")]
[ConnectionKey(typeof(SalesDeliveryRow)), ServiceAuthorize]
public sealed class SalesDeliveryEndpoint(IRequestContext context) : BusinessServiceEndpoint
{
    private readonly SalesTransport transport = new(context.Localizer);
    private readonly SalesOrders sales = new(context);

    [HttpPost, AuthorizeList(typeof(SalesDeliveryRow))]
    public Task<ListResponse<SalesDeliveryRow>> List(IDbConnection connection, ListRequest request, CancellationToken cancellationToken) =>
        new SalesDeliveryListHandler(context, new WarehouseScope(context)).ListAsync(connection, request, cancellationToken);

    [HttpPost, AuthorizeRetrieve(typeof(SalesDeliveryRow))]
    public SalesDeliveryDetails Retrieve(IUnitOfWork uow, SalesDocumentRequest request) => new SalesDetails(context).Delivery(uow, request.Id);

    [HttpPost, AuthorizeCreate(typeof(SalesDeliveryRow))]
    public SalesDeliveryCommandResponse Create(IUnitOfWork uow, SalesDeliverySaveRequest request)
    {
        if (request.Id is not null || request.Revision is not null)
            throw transport.Invalid();
        return SalesDeliveryCommandResponse.From(sales.SaveDelivery(uow, null, null, Draft(request)));
    }

    [HttpPost, AuthorizeUpdate(typeof(SalesDeliveryRow))]
    public SalesDeliveryCommandResponse Update(IUnitOfWork uow, SalesDeliverySaveRequest request) => SalesDeliveryCommandResponse.From(
        sales.SaveDelivery(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), Draft(request)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Confirm)]
    public SalesDeliveryCommandResponse Confirm(IUnitOfWork uow, SalesDocumentRequest request) => SalesDeliveryCommandResponse.From(
        sales.ConfirmDelivery(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Cancel)]
    public SalesDeliveryCommandResponse Cancel(IUnitOfWork uow, SalesDocumentRequest request) => SalesDeliveryCommandResponse.From(
        sales.CancelDelivery(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public SalesDeliveryCommandResponse Post(IUnitOfWork uow, SalesDeliveryOperationRequest request) => CommercialStockOperation.Execute(() =>
        SalesDeliveryCommandResponse.From(sales.PostDelivery(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision), request.OperationId)));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public SalesDeliveryCommandResponse Reverse(IUnitOfWork uow, SalesDeliveryOperationRequest request) => CommercialStockOperation.Execute(() =>
        SalesDeliveryCommandResponse.From(sales.ReverseDelivery(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason ?? "")));

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Post)]
    public StockOperationStatusResponse InspectPost(IUnitOfWork uow, SalesDeliveryOperationRequest request) =>
        Inspect(uow, request, reverse: false);

    [HttpPost, ServiceAuthorize(WarehousePermissionKeys.Reverse)]
    public StockOperationStatusResponse InspectReverse(IUnitOfWork uow, SalesDeliveryOperationRequest request) =>
        Inspect(uow, request, reverse: true);

    private StockOperationStatusResponse Inspect(IUnitOfWork uow, SalesDeliveryOperationRequest request, bool reverse) =>
        new() { Outcome = sales.InspectDeliveryOperation(uow, transport.PositiveId(request.Id), transport.PositiveId(request.Revision),
            request.OperationId, request.Reason, reverse) };

    private SalesDeliveryDraft Draft(SalesDeliverySaveRequest request)
    {
        var lines = request.Lines?.Select(line => line is null ? throw transport.Invalid() : new SalesDeliveryDraftLine(
            transport.PositiveId(line.LineId), transport.PositiveId(line.SalesOrderLineId), line.UnitMeasureId,
            transport.Decimal19(line.Quantity))).ToArray() ?? [];
        return new(transport.PositiveId(request.SalesOrderId), transport.Date(request.DocumentDate), lines);
    }
}
