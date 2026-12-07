using System.Globalization;

namespace MyWHMS.Transfers;

public class WarehouseTransferRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class WarehouseTransferSaveRequest : WarehouseTransferRequest
{
    public int SourceWarehouseId { get; set; }
    public int DestinationWarehouseId { get; set; }
    public string? DocumentDate { get; set; }
    public List<WarehouseTransferLineRequest>? Lines { get; set; }
}

public sealed class WarehouseTransferLineRequest
{
    public int ProductId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
}

public sealed class WarehouseTransferOperationRequest : WarehouseTransferRequest
{
    public Guid OperationId { get; set; }
    public string? Reason { get; set; }
    public string? ReceiptDate { get; set; }
}

public sealed class WarehouseTransferResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }
    public Guid? OperationId { get; set; }
    public bool Replayed { get; set; }

    internal static WarehouseTransferResponse From(TransferResult result) => new()
    {
        Id = result.Id.ToString(CultureInfo.InvariantCulture),
        Revision = result.Revision.ToString(CultureInfo.InvariantCulture),
        State = (int)result.State,
        OperationId = result.OperationId,
        Replayed = result.Replayed
    };
}

internal sealed class TransferTransport(ITextLocalizer localizer)
{
    internal long PositiveId(string? value) => long.TryParse(value, NumberStyles.None,
        CultureInfo.InvariantCulture, out var id) && id > 0 ? id : throw Invalid();

    internal DateOnly Date(string? value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) && date != default ? date : throw Invalid();

    internal decimal Quantity(string? text)
    {
        // Limit digits before parsing so decimal parsing cannot round an out-of-contract quantity.
        var point = text?.IndexOf('.') ?? -1;
        if (string.IsNullOrEmpty(text) || (point < 0 ? text.Length > 13 :
            point is 0 or > 13 || text.Length - point is < 2 or > 7) ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var quantity) || quantity <= 0)
            throw Invalid();
        return quantity;
    }

    internal ValidationError Invalid() => new(nameof(TransferUiTexts.InvalidRequest), TransferUiTexts.InvalidRequest.ToString(localizer));
    internal ValidationError NotFound() => new(nameof(TransferUiTexts.DocumentUnavailable), TransferUiTexts.DocumentUnavailable.ToString(localizer));
}
