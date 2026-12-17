using GymX.Application.Common.Interfaces;
using GymX.Domain.Entities.Finance;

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

    public static PaymentGatewayInfoDto FromGateway(
        CreatePaymentResponse response,
        Invoice invoice,
        decimal amount) => new()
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
