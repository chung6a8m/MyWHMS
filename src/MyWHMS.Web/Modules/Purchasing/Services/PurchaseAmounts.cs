using System.Numerics;

namespace MyWHMS.Purchasing;

internal sealed class PurchaseAmounts(ITextLocalizer localizer)
{
    internal const decimal MaxQuantityOrPrice = 9999999999999.999999m;
    private const decimal MaxAmount = 9999999999999999999999.999999m;
    private const int MoneyScale = 1_000_000;
    private const int FactorScale = 1_000_000_000;
    private static readonly BigInteger MaxScaledAmount = Scale(MaxAmount);

    internal decimal Line(decimal quantity, decimal unitPrice) =>
        RoundMoney(Scale(quantity) * Scale(unitPrice), MoneyScale);

    internal decimal Tax(decimal subtotal, decimal rate) =>
        RoundMoney(Scale(subtotal) * Scale(rate), 100 * MoneyScale);

    internal decimal CumulativeReceipt(decimal baseQuantity, decimal unitPrice, decimal factor) =>
        RoundMoney(Scale(baseQuantity) * Scale(unitPrice) * (FactorScale / MoneyScale), (BigInteger)(factor * FactorScale));

    internal decimal Add(decimal left, decimal right) => ToAmount(Scale(left) + Scale(right));

    internal ValidationError InvalidAmount() => new(nameof(PurchaseValidation.PurchaseAmountOverflow),
        PurchaseValidation.PurchaseAmountOverflow.ToString(localizer));

    private decimal RoundMoney(BigInteger numerator, BigInteger denominator)
    {
        var quotient = BigInteger.DivRem(numerator, denominator, out var remainder);
        var twiceRemainder = remainder * 2;
        if (twiceRemainder > denominator || (twiceRemainder == denominator && !quotient.IsEven))
            quotient++;
        return ToAmount(quotient);
    }

    private decimal ToAmount(BigInteger amount)
    {
        if (amount < 0 || amount > MaxScaledAmount)
            throw InvalidAmount();
        return (decimal)amount / MoneyScale;
    }

    private static BigInteger Scale(decimal value) => (BigInteger)(value * MoneyScale);
}
