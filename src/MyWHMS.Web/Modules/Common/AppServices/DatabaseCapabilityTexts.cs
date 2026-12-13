namespace MyWHMS.Common;

[NestedLocalTexts(Prefix = "Site.DatabaseCapability.")]
internal static class DatabaseCapabilityTexts
{
    public static readonly LocalText Unavailable = "This feature is not available in the PostgreSQL foundation yet.";
    public static readonly LocalText Foundation = "PostgreSQL foundation is ready. Account, role, language and permission management are available according to your permissions. Warehouse and business features will be enabled in later increments.";
}
