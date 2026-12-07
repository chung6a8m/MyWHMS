using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Adjustments;

[ConnectionKey("Default"), Module("Adjustments"), TableName("StockAdjustment")]
[DisplayText("Stock Adjustments and Scrap"), InstanceName("Stock Adjustment")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update), ServiceLookupPermission(WarehousePermissionKeys.View)]
public sealed class StockAdjustmentRow : Row<StockAdjustmentRow.RowFields>, IIdRow, INameRow
{
    [IdProperty, Expression("CONVERT(varchar(20), T0.DocumentId)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [ForeignKey("InventoryDocument", "Id"), LeftJoin("document"), MinSelectLevel(SelectLevel.Never)]
    public long? DocumentId { get => fields.DocumentId[this]; set => fields.DocumentId[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [DisplayText("Document type")]
    public int? Kind { get => fields.Kind[this]; set => fields.Kind[this] = value; }

    [DisplayText("Reason"), MinSelectLevel(SelectLevel.Details)]
    public string? Reason { get => fields.Reason[this]; set => fields.Reason[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("scrapWarehouse")]
    public int? ScrapWarehouseId { get => fields.ScrapWarehouseId[this]; set => fields.ScrapWarehouseId[this] = value; }

    [DisplayText("Scrap warehouse"), Expression("scrapWarehouse.Name")]
    public string? ScrapWarehouseName { get => fields.ScrapWarehouseName[this]; set => fields.ScrapWarehouseName[this] = value; }

    [DisplayText("Document date"), Expression("document.DocumentDate")]
    public DateTime? DocumentDate { get => fields.DocumentDate[this]; set => fields.DocumentDate[this] = value; }

    [DisplayText("Status"), Expression("document.State")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), document.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    [Expression("document.ConfirmedCurrency")]
    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    public sealed class RowFields : RowFieldsBase
    {
        public StringField Id = null!;
        public Int64Field DocumentId = null!;
        public StringField Number = null!;
        public Int32Field Kind = null!;
        public StringField Reason = null!;
        public Int32Field ScrapWarehouseId = null!;
        public StringField ScrapWarehouseName = null!;
        public DateTimeField DocumentDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
    }
}
