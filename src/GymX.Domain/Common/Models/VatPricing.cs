namespace GymX.Domain.Common.Models;

public sealed class VatPricing : ValueObject
{
    public decimal PreVatAmount { get; }
    public decimal VatAmount { get; }
    public decimal TotalWithVat { get; }

    private VatPricing(decimal preVatAmount, decimal vatAmount, decimal totalWithVat)
    {
        PreVatAmount = preVatAmount;
        VatAmount = vatAmount;
        TotalWithVat = totalWithVat;
    }

    public static VatPricing Calculate(
        decimal baseAfterDiscount,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat)
    {
        if (baseAfterDiscount <= 0m)
        {
            return new VatPricing(0m, 0m, 0m);
        }

        if (!applyVat || vatPercent <= 0m)
        {
            var rounded = Math.Round(baseAfterDiscount, 0, MidpointRounding.AwayFromZero);
            return new VatPricing(rounded, 0m, rounded);
        }

        if (priceIncludesVat)
        {
            var preVat = Math.Round(baseAfterDiscount / (1m + vatPercent / 100m), 0, MidpointRounding.AwayFromZero);
            var vat = baseAfterDiscount - preVat;
            return new VatPricing(preVat, vat, baseAfterDiscount);
        }

        var pre = Math.Round(baseAfterDiscount, 0, MidpointRounding.AwayFromZero);
        var vatAmt = Math.Round(pre * vatPercent / 100m, 0, MidpointRounding.AwayFromZero);
        return new VatPricing(pre, vatAmt, pre + vatAmt);
    }

    protected override IEnumerable<object> GetEqualityComponents()
    {
        yield return PreVatAmount;
        yield return VatAmount;
        yield return TotalWithVat;
    }
}
