using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Purchasing;

[ConnectionKey("Default"), Module("Purchasing"), TableName("PurchaseReceipt")]
[DisplayText("Goods Receipts"), InstanceName("Goods Receipt")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update)]
public sealed class PurchaseReceiptRow : Row<PurchaseReceiptRow.RowFields>, IIdRow, INameRow
{
    [ForeignKey("InventoryDocument", "Id"), LeftJoin("d"), MinSelectLevel(SelectLevel.Never)]
    public long? DocumentId { get => fields.DocumentId[this]; set => fields.DocumentId[this] = value; }

    [IdProperty, Expression("CONVERT(varchar(20), T0.DocumentId)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [Expression("T0.PurchaseOrderId"), ForeignKey("PurchaseOrder", "Id"), LeftJoin("po"), MinSelectLevel(SelectLevel.Never)]
    public long? PurchaseOrderKey { get => fields.PurchaseOrderKey[this]; set => fields.PurchaseOrderKey[this] = value; }

    [Expression("CONVERT(varchar(20), T0.PurchaseOrderId)")]
    public string? PurchaseOrderId { get => fields.PurchaseOrderId[this]; set => fields.PurchaseOrderId[this] = value; }

    [DisplayText("Purchase Order"), Expression("po.Number"), QuickSearch]
    public string? PurchaseOrderNumber { get => fields.PurchaseOrderNumber[this]; set => fields.PurchaseOrderNumber[this] = value; }

    [Expression("po.WarehouseId"), ForeignKey("Warehouse", "Id"), LeftJoin("w")]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("Warehouse"), Expression("w.Name")]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    [DisplayText("Receipt date"), Expression("d.DocumentDate")]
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
        public Int64Field PurchaseOrderKey = null!;
        public StringField PurchaseOrderId = null!;
        public StringField PurchaseOrderNumber = null!;
        public Int32Field WarehouseId = null!;
        public StringField WarehouseName = null!;
        public DateTimeField DocumentDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
    }
}
