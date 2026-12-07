using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

[ConnectionKey("Default"), Module("Sales"), TableName("SalesDelivery")]
[DisplayText("Deliveries"), InstanceName("Delivery")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update)]
public sealed class SalesDeliveryRow : Row<SalesDeliveryRow.RowFields>, IIdRow, INameRow
{
    [ForeignKey("InventoryDocument", "Id"), LeftJoin("d"), MinSelectLevel(SelectLevel.Never)]
    public long? DocumentId { get => fields.DocumentId[this]; set => fields.DocumentId[this] = value; }

    [IdProperty, Expression("CONVERT(varchar(20), T0.DocumentId)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [Expression("T0.SalesOrderId"), ForeignKey("SalesOrder", "Id"), LeftJoin("so"), MinSelectLevel(SelectLevel.Never)]
    public long? SalesOrderKey { get => fields.SalesOrderKey[this]; set => fields.SalesOrderKey[this] = value; }

    [Expression("CONVERT(varchar(20), T0.SalesOrderId)")]
    public string? SalesOrderId { get => fields.SalesOrderId[this]; set => fields.SalesOrderId[this] = value; }

    [DisplayText("Sales Order"), Expression("so.Number"), QuickSearch]
    public string? SalesOrderNumber { get => fields.SalesOrderNumber[this]; set => fields.SalesOrderNumber[this] = value; }

    [Expression("so.WarehouseId"), ForeignKey("Warehouse", "Id"), LeftJoin("w")]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("Warehouse"), Expression("w.Name")]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    [DisplayText("Delivery date"), Expression("d.DocumentDate")]
    public DateTime? DocumentDate { get => fields.DocumentDate[this]; set => fields.DocumentDate[this] = value; }

    [DisplayText("Status"), Expression("d.State")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), d.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    [Expression("d.ConfirmedCurrency")]
    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public Int64Field DocumentId = null!;
        public StringField Id = null!;
        public StringField Number = null!;
        public Int64Field SalesOrderKey = null!;
        public StringField SalesOrderId = null!;
        public StringField SalesOrderNumber = null!;
        public Int32Field WarehouseId = null!;
        public StringField WarehouseName = null!;
        public DateTimeField DocumentDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
    }
}
