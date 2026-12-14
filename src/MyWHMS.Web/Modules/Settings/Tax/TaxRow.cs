namespace MyWHMS.Settings;

[ConnectionKey("Default"), Module("Settings"), TableName("Tax")]
[DisplayText("Tax"), InstanceName("Tax")]
[ReadPermission(SettingsPermissionKeys.Read)]
[ModifyPermission(SettingsPermissionKeys.Manage)]
[ServiceLookupPermission(SettingsPermissionKeys.Read)]
public sealed class TaxRow : Row<TaxRow.RowFields>, IIdRow, INameRow
{
    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    [DisplayText("Percentage"), Size(9), Scale(6), NotNull]
    [Insertable(false), Updatable(false), MinSelectLevel(SelectLevel.Never)]
    public decimal? Percentage { get => fields.Percentage[this]; set => fields.Percentage[this] = value; }

    [DisplayText("Percentage"), Expression("CONVERT(varchar(40), T0.[Percentage])"), Size(24), NotNull]
    [Expression("CAST(T0.[Percentage] AS varchar(40))", ServerType.Postgres)]
    [Insertable(true), Updatable(true), MinSelectLevel(SelectLevel.List)]
    public string? PercentageText { get => fields.PercentageText[this]; set => fields.PercentageText[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public DecimalField Percentage = null!;
        public StringField PercentageText = null!;

    }
}
