using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Sales;

[ConnectionKey("Default"), Module("Sales"), TableName("SalesOrder")]
[DisplayText("Sales Orders"), InstanceName("Sales Order")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update)]
public sealed class SalesOrderRow : Row<SalesOrderRow.RowFields>, IIdRow, INameRow
{
    [IdProperty, Expression("CONVERT(varchar(20), T0.Id)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [DisplayText("Number"), QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("w")]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("Warehouse"), Expression("w.Name")]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    [ForeignKey("Customer", "Id"), LeftJoin("v")]
    public int? CustomerId { get => fields.CustomerId[this]; set => fields.CustomerId[this] = value; }

    [DisplayText("Customer"), Expression("v.Name")]
    public string? CustomerName { get => fields.CustomerName[this]; set => fields.CustomerName[this] = value; }

    [DisplayText("Order date")]
    public DateTime? OrderDate { get => fields.OrderDate[this]; set => fields.OrderDate[this] = value; }

    [DisplayText("Status")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), T0.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    public int? TaxId { get => fields.TaxId[this]; set => fields.TaxId[this] = value; }
    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    [Expression("CONVERT(varchar(40), T0.TaxRate)")]
    public string? TaxRate { get => fields.TaxRate[this]; set => fields.TaxRate[this] = value; }

    [Expression("CONVERT(varchar(40), T0.Subtotal)")]
    public string? Subtotal { get => fields.Subtotal[this]; set => fields.Subtotal[this] = value; }

    [Expression("CONVERT(varchar(40), T0.TaxAmount)")]
    public string? TaxAmount { get => fields.TaxAmount[this]; set => fields.TaxAmount[this] = value; }

    [Expression("CONVERT(varchar(40), T0.Total)")]
    public string? Total { get => fields.Total[this]; set => fields.Total[this] = value; }

    public class RowFields : RowFieldsBase
    {
        public StringField Id = null!;
        public StringField Number = null!;
        public Int32Field WarehouseId = null!;
        public StringField WarehouseName = null!;
        public Int32Field CustomerId = null!;
        public StringField CustomerName = null!;
        public DateTimeField OrderDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public Int32Field TaxId = null!;
        public StringField ConfirmedCurrency = null!;
        public StringField TaxRate = null!;
        public StringField Subtotal = null!;
        public StringField TaxAmount = null!;
        public StringField Total = null!;
    }
}
