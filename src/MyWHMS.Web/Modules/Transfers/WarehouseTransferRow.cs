using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Transfers;

[ConnectionKey("Default"), Module("Transfers"), TableName("WarehouseTransfer")]
[DisplayText("Warehouse Transfers"), InstanceName("Warehouse Transfer")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update), ServiceLookupPermission(WarehousePermissionKeys.View)]
public sealed class WarehouseTransferRow : Row<WarehouseTransferRow.RowFields>, IIdRow, INameRow
{
    [IdProperty, Expression("CONVERT(varchar(20), T0.Id)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("sourceWarehouse")]
    public int? SourceWarehouseId { get => fields.SourceWarehouseId[this]; set => fields.SourceWarehouseId[this] = value; }

    [DisplayText("Source warehouse"), Expression("sourceWarehouse.Name")]
    public string? SourceWarehouseName { get => fields.SourceWarehouseName[this]; set => fields.SourceWarehouseName[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("destinationWarehouse")]
    public int? DestinationWarehouseId { get => fields.DestinationWarehouseId[this]; set => fields.DestinationWarehouseId[this] = value; }

    [DisplayText("Destination warehouse"), Expression("destinationWarehouse.Name")]
    public string? DestinationWarehouseName { get => fields.DestinationWarehouseName[this]; set => fields.DestinationWarehouseName[this] = value; }

    [ForeignKey("InventoryDocument", "Id"), LeftJoin("dispatch"), MinSelectLevel(SelectLevel.Never)]
    public long? DispatchDocumentId { get => fields.DispatchDocumentId[this]; set => fields.DispatchDocumentId[this] = value; }

    [ForeignKey("InventoryDocument", "Id"), LeftJoin("receipt"), MinSelectLevel(SelectLevel.Never)]
    public long? ReceiptDocumentId { get => fields.ReceiptDocumentId[this]; set => fields.ReceiptDocumentId[this] = value; }

    [DisplayText("Transfer date"), Expression("dispatch.DocumentDate")]
    public DateTime? DocumentDate { get => fields.DocumentDate[this]; set => fields.DocumentDate[this] = value; }

    [DisplayText("Receipt date"), Expression("receipt.DocumentDate")]
    public DateTime? ReceiptDate { get => fields.ReceiptDate[this]; set => fields.ReceiptDate[this] = value; }

    [DisplayText("Status")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), T0.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    [Expression("dispatch.ConfirmedCurrency")]
    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    public sealed class RowFields : RowFieldsBase
    {
        public StringField Id = null!;
        public StringField Number = null!;
        public Int32Field SourceWarehouseId = null!;
        public StringField SourceWarehouseName = null!;
        public Int32Field DestinationWarehouseId = null!;
        public StringField DestinationWarehouseName = null!;
        public Int64Field DispatchDocumentId = null!;
        public Int64Field ReceiptDocumentId = null!;
        public DateTimeField DocumentDate = null!;
        public DateTimeField ReceiptDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
    }
}
