namespace MyWHMS.MasterData;

[ConnectionKey("Default"), Module("MasterData"), TableName("ProductUnitConversion")]
[DisplayText("Product Unit Conversion"), InstanceName("Product Unit Conversion")]
[ReadPermission(MasterDataPermissionKeys.Read)]
[ModifyPermission(MasterDataPermissionKeys.Manage)]
public sealed class ProductUnitConversionRow : Row<ProductUnitConversionRow.RowFields>, IIdRow
{
    const string jProduct = nameof(jProduct);
    const string jUnitMeasure = nameof(jUnitMeasure);

    [DisplayText("Id"), Identity, IdProperty]
    public int? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Product"), NotNull, ForeignKey("Product", "Id"), LeftJoin(jProduct), TextualField(nameof(ProductNumber))]
    [LookupEditor(typeof(ProductRow)), Updatable(false)]
    public int? ProductId { get => fields.ProductId[this]; set => fields.ProductId[this] = value; }

    [DisplayText("Unit Measure"), NotNull, ForeignKey("UnitMeasure", "Id"), LeftJoin(jUnitMeasure), TextualField(nameof(UnitMeasureName))]
    [LookupEditor(typeof(UnitMeasureRow)), Updatable(false)]
    public int? UnitMeasureId { get => fields.UnitMeasureId[this]; set => fields.UnitMeasureId[this] = value; }

    [DisplayText("Factor"), Size(19), Scale(9), NotNull]
    [Insertable(false), Updatable(false), MinSelectLevel(SelectLevel.Never)]
    public decimal? Factor { get => fields.Factor[this]; set => fields.Factor[this] = value; }

    [DisplayText("Factor"), Expression("CONVERT(varchar(40), T0.[Factor])"), Size(24), NotNull]
    [Expression("CAST(T0.[Factor] AS varchar(40))", ServerType.Postgres)]
    [Insertable(true), Updatable(true), MinSelectLevel(SelectLevel.List)]
    public string? FactorText { get => fields.FactorText[this]; set => fields.FactorText[this] = value; }

    [DisplayText("Product Number"), Expression($"{jProduct}.[Number]")]
    public string? ProductNumber { get => fields.ProductNumber[this]; set => fields.ProductNumber[this] = value; }

    [DisplayText("Unit Measure Name"), Expression($"{jUnitMeasure}.[Name]")]
    public string? UnitMeasureName { get => fields.UnitMeasureName[this]; set => fields.UnitMeasureName[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int32Field Id = null!;
        public Int32Field ProductId = null!;
        public Int32Field UnitMeasureId = null!;
        public DecimalField Factor = null!;
        public StringField FactorText = null!;

        public StringField ProductNumber = null!;
        public StringField UnitMeasureName = null!;
    }
}
