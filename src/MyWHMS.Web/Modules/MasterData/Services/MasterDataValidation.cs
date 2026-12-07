namespace MyWHMS.MasterData;

[NestedLocalTexts(Prefix = "WHMS.Validation.")]
internal static class MasterDataValidation
{
    public static readonly LocalText ExactDecimal = "Enter a decimal from {0} to {1} with at most {2} decimal places. Use a period as the decimal separator.";
    public static readonly LocalText BaseUnitChange = "Remove alternate units before changing the product's base unit.";
    public static readonly LocalText BaseUnitConversion = "This product's base unit already has a conversion factor of one.";
    public static readonly LocalText CurrencyCode = "Enter a three-letter currency code.";
    public static readonly LocalText TimeZone = "Enter a supported time zone identifier.";
    public static readonly LocalText DisplayPrecision = "Display precision must be between zero and six decimal places.";
    public static readonly LocalText NumberSequenceUnavailable = "The number sequence is missing or exhausted.";

    public static decimal ParseDecimal(string? text, string property, decimal minimum, decimal maximum,
        int scale, ITextLocalizer localizer)
    {
        if (text is null || text.Length > 24 ||
            !decimal.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var value) ||
            value < minimum || value > maximum || decimal.Round(value, scale) != value)
        {
            throw new ValidationError("InvalidDecimal", property,
                string.Format(CultureInfo.InvariantCulture, ExactDecimal.ToString(localizer), minimum, maximum, scale));
        }

        return value;
    }
}
