using MyWHMS.Inventory;

namespace MyWHMS.Purchasing;

public enum PurchaseOrderState : byte
{
    Draft = 1,
    Confirmed = 2,
    Closed = 3,
    Cancelled = 4
}

public sealed record PurchaseOrderDraft(int WarehouseId, int VendorId, DateOnly OrderDate, int? TaxId,
    IReadOnlyList<PurchaseOrderDraftLine> Lines);

public sealed record PurchaseOrderDraftLine(long LineId, int ProductId, int UnitMeasureId, decimal Quantity, decimal? UnitPrice);

public sealed record PurchaseOrderResult(long Id, long Revision, PurchaseOrderState State);

public sealed record PurchaseReceiptDraft(long PurchaseOrderId, DateOnly DocumentDate, IReadOnlyList<PurchaseReceiptDraftLine> Lines);

public sealed record PurchaseReceiptDraftLine(long LineId, long PurchaseOrderLineId, int UnitMeasureId, decimal Quantity);

public sealed record PurchaseReceiptResult(long Id, long Revision, InventoryDocumentState State, Guid? OperationId,
    bool Replayed, IReadOnlyList<PurchaseReceiptAmount> Amounts);

public sealed record PurchaseReceiptAmount(long LineId, decimal Amount);

[NestedLocalTexts(Prefix = "WHMS.Purchasing.")]
internal static class PurchaseValidation
{
    public static readonly LocalText InvalidPurchaseOrder = "Enter a valid purchase order with a warehouse, vendor, date and priced lines.";
    public static readonly LocalText PurchaseOrderNotFound = "The purchase order is unavailable.";
    public static readonly LocalText PurchaseOrderRevisionConflict = "The purchase order changed. Reload it before retrying the command.";
    public static readonly LocalText PurchaseOrderTransitionInvalid = "This action is unavailable in the current purchase order state or fulfillment.";
    public static readonly LocalText PurchaseOrderPendingReceipts = "Cancel or post the draft and confirmed receipts before ending the order.";
    public static readonly LocalText InvalidPurchaseReceipt = "Enter a valid receipt with one line per purchase order line.";
    public static readonly LocalText PurchaseQuantityExceeded = "The received quantity exceeds the remaining order quantity.";
    public static readonly LocalText PurchaseReceiptReversalOrder = "Reverse the latest effective receipt for each affected order line first.";
    public static readonly LocalText PurchaseCurrencyMismatch = "The confirmed purchase order currency differs from the current company currency.";
    public static readonly LocalText PurchaseAmountOverflow = "The purchase amount exceeds the supported range or conflicts with the confirmed order amount.";
}
