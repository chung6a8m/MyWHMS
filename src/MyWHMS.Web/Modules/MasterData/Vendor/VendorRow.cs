namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("Vendor")]
[DisplayText("Vendor"), InstanceName("Vendor")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class VendorRow : Row<VendorRow.RowFields>, IIdRow, INameRow
{
    const string jVendorGroup = nameof(jVendorGroup);
    const string jVendorCategory = nameof(jVendorCategory);

    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), Size(32), NotNull, QuickSearch, Insertable(false), Updatable(false)]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    [DisplayText("Street"), Size(250), NotNull]
    public string? Street { get => fields.Street[this]; set => fields.Street[this] = value; }

    [DisplayText("City"), Size(100), NotNull]
    public string? City { get => fields.City[this]; set => fields.City[this] = value; }

    [DisplayText("State"), Size(100), NotNull]
    public string? State { get => fields.State[this]; set => fields.State[this] = value; }

    [DisplayText("Zip Code"), Size(30), NotNull]
    public string? ZipCode { get => fields.ZipCode[this]; set => fields.ZipCode[this] = value; }

    [DisplayText("Country"), Size(100)]
    public string? Country { get => fields.Country[this]; set => fields.Country[this] = value; }

    [DisplayText("Phone Number"), Size(40), NotNull]
    public string? PhoneNumber { get => fields.PhoneNumber[this]; set => fields.PhoneNumber[this] = value; }

    [DisplayText("Fax Number"), Size(40)]
    public string? FaxNumber { get => fields.FaxNumber[this]; set => fields.FaxNumber[this] = value; }

    [DisplayText("Email Address"), Size(254), NotNull]
    public string? EmailAddress { get => fields.EmailAddress[this]; set => fields.EmailAddress[this] = value; }

    [DisplayText("Website"), Size(254)]
    public string? Website { get => fields.Website[this]; set => fields.Website[this] = value; }

    [DisplayText("Whats App"), Size(254)]
    public string? WhatsApp { get => fields.WhatsApp[this]; set => fields.WhatsApp[this] = value; }

    [DisplayText("Linked In"), Size(254)]
    public string? LinkedIn { get => fields.LinkedIn[this]; set => fields.LinkedIn[this] = value; }

    [DisplayText("Facebook"), Size(254)]
    public string? Facebook { get => fields.Facebook[this]; set => fields.Facebook[this] = value; }

    [DisplayText("Instagram"), Size(254)]
    public string? Instagram { get => fields.Instagram[this]; set => fields.Instagram[this] = value; }

    [DisplayText("Twitter X"), Size(254)]
    public string? TwitterX { get => fields.TwitterX[this]; set => fields.TwitterX[this] = value; }

    [DisplayText("Tik Tok"), Size(254)]
    public string? TikTok { get => fields.TikTok[this]; set => fields.TikTok[this] = value; }

    [DisplayText("Vendor Group"), NotNull, ForeignKey("VendorGroup", "Id"), LeftJoin(jVendorGroup), TextualField(nameof(VendorGroupName))]
    [LookupEditor(typeof(VendorGroupRow))]
    public int? VendorGroupId { get => fields.VendorGroupId[this]; set => fields.VendorGroupId[this] = value; }

    [DisplayText("Vendor Category"), NotNull, ForeignKey("VendorCategory", "Id"), LeftJoin(jVendorCategory)]
    [TextualField(nameof(VendorCategoryName))]
    [LookupEditor(typeof(VendorCategoryRow))]
    public int? VendorCategoryId { get => fields.VendorCategoryId[this]; set => fields.VendorCategoryId[this] = value; }

    [DisplayText("Vendor Group Name"), Expression($"{jVendorGroup}.[Name]")]
    public string? VendorGroupName { get => fields.VendorGroupName[this]; set => fields.VendorGroupName[this] = value; }

    [DisplayText("Vendor Category Name"), Expression($"{jVendorCategory}.[Name]")]
    public string? VendorCategoryName { get => fields.VendorCategoryName[this]; set => fields.VendorCategoryName[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Number = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public StringField Street = null!;
        public StringField City = null!;
        public StringField State = null!;
        public StringField ZipCode = null!;
        public StringField Country = null!;
        public StringField PhoneNumber = null!;
        public StringField FaxNumber = null!;
        public StringField EmailAddress = null!;
        public StringField Website = null!;
        public StringField WhatsApp = null!;
        public StringField LinkedIn = null!;
        public StringField Facebook = null!;
        public StringField Instagram = null!;
        public StringField TwitterX = null!;
        public StringField TikTok = null!;
        public Int32Field VendorGroupId = null!;
        public Int32Field VendorCategoryId = null!;

        public StringField VendorGroupName = null!;
        public StringField VendorCategoryName = null!;
    }
}
