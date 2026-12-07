namespace MyWHMS.Sales;

public enum SalesOrderState : byte
{
    Draft = 1,
    Confirmed = 2,
    Closed = 3,
    Cancelled = 4
}

public sealed record SalesOrderDraft(int WarehouseId, int CustomerId, DateOnly OrderDate, int? TaxId,
    IReadOnlyList<SalesOrderDraftLine> Lines);

public sealed record SalesOrderDraftLine(long LineId, int ProductId, int UnitMeasureId, decimal Quantity, decimal? UnitPrice);

public sealed record SalesOrderResult(long Id, long Revision, SalesOrderState State, long? ReservationOrderId = null);

public sealed record SalesDeliveryDraft(long SalesOrderId, DateOnly DocumentDate, IReadOnlyList<SalesDeliveryDraftLine> Lines);

public sealed record SalesDeliveryDraftLine(long LineId, long SalesOrderLineId, int UnitMeasureId, decimal Quantity);

[NestedLocalTexts(Prefix = "WHMS.Sales.")]
internal static class SalesValidation
{
    public static readonly LocalText InvalidSalesOrder = "Enter a valid sales order with a warehouse, customer, date and priced lines.";
    public static readonly LocalText SalesOrderNotFound = "The sales order is unavailable.";
    public static readonly LocalText SalesOrderRevisionConflict = "The sales order changed. Reload it before retrying the command.";
    public static readonly LocalText SalesOrderTransitionInvalid = "This action is unavailable in the current sales order state.";
    public static readonly LocalText SalesOrderPendingDeliveries = "Cancel the draft and confirmed deliveries before ending the sales order.";
    public static readonly LocalText InvalidSalesDelivery = "Enter a valid delivery with one line per sales order line.";
    public static readonly LocalText SalesCurrencyMismatch = "The confirmed sales order currency differs from the current company currency.";
    public static readonly LocalText SalesAmountOverflow = "The sales amount exceeds the supported range.";
}
