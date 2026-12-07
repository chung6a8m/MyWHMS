using MyWHMS.WarehouseSecurity;

namespace MyWHMS.Returns;

[ConnectionKey("Default"), Module("Returns"), TableName("CommercialReturn")]
[DisplayText("Returns"), InstanceName("Return")]
[ReadPermission(WarehousePermissionKeys.View), InsertPermission(WarehousePermissionKeys.Create)]
[UpdatePermission(WarehousePermissionKeys.Update)]
public sealed class CommercialReturnRow : Row<CommercialReturnRow.RowFields>, IIdRow, INameRow
{
    [IdProperty, Expression("CONVERT(varchar(20), T0.DocumentId)")]
    public string? Id { get => fields.Id[this]; set => fields.Id[this] = value; }

    [ForeignKey("InventoryDocument", "Id"), LeftJoin("d"), MinSelectLevel(SelectLevel.Never)]
    public long? DocumentId { get => fields.DocumentId[this]; set => fields.DocumentId[this] = value; }

    [QuickSearch, NameProperty]
    public string? Number { get => fields.Number[this]; set => fields.Number[this] = value; }

    [DisplayText("Return type"), Expression("d.DocumentType")]
    public string? Kind { get => fields.Kind[this]; set => fields.Kind[this] = value; }

    [Expression("CONVERT(varchar(20), d.DependsOnDocumentId)")]
    public string? SourceId { get => fields.SourceId[this]; set => fields.SourceId[this] = value; }

    [DisplayText("Source document"), Expression("""
        CASE WHEN d.DocumentType = 'PurchaseReturn'
            THEN (SELECT r.Number FROM dbo.PurchaseReceipt AS r WHERE r.DocumentId = d.DependsOnDocumentId)
            ELSE (SELECT s.Number FROM dbo.SalesDelivery AS s WHERE s.DocumentId = d.DependsOnDocumentId) END
        """)]
    public string? SourceNumber { get => fields.SourceNumber[this]; set => fields.SourceNumber[this] = value; }

    [ForeignKey("Warehouse", "Id"), LeftJoin("w")]
    public int? WarehouseId { get => fields.WarehouseId[this]; set => fields.WarehouseId[this] = value; }

    [DisplayText("Warehouse"), Expression("w.Name")]
    public string? WarehouseName { get => fields.WarehouseName[this]; set => fields.WarehouseName[this] = value; }

    [DisplayText("Document date"), Expression("d.DocumentDate")]
    public DateTime? DocumentDate { get => fields.DocumentDate[this]; set => fields.DocumentDate[this] = value; }

    [DisplayText("Status"), Expression("d.State")]
    public int? State { get => fields.State[this]; set => fields.State[this] = value; }

    [Expression("CONVERT(varchar(20), d.Revision)")]
    public string? Revision { get => fields.Revision[this]; set => fields.Revision[this] = value; }

    [Expression("d.ConfirmedCurrency")]
    public string? ConfirmedCurrency { get => fields.ConfirmedCurrency[this]; set => fields.ConfirmedCurrency[this] = value; }

    public sealed class RowFields : RowFieldsBase
    {
        public StringField Id = null!;
        public Int64Field DocumentId = null!;
        public StringField Number = null!;
        public StringField Kind = null!;
        public StringField SourceId = null!;
        public StringField SourceNumber = null!;
        public Int32Field WarehouseId = null!;
        public StringField WarehouseName = null!;
        public DateTimeField DocumentDate = null!;
        public Int32Field State = null!;
        public StringField Revision = null!;
        public StringField ConfirmedCurrency = null!;
    }
}
