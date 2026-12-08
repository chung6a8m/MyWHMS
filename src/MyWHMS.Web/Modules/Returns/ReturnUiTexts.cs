namespace MyWHMS.Returns;

[NestedLocalTexts(Prefix = "Site.Returns.")]
public static class ReturnUiTexts
{
    public static readonly LocalText Return = "Stock return";
    public static readonly LocalText Print = "Print or save as PDF";
    public static readonly LocalText Status = "Status";
    public static readonly LocalText ReversedPrintNote = "Original posting shown for reference. Its stock effects have been reversed.";
    public static readonly LocalText Kind = "Return type";
    public static readonly LocalText PurchaseReturn = "Purchase return";
    public static readonly LocalText SalesReturn = "Sales return";
    public static readonly LocalText Warehouse = "Warehouse";
    public static readonly LocalText Source = "Source document";
    public static readonly LocalText SearchSource = "Search source documents";
    public static readonly LocalText LoadingSources = "Loading source documents…";
    public static readonly LocalText SourcesUnavailable = "Could not load source documents.";
    public static readonly LocalText NoSources = "No matching source documents.";
    public static readonly LocalText PreviousSources = "Previous sources";
    public static readonly LocalText NextSources = "Next sources";
    public static readonly LocalText SourceLine = "Source line";
    public static readonly LocalText LoadingLines = "Loading source lines…";
    public static readonly LocalText LinesUnavailable = "Could not load source lines.";
    public static readonly LocalText NoLines = "No source lines are available.";
    public static readonly LocalText RetryLookup = "Reload";
    public static readonly LocalText DocumentDate = "Return date";
    public static readonly LocalText Product = "Product";
    public static readonly LocalText Unit = "Unit";
    public static readonly LocalText Quantity = "Return quantity";
    public static readonly LocalText BaseQuantity = "Quantity in base units";
    public static readonly LocalText PostedValue = "Posted value change";
    public static readonly LocalText Select = "Select…";
    public static readonly LocalText AddLine = "Add line";
    public static readonly LocalText RemoveLine = "Remove line";
    public static readonly LocalText SaveDraft = "Save draft";
    public static readonly LocalText Confirm = "Confirm";
    public static readonly LocalText Cancel = "Cancel return";
    public static readonly LocalText Post = "Post";
    public static readonly LocalText Reverse = "Reverse";
    public static readonly LocalText RetryPost = "Retry posting";
    public static readonly LocalText RetryReverse = "Retry reversal";
    public static readonly LocalText Reason = "Reversal reason";
    public static readonly LocalText Draft = "Draft";
    public static readonly LocalText Confirmed = "Confirmed";
    public static readonly LocalText Posted = "Posted";
    public static readonly LocalText Cancelled = "Cancelled";
    public static readonly LocalText Reversed = "Reversed";
    public static readonly LocalText InvalidRequest = "Choose a source and enter a valid return date and quantities.";
    public static readonly LocalText DuplicateLine = "Select each source line once.";
}
