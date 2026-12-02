namespace GymX.Application.Modules.Members.Helpers;

public static class VatPricingHelper
{
    public static (decimal PreVatAmount, decimal VatAmount, decimal TotalWithVat) Calculate(
        decimal baseAfterDiscount,
        bool applyVat,
        decimal vatPercent,
        bool priceIncludesVat)
    {
        if (baseAfterDiscount <= 0)
        {
            return (0m, 0m, 0m);
        }

        if (!applyVat || vatPercent <= 0)
        {
            var rounded = Math.Round(baseAfterDiscount, 0, MidpointRounding.AwayFromZero);
            return (rounded, 0m, rounded);
        }

        if (priceIncludesVat)
        {
            var preVat = Math.Round(baseAfterDiscount / (1m + vatPercent / 100m), 0, MidpointRounding.AwayFromZero);
            var vat = baseAfterDiscount - preVat;
            return (preVat, vat, baseAfterDiscount);
        }

        var pre = Math.Round(baseAfterDiscount, 0, MidpointRounding.AwayFromZero);
        var vatAmt = Math.Round(pre * vatPercent / 100m, 0, MidpointRounding.AwayFromZero);
        return (pre, vatAmt, pre + vatAmt);
    }

    public static string GenerateTicketCode(string prefix)
    {
        var datePart = DateTime.UtcNow.AddHours(7).ToString("yyyyMMdd");
        var randomPart = Guid.NewGuid().ToString("N")[..6].ToUpperInvariant();
        return $"{prefix}-{datePart}-{randomPart}";
    }
}
