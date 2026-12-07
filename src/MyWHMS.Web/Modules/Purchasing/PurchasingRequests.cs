using System.Globalization;

namespace MyWHMS.Purchasing;

public class PurchasingDocumentRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class PurchaseOrderSaveRequest : PurchasingDocumentRequest
{
    public int WarehouseId { get; set; }
    public int VendorId { get; set; }
    public string? OrderDate { get; set; }
    public int? TaxId { get; set; }
    public List<PurchaseOrderLineRequest>? Lines { get; set; }
}

public sealed class PurchaseOrderLineRequest
{
    public string? LineId { get; set; }
    public int ProductId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
    public string? UnitPrice { get; set; }
}

public sealed class PurchaseReceiptSaveRequest : PurchasingDocumentRequest
{
    public string? PurchaseOrderId { get; set; }
    public string? DocumentDate { get; set; }
    public List<PurchaseReceiptLineRequest>? Lines { get; set; }
}

public sealed class PurchaseReceiptLineRequest
{
    public string? LineId { get; set; }
    public string? PurchaseOrderLineId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
}

public sealed class PurchaseReceiptOperationRequest : PurchasingDocumentRequest
{
    public Guid OperationId { get; set; }
    public string? Reason { get; set; }
}

public class PurchasingDocumentResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }

    internal static PurchasingDocumentResponse From(PurchaseOrderResult result) => new()
    {
        Id = PurchasingTransport.Invariant(result.Id),
        Revision = PurchasingTransport.Invariant(result.Revision),
        State = (int)result.State
    };
}

public sealed class PurchaseReceiptCommandResponse : PurchasingDocumentResponse
{
    public Guid? OperationId { get; set; }
    public bool Replayed { get; set; }
    public PurchaseReceiptAmountView[] Amounts { get; set; } = [];

    internal static PurchaseReceiptCommandResponse From(PurchaseReceiptResult result) => new()
    {
        Id = PurchasingTransport.Invariant(result.Id),
        Revision = PurchasingTransport.Invariant(result.Revision),
        State = (int)result.State,
        OperationId = result.OperationId,
        Replayed = result.Replayed,
        Amounts = [.. result.Amounts.Select(amount => new PurchaseReceiptAmountView
        {
            LineId = PurchasingTransport.Invariant(amount.LineId),
            Amount = amount.Amount.ToString("F6", CultureInfo.InvariantCulture)
        })]
    };
}

public sealed class PurchaseReceiptAmountView
{
    public string LineId { get; set; } = "";
    public string Amount { get; set; } = "";
}

internal sealed class PurchasingTransport(ITextLocalizer localizer)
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

    internal ValidationError Invalid() => new(nameof(PurchasingUiTexts.InvalidRequest), PurchasingUiTexts.InvalidRequest.ToString(localizer));
    internal ValidationError NotFound() => new(nameof(PurchasingUiTexts.DocumentUnavailable), PurchasingUiTexts.DocumentUnavailable.ToString(localizer));
}
