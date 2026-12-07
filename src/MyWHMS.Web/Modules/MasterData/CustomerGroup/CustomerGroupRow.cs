namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("CustomerGroup")]
[DisplayText("Customer Group"), InstanceName("Customer Group")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class CustomerGroupRow : Row<CustomerGroupRow.RowFields>, IIdRow, INameRow
{
    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Name = null!;
        public StringField Description = null!;

    }
}
