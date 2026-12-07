namespace MyWHMS.StockCounts;

[NestedLocalTexts(Prefix = "Site.StockCounts.")]
public static class StockCountUiTexts
{
    public static readonly LocalText InvalidRequest = "Enter valid count fields and exact quantities and costs.";
    public static readonly LocalText DuplicateProduct = "Enter each product on one count line.";
    public static readonly LocalText DocumentUnavailable = "The stock count is unavailable.";
    public static readonly LocalText DraftLookupsUnavailable = "Could not load the draft fields. Reopen the stock count to edit.";
    public static readonly LocalText Count = "Stock Count";
    public static readonly LocalText Draft = "Draft";
    public static readonly LocalText Confirmed = "Confirmed";
    public static readonly LocalText Posted = "Posted";
    public static readonly LocalText Cancelled = "Cancelled";
    public static readonly LocalText Reversed = "Reversed";
    public static readonly LocalText PostedWithoutVariance = "This count posted with no stock movement.";
    public static readonly LocalText Warehouse = "Warehouse";
    public static readonly LocalText DocumentDate = "Count date";
    public static readonly LocalText Product = "Product";
    public static readonly LocalText Unit = "Unit";
    public static readonly LocalText CountedQuantity = "Counted quantity";
    public static readonly LocalText CountedBaseQuantity = "Count in base units";
    public static readonly LocalText ConversionFactor = "Conversion factor";
    public static readonly LocalText SystemQuantity = "System quantity";
    public static readonly LocalText SystemValue = "System stock value";
    public static readonly LocalText VarianceQuantity = "Variance quantity";
    public static readonly LocalText BaseUnitCost = "Base unit cost";
    public static readonly LocalText BaseUnitCostHint = "A base unit cost is required when system quantity is zero and counted quantity is positive. Zero is valid.";
    public static readonly LocalText AcquisitionAmount = "Frozen acquisition value";
    public static readonly LocalText PostedValue = "Posted value change";
    public static readonly LocalText ReversedQuantity = "Reversal quantity change";
    public static readonly LocalText ReversedValue = "Reversal value change";
    public static readonly LocalText SaveDraft = "Save draft";
    public static readonly LocalText Confirm = "Confirm";
    public static readonly LocalText Cancel = "Cancel count";
    public static readonly LocalText Post = "Post";
    public static readonly LocalText Reverse = "Reverse";
    public static readonly LocalText RetryPost = "Retry posting";
    public static readonly LocalText RetryReverse = "Retry reversal";
    public static readonly LocalText ReversalReason = "Reversal reason";
    public static readonly LocalText AddLine = "Add line";
    public static readonly LocalText RemoveLine = "Remove line";
    public static readonly LocalText SelectValue = "Select…";
    public static readonly LocalText Audit = "Count history";
    public static readonly LocalText Revision = "Revision";
    public static readonly LocalText Action = "Action";
    public static readonly LocalText Created = "Draft created";
    public static readonly LocalText Updated = "Draft updated";
    public static readonly LocalText Actor = "User";
    public static readonly LocalText TimeUtc = "Time (UTC)";
    public static readonly LocalText BusinessDate = "Posting business date";
    public static readonly LocalText OperationId = "Operation ID";
}
