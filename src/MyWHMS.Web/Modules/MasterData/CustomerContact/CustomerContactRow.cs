namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("CustomerContact")]
[DisplayText("Customer Contact"), InstanceName("Customer Contact")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class CustomerContactRow : Row<CustomerContactRow.RowFields>, IIdRow, INameRow
{
    const string jCustomer = nameof(jCustomer);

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

    [DisplayText("Customer"), ForeignKey("Customer", "Id"), LeftJoin(jCustomer), TextualField(nameof(CustomerNumber))]
    [LookupEditor(typeof(CustomerRow))]
    public int? CustomerId { get => fields.CustomerId[this]; set => fields.CustomerId[this] = value; }

    [DisplayText("Customer Number"), Expression($"{jCustomer}.[Number]")]
    public string? CustomerNumber { get => fields.CustomerNumber[this]; set => fields.CustomerNumber[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Number = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public StringField JobTitle = null!;
        public StringField PhoneNumber = null!;
        public StringField EmailAddress = null!;
        public Int32Field CustomerId = null!;

        public StringField CustomerNumber = null!;
    }
}
