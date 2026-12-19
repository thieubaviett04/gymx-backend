namespace GymX.Infrastructure.Options;

public class PayOSOptions
{
    public const string SectionName = "PayOS";

    public int QrExpirationSeconds { get; set; } = 300;
    public string ClientId { get; set; } = string.Empty;
    public string ApiKey { get; set; } = string.Empty;
    public string ChecksumKey { get; set; } = string.Empty;

    public string ReturnUrl { get; set; } = "http://localhost:3000/payment/result";
    public string CancelUrl { get; set; } = "http://localhost:3000/payment/cancel";
}
