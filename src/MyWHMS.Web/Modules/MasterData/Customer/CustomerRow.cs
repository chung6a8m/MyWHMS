namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("Customer")]
[DisplayText("Customer"), InstanceName("Customer")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class CustomerRow : Row<CustomerRow.RowFields>, IIdRow, INameRow
{
    const string jCustomerGroup = nameof(jCustomerGroup);
    const string jCustomerCategory = nameof(jCustomerCategory);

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

    [DisplayText("Customer Group"), NotNull, ForeignKey("CustomerGroup", "Id"), LeftJoin(jCustomerGroup)]
    [TextualField(nameof(CustomerGroupName))]
    [LookupEditor(typeof(CustomerGroupRow))]
    public int? CustomerGroupId { get => fields.CustomerGroupId[this]; set => fields.CustomerGroupId[this] = value; }

    [DisplayText("Customer Category"), NotNull, ForeignKey("CustomerCategory", "Id"), LeftJoin(jCustomerCategory)]
    [TextualField(nameof(CustomerCategoryName))]
    [LookupEditor(typeof(CustomerCategoryRow))]
    public int? CustomerCategoryId { get => fields.CustomerCategoryId[this]; set => fields.CustomerCategoryId[this] = value; }

    [DisplayText("Customer Group Name"), Expression($"{jCustomerGroup}.[Name]")]
    public string? CustomerGroupName { get => fields.CustomerGroupName[this]; set => fields.CustomerGroupName[this] = value; }

    [DisplayText("Customer Category Name"), Expression($"{jCustomerCategory}.[Name]")]
    public string? CustomerCategoryName { get => fields.CustomerCategoryName[this]; set => fields.CustomerCategoryName[this] = value; }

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
        public Int32Field CustomerGroupId = null!;
        public Int32Field CustomerCategoryId = null!;

        public StringField CustomerGroupName = null!;
        public StringField CustomerCategoryName = null!;
    }
}
