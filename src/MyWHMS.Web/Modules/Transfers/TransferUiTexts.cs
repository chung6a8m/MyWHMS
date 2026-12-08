namespace MyWHMS.Transfers;

[NestedLocalTexts(Prefix = "Site.Transfers.")]
public static class TransferUiTexts
{
    public static readonly LocalText InvalidRequest = "Enter valid transfer fields and exact quantities.";
    public static readonly LocalText DocumentUnavailable = "The transfer is unavailable.";
    public static readonly LocalText Transfer = "Warehouse Transfer";
    public static readonly LocalText Draft = "Draft";
    public static readonly LocalText Confirmed = "Confirmed";
    public static readonly LocalText Dispatched = "In transit";
    public static readonly LocalText Received = "Received";
    public static readonly LocalText Cancelled = "Cancelled";
    public static readonly LocalText Reversed = "Reversed";
    public static readonly LocalText SourceWarehouse = "Source warehouse";
    public static readonly LocalText DestinationWarehouse = "Destination warehouse";
    public static readonly LocalText DocumentDate = "Transfer date";
    public static readonly LocalText ReceiptDate = "Receipt date";
    public static readonly LocalText ReceiptDateOptional = "Receipt date (defaults to the business date)";
    public static readonly LocalText ReceiptHistory = "Receipt history";
    public static readonly LocalText ReceiptRevision = "Receipt revision";
    public static readonly LocalText PrintReceiptRevision = "Print receipt, revision {0}";
    public static readonly LocalText Product = "Product";
    public static readonly LocalText Unit = "Unit";
    public static readonly LocalText Quantity = "Quantity";
    public static readonly LocalText BaseQuantity = "Base quantity";
    public static readonly LocalText ConversionFactor = "Conversion factor";
    public static readonly LocalText DispatchedQuantity = "Dispatched quantity";
    public static readonly LocalText DispatchedValue = "Dispatched value";
    public static readonly LocalText TransitQuantity = "In-transit quantity";
    public static readonly LocalText TransitValue = "In-transit value";
    public static readonly LocalText ReceivedQuantity = "Received quantity";
    public static readonly LocalText ReceivedValue = "Received value";
    public static readonly LocalText SaveDraft = "Save draft";
    public static readonly LocalText Confirm = "Confirm";
    public static readonly LocalText Cancel = "Cancel transfer";
    public static readonly LocalText Dispatch = "Dispatch";
    public static readonly LocalText Receive = "Receive";
    public static readonly LocalText ReverseReceipt = "Reverse receipt";
    public static readonly LocalText ReverseDispatch = "Reverse dispatch";
    public static readonly LocalText RetryDispatch = "Retry dispatch";
    public static readonly LocalText RetryReceive = "Retry receipt";
    public static readonly LocalText RetryReverseReceipt = "Retry receipt reversal";
    public static readonly LocalText RetryReverseDispatch = "Retry dispatch reversal";
    public static readonly LocalText ReverseReceiptReason = "Receipt reversal reason";
    public static readonly LocalText ReverseDispatchReason = "Dispatch reversal reason";
    public static readonly LocalText AddLine = "Add line";
    public static readonly LocalText RemoveLine = "Remove line";
    public static readonly LocalText SelectValue = "Select…";
}
