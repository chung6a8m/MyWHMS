namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("VendorContact")]
[DisplayText("Vendor Contact"), InstanceName("Vendor Contact")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class VendorContactRow : Row<VendorContactRow.RowFields>, IIdRow, INameRow
{
    const string jVendor = nameof(jVendor);

    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), Size(32), NotNull, QuickSearch, Insertable(false), Updatable(false)]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    [DisplayText("Job Title"), Size(120), NotNull]
    public string? JobTitle { get => fields.JobTitle[this]; set => fields.JobTitle[this] = value; }

    [DisplayText("Phone Number"), Size(40), NotNull]
    public string? PhoneNumber { get => fields.PhoneNumber[this]; set => fields.PhoneNumber[this] = value; }

    [DisplayText("Email Address"), Size(254), NotNull]
    public string? EmailAddress { get => fields.EmailAddress[this]; set => fields.EmailAddress[this] = value; }

    [DisplayText("Vendor"), ForeignKey("Vendor", "Id"), LeftJoin(jVendor), TextualField(nameof(VendorNumber))]
    [LookupEditor(typeof(VendorRow))]
    public int? VendorId { get => fields.VendorId[this]; set => fields.VendorId[this] = value; }

    [DisplayText("Vendor Number"), Expression($"{jVendor}.[Number]")]
    public string? VendorNumber { get => fields.VendorNumber[this]; set => fields.VendorNumber[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Number = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public StringField JobTitle = null!;
        public StringField PhoneNumber = null!;
        public StringField EmailAddress = null!;
        public Int32Field VendorId = null!;

        public StringField VendorNumber = null!;
    }
}
