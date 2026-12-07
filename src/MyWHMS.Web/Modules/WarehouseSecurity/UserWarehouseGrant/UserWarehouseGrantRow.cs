namespace MyWHMS.WarehouseSecurity;

[ConnectionKey("Default"), Module("WarehouseSecurity"), TableName("UserWarehouseGrant")]
[DisplayText("Warehouse Scope Grants"), InstanceName("Warehouse Scope Grant")]
[ReadPermission(WarehousePermissionKeys.ManageScope)]
[ModifyPermission(WarehousePermissionKeys.ManageScope)]
public sealed class UserWarehouseGrantRow : Row<UserWarehouseGrantRow.RowFields>, IIdRow
{
    const string jUser = nameof(jUser);
    const string jWarehouse = nameof(jWarehouse);

    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("User"), NotNull, ForeignKey(typeof(Administration.UserRow)), LeftJoin(jUser), TextualField(nameof(Username))]
    [LookupEditor(typeof(ScopeUserLookup), Async = true)]
    public int? UserId { get => fields.UserId[this]; set => fields.UserId[this] = value; }

    [DisplayText("Warehouse"), ForeignKey(typeof(MasterData.WarehouseRow)), LeftJoin(jWarehouse), TextualField(nameof(WarehouseName))]
    [LookupEditor(typeof(ScopeWarehouseLookup), Async = true)]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("All Warehouses"), NotNull, DefaultValue(false)]
    public bool? AllWarehouses { get => fields.AllWarehouses[this]; set => fields.AllWarehouses[this] = value; }

    [DisplayText("Username"), Origin(jUser, nameof(Administration.UserRow.Username))]
    public string? Username { get => fields.Username[this]; set => fields.Username[this] = value; }

    [DisplayText("Warehouse"), Origin(jWarehouse, nameof(MasterData.WarehouseRow.Name))]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public Int32Field UserId = null!;
        public Int32Field WarehouseId = null!;
        public BooleanField AllWarehouses = null!;

        public StringField Username = null!;
        public StringField WarehouseName = null!;
    }
}
