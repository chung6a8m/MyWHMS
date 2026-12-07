namespace MyWHMS.Attachments;

[NestedLocalTexts(Prefix = "Site.Attachments.")]
public static class AttachmentUiTexts
{
    public static readonly LocalText Title = "Attachments";
    public static readonly LocalText OwnerKind = "Document type";
    public static readonly LocalText OwnerSearch = "Search by document number";
    public static readonly LocalText Find = "Search";
    public static readonly LocalText Owner = "Document";
    public static readonly LocalText SelectOwner = "Select a document to view its attachments.";
    public static readonly LocalText ChooseOwner = "Select a document";
    public static readonly LocalText NoOwners = "No documents match the search.";
    public static readonly LocalText Previous = "Previous";
    public static readonly LocalText Next = "Next";
    public static readonly LocalText File = "File";
    public static readonly LocalText Upload = "Upload";
    public static readonly LocalText MaximumSize = "PDF, PNG, JPEG, DOCX or XLSX. Maximum size 10 MiB.";
    public static readonly LocalText NothingAttached = "No files are attached to this document.";
    public static readonly LocalText Size = "Size (bytes)";
    public static readonly LocalText Uploaded = "Uploaded";
    public static readonly LocalText Download = "Download";
    public static readonly LocalText Remove = "Remove";
    public static readonly LocalText RemovePrompt = "Remove this attachment?";
    public static readonly LocalText Loading = "Loading…";
    public static readonly LocalText Uploading = "Uploading…";
    public static readonly LocalText LoadFailed = "Could not load the attachments.";
    public static readonly LocalText InvalidUpload = "Choose one supported file up to 10 MiB.";
    public static readonly LocalText UploadFailed = "Could not upload the attachment.";
    public static readonly LocalText RemoveFailed = "Could not remove the attachment.";
    public static readonly LocalText PurchaseOrder = "Purchase orders";
    public static readonly LocalText PurchaseReceipt = "Goods receipts";
    public static readonly LocalText SalesOrder = "Sales orders";
    public static readonly LocalText SalesDelivery = "Sales deliveries";
    public static readonly LocalText CommercialReturn = "Returns";
    public static readonly LocalText WarehouseTransfer = "Warehouse transfers";
    public static readonly LocalText StockAdjustment = "Adjustments and scrap";
    public static readonly LocalText StockCount = "Stock counts";
}
