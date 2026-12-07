namespace MyWHMS.MasterData;

[NestedPermissionKeys]
[DisplayText("Master Data")]
public static class MasterDataPermissionKeys
{
    [DescriptionText("View master data")]
    public const string Read = "MasterData:Read";

    [DescriptionText("Manage master data")]
    public const string Manage = "MasterData:Manage";
}
