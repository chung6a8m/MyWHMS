namespace MyWHMS.Reports;

[NestedLocalTexts(Prefix = "Site.WarehouseDocumentExport.")]
public static class WarehouseDocumentExportTexts
{
    public static readonly LocalText ExportList = "Export documents XLSX";
    public static readonly LocalText ExportLines = "Export saved lines XLSX";
    public static readonly LocalText ExportReceiptLines = "Export receipt XLSX";
    public static readonly LocalText ExportReceiptRevision = "Export receipt, revision {0}";
    public static readonly LocalText DocumentId = "Document ID";
    public static readonly LocalText SourceId = "Source ID";
    public static readonly LocalText SourceNumber = "Source document";
    public static readonly LocalText LineId = "Line ID";
    public static readonly LocalText Revision = "Revision";
    public static readonly LocalText BaseUnit = "Base unit";
    public static readonly LocalText HasVariance = "Has variance";
    public static readonly LocalText Yes = "Yes";
    public static readonly LocalText No = "No";
    public static readonly LocalText Limit = "The workbook exceeds 10,000 rows. Narrow the list filters before exporting.";
    public static readonly LocalText Unavailable = "The document output is unavailable.";
}
