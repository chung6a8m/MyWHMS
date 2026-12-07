namespace MyWHMS.Settings;

[NestedPermissionKeys]
[DisplayText("WHMS Settings")]
public static class SettingsPermissionKeys
{
    [DescriptionText("View WHMS settings")]
    public const string Read = "Settings:Read";

    [DescriptionText("Manage WHMS settings")]
    public const string Manage = "Settings:Manage";
}
