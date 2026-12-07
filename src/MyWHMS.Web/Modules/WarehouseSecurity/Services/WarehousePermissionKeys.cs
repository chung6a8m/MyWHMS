namespace MyWHMS.WarehouseSecurity;

[NestedPermissionKeys]
[DisplayText("Warehouse Operations")]
public static class WarehousePermissionKeys
{
    [DescriptionText("View warehouse records")]
    public const string View = "Warehouse:View";

    [DescriptionText("Create warehouse records")]
    public const string Create = "Warehouse:Create";

    [DescriptionText("Update warehouse records")]
    public const string Update = "Warehouse:Update";

    [DescriptionText("Delete warehouse records")]
    public const string Delete = "Warehouse:Delete";

    [DescriptionText("Confirm warehouse documents")]
    public const string Confirm = "Warehouse:Confirm";

    [DescriptionText("Post warehouse documents")]
    public const string Post = "Warehouse:Post";

    [DescriptionText("Post authorized negative inventory adjustments")]
    public const string PostNegativeStock = "Warehouse:PostNegativeStock";

    [DescriptionText("Manage negative inventory policy")]
    public const string ManageNegativeStock = "Warehouse:ManageNegativeStock";

    [DescriptionText("Cancel warehouse documents")]
    public const string Cancel = "Warehouse:Cancel";

    [DescriptionText("Close warehouse documents")]
    public const string Close = "Warehouse:Close";

    [DescriptionText("Reverse warehouse documents")]
    public const string Reverse = "Warehouse:Reverse";

    [DescriptionText("Export warehouse records")]
    public const string Export = "Warehouse:Export";

    [DescriptionText("Manage user warehouse scope")]
    public const string ManageScope = "Warehouse:ManageScope";
}
