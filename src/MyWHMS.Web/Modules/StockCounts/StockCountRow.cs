using MyWHMS.WarehouseSecurity;

namespace MyWHMS.StockCounts;

[ConnectionKey("Default"), Module("StockCounts"), TableName("StockCount")]
[DisplayText("Stock Counts"), InstanceName("Stock Count")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update), ServiceLookupPermission(WarehousePermissionKeys.View)]
public sealed class StockCountRow : Row<StockCountRow.RowFields>, IIdRow, INameRow
{
    [IdProperty, Expression("CONVERT(varchar(20), T0.Id)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("warehouse")]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("Warehouse"), Expression("warehouse.Name")]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    [DisplayText("Count date")]
    public DateTime? DocumentDate { get => fields.DocumentDate[this]; set => fields.DocumentDate[this] = value; }

    [DisplayText("Status")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), T0.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    [Expression("CONVERT(bit, CASE WHEN T0.VarianceDocumentId IS NULL THEN 0 ELSE 1 END)")]
    public bool? HasVariance { get => fields.HasVariance[this]; set => fields.HasVariance[this] = value; }

    public sealed class RowFields : RowFieldsBase
    {
        public StringField Id = null!;
        public StringField Number = null!;
        public Int32Field WarehouseId = null!;
        public StringField WarehouseName = null!;
        public DateTimeField DocumentDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
        public BooleanField HasVariance = null!;
    }
}
