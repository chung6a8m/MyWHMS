namespace MyWHMS.Sales;

[NestedLocalTexts(Prefix = "Site.Sales.")]
public static class SalesUiTexts
{
    public static readonly LocalText InvalidRequest = "Enter valid document fields and exact decimal values.";
    public static readonly LocalText DocumentUnavailable = "The document is unavailable.";
    public static readonly LocalText SalesOrder = "Sales Order";
    public static readonly LocalText Delivery = "Delivery";
    public static readonly LocalText Draft = "Draft";
    public static readonly LocalText Confirmed = "Confirmed";
    public static readonly LocalText PartiallyDelivered = "Partially delivered";
    public static readonly LocalText FullyDelivered = "Fully delivered";
    public static readonly LocalText Closed = "Closed";
    public static readonly LocalText Cancelled = "Cancelled";
    public static readonly LocalText Posted = "Posted";
    public static readonly LocalText Reversed = "Reversed";
    public static readonly LocalText Warehouse = "Warehouse";
    public static readonly LocalText Customer = "Customer";
    public static readonly LocalText OrderDate = "Order date";
    public static readonly LocalText DeliveryDate = "Delivery date";
    public static readonly LocalText Tax = "Tax";
    public static readonly LocalText NoTax = "No tax";
    public static readonly LocalText TaxRate = "Tax rate (%)";
    public static readonly LocalText Status = "Status";
    public static readonly LocalText Product = "Product";
    public static readonly LocalText OrderLine = "Order line";
    public static readonly LocalText Unit = "Unit";
    public static readonly LocalText BaseQuantity = "Base quantity";
    public static readonly LocalText Factor = "Conversion factor";
    public static readonly LocalText Quantity = "Quantity";
    public static readonly LocalText UnitPrice = "Unit price before tax";
    public static readonly LocalText LineAmount = "Line amount before tax";
    public static readonly LocalText DeliveredQuantity = "Delivered base quantity";
    public static readonly LocalText ReservedQuantity = "Remaining reserved quantity";
    public static readonly LocalText ReleasedQuantity = "Released quantity";
    public static readonly LocalText UnfulfilledQuantity = "Unfulfilled base quantity";
    public static readonly LocalText Subtotal = "Subtotal";
    public static readonly LocalText Total = "Total";
    public static readonly LocalText StockValue = "Posted stock value change";
    public static readonly LocalText UnitCost = "Warehouse unit cost";
    public static readonly LocalText CostAtPosting = "Delivery is valued at warehouse cost when it is posted.";
    public static readonly LocalText SaveDraft = "Save draft";
    public static readonly LocalText DraftSavedSuccessfully = "Draft saved successfully.";
    public static readonly LocalText Confirm = "Confirm";
    public static readonly LocalText Post = "Post";
    public static readonly LocalText Cancel = "Cancel document";
    public static readonly LocalText Close = "Close order";
    public static readonly LocalText Reverse = "Reverse";
    public static readonly LocalText RetryPost = "Retry posting";
    public static readonly LocalText RetryReverse = "Retry reversal";
    public static readonly LocalText ReversalReason = "Reversal reason";
    public static readonly LocalText UnresolvedDeliveries = "Cancel or post outstanding deliveries before ending the order.";
    public static readonly LocalText AddLine = "Add line";
    public static readonly LocalText RemoveLine = "Remove line";
    public static readonly LocalText SelectValue = "Select…";
}
