namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("Product")]
[DisplayText("Product"), InstanceName("Product")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
[ServiceLookupPermission(MasterDataPermissionKeys.Read)]
[LookupScript(Permission = MasterDataPermissionKeys.Read)]
public sealed class ProductRow : Row<ProductRow.RowFields>, IIdRow, INameRow
{
    const string jBaseUnitMeasure = nameof(jBaseUnitMeasure);
    const string jProductGroup = nameof(jProductGroup);

    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), Size(32), NotNull, QuickSearch, Insertable(false), Updatable(false)]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [DisplayText("Name"), Size(120), NotNull, QuickSearch, NameProperty]
    public string? Name { get => fields.Name[this]; set => fields.Name[this] = value; }

    [DisplayText("Description"), Size(500)]
    public string? Description { get => fields.Description[this]; set => fields.Description[this] = value; }

    [DisplayText("Physical"), NotNull, DefaultValue(true)]
    public bool? Physical { get => fields.Physical[this]; set => fields.Physical[this] = value; }

    [DisplayText("Unit Price"), Size(19), Scale(6), NotNull]
    [Insertable(false), Updatable(false), MinSelectLevel(SelectLevel.Never)]
    public decimal? UnitPrice { get => fields.UnitPrice[this]; set => fields.UnitPrice[this] = value; }

    [DisplayText("Unit Price"), Expression("CONVERT(varchar(40), T0.[UnitPrice])"), Size(24)]
    [Expression("CAST(T0.[UnitPrice] AS varchar(40))", ServerType.Postgres)]
    [Insertable(true), Updatable(true), MinSelectLevel(SelectLevel.List)]
    public string? UnitPriceText { get => fields.UnitPriceText[this]; set => fields.UnitPriceText[this] = value; }

    [DisplayText("Unit Price"), NotMapped, MinSelectLevel(SelectLevel.List), Sortable(false)]
    public string? UnitPriceDisplay { get => fields.UnitPriceDisplay[this]; set => fields.UnitPriceDisplay[this] = value; }

    [DisplayText("Base Unit Measure"), NotNull, ForeignKey("UnitMeasure", "Id"), LeftJoin(jBaseUnitMeasure)]
    [TextualField(nameof(BaseUnitMeasureName))]
    [LookupEditor(typeof(UnitMeasureRow))]
    public int? BaseUnitMeasureId { get => fields.BaseUnitMeasureId[this]; set => fields.BaseUnitMeasureId[this] = value; }

    [DisplayText("Product Group"), NotNull, ForeignKey("ProductGroup", "Id"), LeftJoin(jProductGroup)]
    [TextualField(nameof(ProductGroupName))]
    [LookupEditor(typeof(ProductGroupRow))]
    public int? ProductGroupId { get => fields.ProductGroupId[this]; set => fields.ProductGroupId[this] = value; }

    [DisplayText("Base Unit Measure Name"), Expression($"{jBaseUnitMeasure}.[Name]")]
    public string? BaseUnitMeasureName { get => fields.BaseUnitMeasureName[this]; set => fields.BaseUnitMeasureName[this] = value; }

    [DisplayText("Product Group Name"), Expression($"{jProductGroup}.[Name]")]
    public string? ProductGroupName { get => fields.ProductGroupName[this]; set => fields.ProductGroupName[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public StringField Number = null!;
        public StringField Name = null!;
        public StringField Description = null!;
        public BooleanField Physical = null!;
        public DecimalField UnitPrice = null!;
        public StringField UnitPriceText = null!;
        public StringField UnitPriceDisplay = null!;
        public Int32Field BaseUnitMeasureId = null!;
        public Int32Field ProductGroupId = null!;

        public StringField BaseUnitMeasureName = null!;
        public StringField ProductGroupName = null!;
    }
}
