namespace MyWHMS.Common;

[NestedLocalTexts(Prefix = "Site.DatabaseCapability.")]
internal static class DatabaseCapabilityTexts
{
    public static readonly LocalText Unavailable = "This feature is not available in the PostgreSQL catalog stage.";
    public static readonly LocalText Catalogs = "PostgreSQL catalogs and settings are available according to your permissions. Warehouse access follows your assigned scope.";
}
