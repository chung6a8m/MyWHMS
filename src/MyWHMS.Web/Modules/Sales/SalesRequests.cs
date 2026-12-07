using System.Globalization;
using MyWHMS.Inventory;

namespace MyWHMS.Sales;

public class SalesDocumentRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class SalesOrderSaveRequest : SalesDocumentRequest
{
    public int WarehouseId { get; set; }
    public int CustomerId { get; set; }
    public string? OrderDate { get; set; }
    public int? TaxId { get; set; }
    public List<SalesOrderLineRequest>? Lines { get; set; }
}

public sealed class SalesOrderLineRequest
{
    public string? LineId { get; set; }
    public int ProductId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
    public string? UnitPrice { get; set; }
}

public sealed class SalesDeliverySaveRequest : SalesDocumentRequest
{
    public string? SalesOrderId { get; set; }
    public string? DocumentDate { get; set; }
    public List<SalesDeliveryLineRequest>? Lines { get; set; }
}

public sealed class SalesDeliveryLineRequest
{
    public string? LineId { get; set; }
    public string? SalesOrderLineId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
}

public sealed class SalesDeliveryOperationRequest : SalesDocumentRequest
{
    public Guid OperationId { get; set; }
    public string? Reason { get; set; }
}

public class SalesDocumentResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }

    internal static SalesDocumentResponse From(SalesOrderResult result) => new()
    {
        Id = SalesTransport.Invariant(result.Id),
        Revision = SalesTransport.Invariant(result.Revision),
        State = (int)result.State
    };
}

public sealed class SalesDeliveryCommandResponse : SalesDocumentResponse
{
    public Guid? OperationId { get; set; }
    public bool Replayed { get; set; }

    internal static SalesDeliveryCommandResponse From(InventoryDocumentResult result) => new()
    {
        Id = SalesTransport.Invariant(result.Id),
        Revision = SalesTransport.Invariant(result.Revision),
        State = (int)result.State,
        OperationId = result.OperationId,
        Replayed = result.Replayed
    };
}

internal sealed class SalesTransport(ITextLocalizer localizer)
{
    internal static string Invariant(long value) => value.ToString(CultureInfo.InvariantCulture);

    internal long PositiveId(string? text) => long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long id) && id > 0
        ? id : throw Invalid();

    internal DateOnly Date(string? text) => DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) && date != default ? date : throw Invalid();

    internal decimal Decimal19(string? text)
    {
        // Limit digits before converting so the decimal parser cannot round an out-of-contract payload.
        var point = text?.IndexOf('.') ?? -1;
        if (string.IsNullOrEmpty(text) || (point < 0 ? text.Length > 13 :
            point is 0 or > 13 || text.Length - point is < 2 or > 7) ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out decimal value))
            throw Invalid();
        return value;
    }

    internal ValidationError Invalid() => new(nameof(SalesUiTexts.InvalidRequest), SalesUiTexts.InvalidRequest.ToString(localizer));
    internal ValidationError NotFound() => new(nameof(SalesUiTexts.DocumentUnavailable), SalesUiTexts.DocumentUnavailable.ToString(localizer));
}
