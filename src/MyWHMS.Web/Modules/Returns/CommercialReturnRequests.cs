using System.Globalization;
using MyWHMS.Inventory;

namespace MyWHMS.Returns;

public class CommercialReturnRequest : ServiceRequest
{
    public string? Id { get; set; }
    public string? Revision { get; set; }
}

public sealed class CommercialReturnSaveRequest : CommercialReturnRequest
{
    public string? Kind { get; set; }
    public string? SourceId { get; set; }
    public string? DocumentDate { get; set; }
    public List<CommercialReturnLineRequest>? Lines { get; set; }
}

public sealed class CommercialReturnLineRequest
{
    public string? SourceLineId { get; set; }
    public int UnitMeasureId { get; set; }
    public string? Quantity { get; set; }
}

public sealed class CommercialReturnOperationRequest : CommercialReturnRequest
{
    public Guid OperationId { get; set; }
    public string? Reason { get; set; }
}

public sealed class CommercialReturnResponse : ServiceResponse
{
    public string Id { get; set; } = "";
    public string Revision { get; set; } = "";
    public int State { get; set; }
    public Guid? OperationId { get; set; }
    public bool Replayed { get; set; }

    internal static CommercialReturnResponse From(InventoryDocumentResult result) => new()
    {
        Id = ReturnTransport.Invariant(result.Id),
        Revision = ReturnTransport.Invariant(result.Revision),
        State = (int)result.State,
        OperationId = result.OperationId,
        Replayed = result.Replayed
    };
}

public sealed class CommercialReturnSourceListRequest : ServiceRequest
{
    public string? Kind { get; set; }
    public string? ContainsText { get; set; }
    public int Skip { get; set; }
    public int Take { get; set; }
}

public sealed class CommercialReturnSourceRequest : ServiceRequest
{
    public string? Kind { get; set; }
    public string? SourceId { get; set; }
    public string? ReturnId { get; set; }
}

internal sealed class ReturnTransport(ITextLocalizer localizer)
{
    internal static string Invariant(long value) => value.ToString(CultureInfo.InvariantCulture);

    internal long PositiveId(string? value) => long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture,
        out var id) && id > 0 ? id : throw Invalid();

    internal DateOnly Date(string? value) => DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture,
        DateTimeStyles.None, out var date) && date != default ? date : throw Invalid();

    internal decimal ExactQuantity(string? text)
    {
        var point = text?.IndexOf('.') ?? -1;
        if (string.IsNullOrEmpty(text) || (point < 0 ? text.Length > 13 :
            point is 0 or > 13 || text.Length - point is < 2 or > 7) ||
            text.Any(character => !char.IsAsciiDigit(character) && character != '.') ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var number))
            throw Invalid();
        return number;
    }

    internal ValidationError Invalid() => Error(nameof(ReturnValidation.InvalidRequest), ReturnValidation.InvalidRequest);

    internal ValidationError NotFound() => Error(nameof(ReturnValidation.DocumentUnavailable), ReturnValidation.DocumentUnavailable);

    internal ValidationError InvalidSource() => Error(nameof(ReturnValidation.InvalidSource), ReturnValidation.InvalidSource);

    internal ValidationError InvalidLine() => Error(nameof(ReturnValidation.InvalidLine), ReturnValidation.InvalidLine);

    private ValidationError Error(string code, LocalText text) => new(code, text.ToString(localizer));
}

[NestedLocalTexts(Prefix = "Returns.Validation.")]
internal static class ReturnValidation
{
    public static readonly LocalText InvalidRequest = "Enter a valid return and select each original line once.";
    public static readonly LocalText DocumentUnavailable = "The return document is unavailable.";
    public static readonly LocalText InvalidSource = "The original receipt or delivery is unavailable for this return.";
    public static readonly LocalText InvalidLine = "Select a line from the original document and use its original or base unit.";
}
