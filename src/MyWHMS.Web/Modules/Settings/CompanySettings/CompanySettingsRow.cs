namespace MyWHMS.Settings;

[ConnectionKey("Default"), Module("Settings"), TableName("CompanySettings")]
[DisplayText("Company Settings"), InstanceName("Company Settings")]
[ReadPermission(SettingsPermissionKeys.Read)]
[InsertPermission(SpecialPermissionKeys.Deny), UpdatePermission(SettingsPermissionKeys.Manage), DeletePermission(SpecialPermissionKeys.Deny)]
[ServiceLookupPermission(SettingsPermissionKeys.Read)]
public sealed class CompanySettingsRow : Row<CompanySettingsRow.RowFields>, IIdRow, INameRow
{
    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    [DisplayText("Base Currency"), Size(3), NotNull]
    public string? BaseCurrency { get => fields.BaseCurrency[this]; set => fields.BaseCurrency[this] = value; }

    [DisplayText("Display Decimals"), NotNull]
    public short? DisplayDecimals { get => fields.DisplayDecimals[this]; set => fields.DisplayDecimals[this] = value; }

    [DisplayText("Business Time Zone"), Size(100), NotNull]
    public string? BusinessTimeZone { get => fields.BusinessTimeZone[this]; set => fields.BusinessTimeZone[this] = value; }

    [DisplayText("Street"), Size(250)]
    public string? Street { get => fields.Street[this]; set => fields.Street[this] = value; }

    [DisplayText("City"), Size(100)]
    public string? City { get => fields.City[this]; set => fields.City[this] = value; }

    [DisplayText("State"), Size(100)]
    public string? State { get => fields.State[this]; set => fields.State[this] = value; }

    [DisplayText("Zip Code"), Size(30)]
    public string? ZipCode { get => fields.ZipCode[this]; set => fields.ZipCode[this] = value; }

    [DisplayText("Country"), Size(100)]
    public string? Country { get => fields.Country[this]; set => fields.Country[this] = value; }

    [DisplayText("Phone Number"), Size(40)]
    public string? PhoneNumber { get => fields.PhoneNumber[this]; set => fields.PhoneNumber[this] = value; }

    [DisplayText("Fax Number"), Size(40)]
    public string? FaxNumber { get => fields.FaxNumber[this]; set => fields.FaxNumber[this] = value; }

    [DisplayText("Email Address"), Size(254)]
    public string? EmailAddress { get => fields.EmailAddress[this]; set => fields.EmailAddress[this] = value; }

    [DisplayText("Website"), Size(254)]
    public string? Website { get => fields.Website[this]; set => fields.Website[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public StringField BaseCurrency = null!;
        public Int16Field DisplayDecimals = null!;
        public StringField BusinessTimeZone = null!;
        public StringField Street = null!;
        public StringField City = null!;
        public StringField State = null!;
        public StringField ZipCode = null!;
        public StringField Country = null!;
        public StringField PhoneNumber = null!;
        public StringField FaxNumber = null!;
        public StringField EmailAddress = null!;
        public StringField Website = null!;

    }
}
