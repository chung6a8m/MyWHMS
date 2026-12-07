using System.Globalization;
using MyWHMS.Inventory;

namespace MyWHMS.Adjustments;

public class StockAdjustmentRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class StockAdjustmentSaveRequest : StockAdjustmentRequest
{
    public int Kind { get; set; }
    public string? DocumentDate { get; set; }
    public int? ScrapWarehouseId { get; set; }
    public string? Reason { get; set; }
    public List<StockAdjustmentLineRequest>? Lines { get; set; }
}

public sealed class StockAdjustmentLineRequest
{
    public int WarehouseId { get; set; }
    public int ProductId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
    public string? BaseUnitCost { get; set; }
}

public sealed class StockAdjustmentOperationRequest : StockAdjustmentRequest
{
    public Guid OperationId { get; set; }
    public string? Reason { get; set; }
}

public sealed class StockAdjustmentResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }
    public Guid? OperationId { get; set; }
    public bool Replayed { get; set; }

    internal static StockAdjustmentResponse From(InventoryDocumentResult result) => new()
    {
        Id = result.Id.ToString(CultureInfo.InvariantCulture),
        Revision = result.Revision.ToString(CultureInfo.InvariantCulture),
        State = (int)result.State,
        OperationId = result.OperationId,
        Replayed = result.Replayed
    };
}

internal sealed class StockAdjustmentTransport(ITextLocalizer localizer)
{
    internal long PositiveId(string? value) => long.TryParse(value, NumberStyles.None,
        CultureInfo.InvariantCulture, out var id) && id > 0 ? id : throw Invalid();

    internal DateOnly Date(string? value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) && date != default ? date : throw Invalid();

    internal decimal ExactDecimal(string? text)
    {
        // Validate the input digits before parsing so extra precision cannot be rounded away.
        var point = text?.IndexOf('.') ?? -1;
        if (string.IsNullOrEmpty(text) || (point < 0 ? text.Length > 13 :
            point is 0 or > 13 || text.Length - point is < 2 or > 7) ||
            text.Any(character => !char.IsAsciiDigit(character) && character != '.') ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
            throw Invalid();
        return number;
    }

    internal ValidationError Invalid() => new(nameof(StockAdjustmentUiTexts.InvalidRequest),
        StockAdjustmentUiTexts.InvalidRequest.ToString(localizer));

    internal ValidationError NotFound() => new(nameof(StockAdjustmentUiTexts.DocumentUnavailable),
        StockAdjustmentUiTexts.DocumentUnavailable.ToString(localizer));
}
