using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Packages;

namespace GymX.Application.Modules.Payments.DTOs;

public class PaymentGatewayInfoDto
{
    public long OrderCode { get; set; }
    public string CheckoutUrl { get; set; } = string.Empty;
    public string QrCode { get; set; } = string.Empty;
    public string PaymentLinkId { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public DateTime? ExpiresAt { get; set; }
}

public class PaymentStatusDto
{
    public long OrderCode { get; set; }
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceStatus { get; set; } = string.Empty;
    public string PaymentStatus { get; set; } = string.Empty;
    public string GatewayStatus { get; set; } = string.Empty;
    public decimal Amount { get; set; }
    public string ReferenceType { get; set; } = string.Empty;
    public Guid ReferenceId { get; set; }
    public string? CustomerName { get; set; }
    public DateTime? PaidAt { get; set; }
}

public record PackageRenewalPaymentPayload(
    DateOnly NewEndDate,
    int? AdditionalSessions,
    decimal Price);

public record PackageFreezePaymentPayload(
    Guid FreezeTicketId,
    bool ActivateImmediately);

public record PosPaymentPayload(
    List<Guid> DayTicketIds);

public static class OrderCodeGenerator
{
    private static long _lastOrderCode;

    public static long NextOrderCode()
    {
        var candidate = long.Parse(DateTimeOffset.UtcNow.ToString("yyMMddHHmmssfff"));
        while (true)
        {
            var previous = Volatile.Read(ref _lastOrderCode);
            var next = candidate > previous ? candidate : previous + 1;
            if (Interlocked.CompareExchange(ref _lastOrderCode, next, previous) == previous)
            {
                return next;
            }
        }
    }
}

public static class PaymentGatewayHelper
{
    private static readonly HashSet<string> VietQrAliases = new(StringComparer.OrdinalIgnoreCase)
    {
        PaymentMethodType.VietQr,
        "ONLINE_GATEWAY",
        "QR",
        "QR_CODE",
        "PAYOS"
    };

    public static bool IsOnlineGateway(string? paymentMethod)
        => !string.IsNullOrWhiteSpace(paymentMethod) &&
           VietQrAliases.Contains(paymentMethod.Trim());

    public static bool IsSupportedPaymentMethod(string? paymentMethod)
        => !string.IsNullOrWhiteSpace(paymentMethod) &&
           (string.Equals(paymentMethod.Trim(), PaymentMethodType.Cash, StringComparison.OrdinalIgnoreCase)
            || VietQrAliases.Contains(paymentMethod.Trim()));

    public static string NormalizePaymentMethod(string? paymentMethod)
        => IsOnlineGateway(paymentMethod) ? PaymentMethodType.VietQr : PaymentMethodType.Cash;

    public static async Task<string> ResolvePackageReferenceTypeAsync(
        IPackageRepository packageRepository,
        Package? package,
        CancellationToken cancellationToken = default)
    {
        if (package is null)
        {
            return InvoiceReferenceType.Package;
        }

        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(package.Id, cancellationToken);
        return IsPersonalTrainingPackage(
            packageDetail?.CategoryCode,
            packageDetail?.CategoryName,
            package.PackageCode,
            package.Name)
            ? InvoiceReferenceType.PtSession
            : InvoiceReferenceType.Package;
    }

    public static bool IsPersonalTrainingPackage(
        string? categoryCode,
        string? categoryName,
        string? packageCode,
        string? packageName)
        => ContainsPersonalTrainingKeyword(categoryCode)
           || ContainsPersonalTrainingKeyword(categoryName)
           || ContainsPersonalTrainingKeyword(packageCode)
           || ContainsPersonalTrainingKeyword(packageName);

    private static bool ContainsPersonalTrainingKeyword(string? rawValue)
    {
        if (string.IsNullOrWhiteSpace(rawValue))
        {
            return false;
        }

        var normalized = rawValue.Trim().ToUpperInvariant();
        if (normalized.Contains("PERSONAL TRAIN", StringComparison.Ordinal)
            || normalized.Contains("HUẤN LUYỆN VIÊN", StringComparison.Ordinal))
        {
            return true;
        }

        var tokens = normalized.Split(
            [' ', '_', '-', '/', ':', '.', ',', '(', ')'],
            StringSplitOptions.RemoveEmptyEntries);

        return tokens.Any(token =>
            token == "PT"
            || (token.StartsWith("PT", StringComparison.Ordinal)
                && token.Length > 2
                && char.IsDigit(token[2])));
    }

    public static PaymentGatewayInfoDto ToInfoDto(CreatePaymentResponse response, Invoice invoice, decimal amount)
        => new()
        {
            OrderCode = response.OrderCode,
            CheckoutUrl = response.CheckoutUrl,
            QrCode = response.QrCode,
            PaymentLinkId = response.PaymentLinkId,
            Status = invoice.Status,
            InvoiceId = invoice.Id,
            InvoiceNumber = invoice.InvoiceNumber,
            Amount = amount,
            ExpiresAt = response.ExpiresAt
        };
}
