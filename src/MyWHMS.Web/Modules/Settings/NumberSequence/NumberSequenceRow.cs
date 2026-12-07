namespace MyWHMS.Settings;

[ConnectionKey("Default"), Module("Settings"), TableName("NumberSequence")]
[DisplayText("Number Sequence"), InstanceName("Number Sequence")]
[ReadPermission(SettingsPermissionKeys.Read)]
[ModifyPermission(SpecialPermissionKeys.Deny)]
[ServiceLookupPermission(SettingsPermissionKeys.Read)]
public sealed class NumberSequenceRow : Row<NumberSequenceRow.RowFields>, IIdRow, INameRow
{
    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Sequence Key"), Size(40), NotNull, QuickSearch, NameProperty]
    public string? SequenceKey { get => fields.SequenceKey[this]; set => fields.SequenceKey[this] = value; }

    [DisplayText("Prefix"), Size(8), NotNull]
    public string? Prefix { get => fields.Prefix[this]; set => fields.Prefix[this] = value; }

    [DisplayText("Last Value"), NotNull]
    public int? LastValue { get => fields.LastValue[this]; set => fields.LastValue[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField SequenceKey = null!;
        public StringField Prefix = null!;
        public Int32Field LastValue = null!;

    }
}
