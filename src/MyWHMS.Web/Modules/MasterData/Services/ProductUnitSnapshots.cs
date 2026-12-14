using System.Data;
using System.Numerics;
using MyWHMS.Common;
using Serenity;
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

    /// <summary>Estimates a conversion without retaining locks for a business write.</summary>
    public static ProductUnitSnapshot Preview(IDbConnection connection, int productId, int unitMeasureId,
        decimal inputQuantity, ITextLocalizer localizer)
    {
        ArgumentNullException.ThrowIfNull(connection);
        ValidateInputQuantity(inputQuantity, localizer);

        var sql = connection.GetDialect().ServerType == "Postgres" ? """
            SELECT product."BaseUnitMeasureId",
                CASE WHEN product."BaseUnitMeasureId" = @UnitMeasureId THEN CAST(1 AS numeric(19, 9))
                    ELSE conversion."Factor" END
            FROM dbo."Product" AS product
            LEFT JOIN dbo."ProductUnitConversion" AS conversion
                ON conversion."ProductId" = product."Id" AND conversion."UnitMeasureId" = @UnitMeasureId
            WHERE product."Id" = @ProductId;
            """ : """
            SELECT product.BaseUnitMeasureId,
                CASE WHEN product.BaseUnitMeasureId = @UnitMeasureId THEN CAST(1 AS decimal(19, 9))
                    ELSE conversion.Factor END
            FROM dbo.Product AS product
            LEFT JOIN dbo.ProductUnitConversion AS conversion
                ON conversion.ProductId = product.Id AND conversion.UnitMeasureId = @UnitMeasureId
            WHERE product.Id = @ProductId;
            """;
        using var reader = SqlHelper.ExecuteReader(connection, sql, new Dictionary<string, object?>
        {
            ["@ProductId"] = productId,
            ["@UnitMeasureId"] = unitMeasureId
        });
        if (!reader.Read() || reader.IsDBNull(1))
            throw new ValidationError("UnknownProductUnit", ProductUnitSnapshotValidation.UnknownProductUnit.ToString(localizer));

        return ConvertQuantity(inputQuantity, unitMeasureId, reader.GetInt32(0), reader.GetDecimal(1), localizer);
    }

    /// <summary>Captures the conversion for persistence in the same active transaction.</summary>
    public static ProductUnitSnapshot Capture(IUnitOfWork unitOfWork, int productId, int unitMeasureId,
        decimal inputQuantity, ITextLocalizer localizer) =>
        Capture(unitOfWork, productId, unitMeasureId, inputQuantity, localizer, allowZero: false);

    internal static ProductUnitSnapshot CaptureCount(IUnitOfWork unitOfWork, int productId, int unitMeasureId,
        decimal inputQuantity, ITextLocalizer localizer) =>
        Capture(unitOfWork, productId, unitMeasureId, inputQuantity, localizer, allowZero: true);

    internal static ProductUnitSnapshot FromFrozenFactor(decimal inputQuantity, int unitMeasureId,
        int baseUnitMeasureId, decimal factor, ITextLocalizer localizer)
    {
        ValidateInputQuantity(inputQuantity, localizer);
        return ConvertQuantity(inputQuantity, unitMeasureId, baseUnitMeasureId, factor, localizer);
    }

    private static ProductUnitSnapshot Capture(IUnitOfWork unitOfWork, int productId, int unitMeasureId,
        decimal inputQuantity, ITextLocalizer localizer, bool allowZero)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        ValidateInputQuantity(inputQuantity, localizer, allowZero);

        // Lock the parent before the alternate conversion, in the same order as setup changes.
        var baseUnit = ProductUnitConfiguration.LockBaseUnitForCapture(connection, productId);
        if (baseUnit is null)
            throw new ValidationError("UnknownProductUnit", ProductUnitSnapshotValidation.UnknownProductUnit.ToString(localizer));

        var factor = baseUnit == unitMeasureId
            ? 1m
            : connection.Query<decimal?>(connection.GetDialect().ServerType == "Postgres" ? """
                SELECT "Factor" FROM dbo."ProductUnitConversion"
                WHERE "ProductId" = @productId AND "UnitMeasureId" = @unitMeasureId FOR SHARE;
                """ : """
                SELECT Factor FROM dbo.ProductUnitConversion WITH (HOLDLOCK)
                WHERE ProductId = @productId AND UnitMeasureId = @unitMeasureId;
                """, new { productId, unitMeasureId }).SingleOrDefault();
        if (factor is null)
            throw new ValidationError("UnknownProductUnit", ProductUnitSnapshotValidation.UnknownProductUnit.ToString(localizer));

        return ConvertQuantity(inputQuantity, unitMeasureId, baseUnit.Value, factor.Value, localizer);
    }

    private static void ValidateInputQuantity(decimal inputQuantity, ITextLocalizer localizer, bool allowZero = false)
    {
        if (inputQuantity is < 0m or > MaxQuantity || (inputQuantity == 0m && !allowZero) ||
            decimal.Round(inputQuantity, 6) != inputQuantity)
            throw new ValidationError("InvalidInputQuantity", ProductUnitSnapshotValidation.InvalidInputQuantity.ToString(localizer));
    }

    private static ProductUnitSnapshot ConvertQuantity(decimal inputQuantity, int unitMeasureId, int baseUnitMeasureId,
        decimal factor, ITextLocalizer localizer)
    {
        if (factor <= 0)
            throw new ValidationError("InvalidConversionFactor", ProductUnitSnapshotValidation.InvalidConversionFactor.ToString(localizer));

        // Multiplying two decimal(19, _) operands can exceed decimal's 29-digit significand.
        // Retain all digits until the base-unit scale and range have been checked.
        var scaledInput = (BigInteger)(inputQuantity * QuantityScale);
        var scaledFactor = (BigInteger)(factor * FactorScale);
        var scaledBase = BigInteger.DivRem(scaledInput * scaledFactor, FactorScale, out var remainder);
        if (scaledBase > (BigInteger)(MaxQuantity * QuantityScale))
            throw new ValidationError("BaseQuantityOverflow", ProductUnitSnapshotValidation.BaseQuantityOverflow.ToString(localizer));
        if (!remainder.IsZero)
            throw new ValidationError("InexactBaseQuantity", ProductUnitSnapshotValidation.InexactBaseQuantity.ToString(localizer));

        return new ProductUnitSnapshot(inputQuantity, unitMeasureId, baseUnitMeasureId, factor,
            (decimal)scaledBase / QuantityScale);
    }
}

internal static class ProductUnitConfiguration
{
    internal static int? LockBaseUnitForCapture(IDbConnection connection, int productId)
    {
        RequireReadCommitted(connection);
        return connection.Query<int?>(connection.GetDialect().ServerType == "Postgres"
            ? "SELECT \"BaseUnitMeasureId\" FROM dbo.\"Product\" WHERE \"Id\" = @productId FOR SHARE;"
            : "SELECT BaseUnitMeasureId FROM dbo.Product WITH (HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;",
            new { productId }).SingleOrDefault();
    }

    internal static int? LockBaseUnitForChange(IUnitOfWork unitOfWork, int productId)
    {
        var connection = BusinessUnitOfWork.RequireActiveConnection(unitOfWork);
        RequireReadCommitted(connection);
        return connection.Query<int?>(connection.GetDialect().ServerType == "Postgres"
            ? "SELECT \"BaseUnitMeasureId\" FROM dbo.\"Product\" WHERE \"Id\" = @productId FOR UPDATE;"
            : "SELECT BaseUnitMeasureId FROM dbo.Product WITH (UPDLOCK, HOLDLOCK, ROWLOCK, INDEX(1)) WHERE Id = @productId;",
            new { productId }).SingleOrDefault();
    }

    internal static void RequireReadCommitted(IDbConnection connection)
    {
        if (connection.GetDialect().ServerType != "Postgres")
            return;

        // SET TRANSACTION can change server isolation while Npgsql retains its
        // original property. Parent-lock rereads require the actual current view.
        if (connection.GetCurrentActualTransaction()?.IsolationLevel != IsolationLevel.ReadCommitted ||
            SqlHelper.ExecuteScalar(connection, "SHOW transaction_isolation") is not string isolation ||
            isolation != "read committed")
            throw new NotSupportedException("PostgreSQL catalog configuration requires ReadCommitted isolation.");
    }
}

[NestedLocalTexts(Prefix = "WHMS.Validation.")]
internal static class ProductUnitSnapshotValidation
{
    public static readonly LocalText InvalidInputQuantity = "Enter a positive quantity within the supported range and precision.";
    public static readonly LocalText UnknownProductUnit = "The selected unit of measure is unavailable for this product.";
    public static readonly LocalText InvalidConversionFactor = "The product conversion factor must be positive.";
    public static readonly LocalText BaseQuantityOverflow = "The converted base quantity is outside the supported range.";
    public static readonly LocalText InexactBaseQuantity = "The converted base quantity requires more than six decimal places.";
}
