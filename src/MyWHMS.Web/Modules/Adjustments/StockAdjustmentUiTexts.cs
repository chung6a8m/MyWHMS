namespace MyWHMS.Adjustments;

[NestedLocalTexts(Prefix = "Site.Adjustments.")]
public static class StockAdjustmentUiTexts
{
    public static readonly LocalText InvalidRequest = "Enter valid document fields and exact quantities and costs.";
    public static readonly LocalText DocumentUnavailable = "The stock document is unavailable.";
    public static readonly LocalText DraftLookupsUnavailable = "Could not load the draft fields. Reopen the document to edit.";
    public static readonly LocalText Adjustment = "Stock Adjustment";
    public static readonly LocalText Draft = "Draft";
    public static readonly LocalText Confirmed = "Confirmed";
    public static readonly LocalText Posted = "Posted";
    public static readonly LocalText Cancelled = "Cancelled";
    public static readonly LocalText Reversed = "Reversed";
    public static readonly LocalText Positive = "Positive adjustment";
    public static readonly LocalText Negative = "Negative adjustment";
    public static readonly LocalText Scrap = "Scrap";
    public static readonly LocalText Kind = "Document type";
    public static readonly LocalText Warehouse = "Warehouse";
    public static readonly LocalText ScrapWarehouse = "Scrap warehouse";
    public static readonly LocalText DocumentDate = "Document date";
    public static readonly LocalText Reason = "Reason";
    public static readonly LocalText DeficitReason = "A reason is required if posting creates or increases a deficit.";
    public static readonly LocalText Product = "Product";
    public static readonly LocalText Unit = "Unit";
    public static readonly LocalText Quantity = "Quantity";
    public static readonly LocalText BaseQuantity = "Base quantity";
    public static readonly LocalText ConversionFactor = "Conversion factor";
    public static readonly LocalText BaseUnitCost = "Base unit cost";
    public static readonly LocalText PostedQuantity = "Posted quantity change";
    public static readonly LocalText PostedValue = "Posted value change";
    public static readonly LocalText SettlementValue = "Deficit settlement value change";
    public static readonly LocalText ReversedQuantity = "Reversal quantity change";
    public static readonly LocalText ReversedValue = "Reversal value change";
    public static readonly LocalText SaveDraft = "Save draft";
    public static readonly LocalText Confirm = "Confirm";
    public static readonly LocalText Cancel = "Cancel document";
    public static readonly LocalText Post = "Post";
    public static readonly LocalText Reverse = "Reverse";
    public static readonly LocalText RetryPost = "Retry posting";
    public static readonly LocalText RetryReverse = "Retry reversal";
    public static readonly LocalText ReversalReason = "Reversal reason";
    public static readonly LocalText AddLine = "Add line";
    public static readonly LocalText RemoveLine = "Remove line";
    public static readonly LocalText SelectValue = "Select…";
    public static readonly LocalText Audit = "Document history";
    public static readonly LocalText Revision = "Revision";
    public static readonly LocalText Action = "Action";
    public static readonly LocalText Created = "Draft created";
    public static readonly LocalText Updated = "Draft updated";
    public static readonly LocalText Actor = "User";
    public static readonly LocalText TimeUtc = "Time (UTC)";
    public static readonly LocalText BusinessDate = "Posting business date";
    public static readonly LocalText OperationId = "Operation ID";
}
