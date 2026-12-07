using System.Data;
using System.Numerics;
using Serenity.Data;
using Serenity.Services;

namespace MyWHMS.MasterData;

public sealed record ProductUnitSnapshot(decimal InputQuantity, int UnitMeasureId, int BaseUnitMeasureId,
    decimal ConversionFactor, decimal BaseQuantity);

public static class ProductUnitSnapshots
{
    private const decimal MaxQuantity = 9999999999999.999999m;
    private const decimal QuantityScale = 1000000m;
    private const int FactorScale = 1000000000;

    public static ProductUnitSnapshot Capture(IDbConnection connection, int productId, int unitMeasureId,
        decimal inputQuantity)
    {
        ArgumentNullException.ThrowIfNull(connection);
        if (inputQuantity is <= 0m or > MaxQuantity || decimal.Round(inputQuantity, 6) != inputQuantity)
            throw new ValidationError("InvalidInputQuantity", "Enter a positive quantity within the supported range and precision.");

        const string sql = """
            SELECT product.BaseUnitMeasureId,
                CASE WHEN product.BaseUnitMeasureId = @UnitMeasureId THEN CAST(1 AS decimal(19, 9))
                    ELSE conversion.Factor END
            FROM dbo.Product AS product WITH (HOLDLOCK)
            LEFT JOIN dbo.ProductUnitConversion AS conversion WITH (HOLDLOCK)
                ON conversion.ProductId = product.Id AND conversion.UnitMeasureId = @UnitMeasureId
            WHERE product.Id = @ProductId
            OPTION (FORCE ORDER);
            """;
        using var reader = SqlHelper.ExecuteReader(connection, sql, new Dictionary<string, object?>
        {
            ["@ProductId"] = productId,
            ["@UnitMeasureId"] = unitMeasureId
        });
        if (!reader.Read() || reader.IsDBNull(1))
            throw new ValidationError("UnknownProductUnit", "The selected unit of measure is unavailable for this product.");

        var baseUnitMeasureId = reader.GetInt32(0);
        var factor = reader.GetDecimal(1);
        if (factor <= 0)
            throw new ValidationError("InvalidConversionFactor", "The product conversion factor must be positive.");

        // Multiplying two decimal(19, _) operands can exceed decimal's 29-digit significand.
        // Retain all digits until the base-unit scale and range have been checked.
        var scaledInput = (BigInteger)(inputQuantity * QuantityScale);
        var scaledFactor = (BigInteger)(factor * FactorScale);
        var scaledBase = BigInteger.DivRem(scaledInput * scaledFactor, FactorScale, out var remainder);
        if (scaledBase > (BigInteger)(MaxQuantity * QuantityScale))
            throw new ValidationError("BaseQuantityOverflow", "The converted base quantity is outside the supported range.");
        if (!remainder.IsZero)
            throw new ValidationError("InexactBaseQuantity", "The converted base quantity requires more than six decimal places.");

        return new ProductUnitSnapshot(inputQuantity, unitMeasureId, baseUnitMeasureId, factor,
            (decimal)scaledBase / QuantityScale);
    }
}
