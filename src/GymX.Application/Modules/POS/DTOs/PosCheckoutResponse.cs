using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.POS.DTOs;

public class PosCheckoutResponse
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceStatus { get; set; } = Domain.Constants.InvoiceStatus.Paid;
    public decimal Subtotal { get; set; }
    public decimal VatAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public List<DayTicketDto> DayTicketsCreated { get; set; } = [];
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}

public class DayTicketPaymentResultDto
{
    public Guid TicketId { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public Guid? InvoiceId { get; set; }
    public string? InvoiceNumber { get; set; }
    public decimal TotalAmount { get; set; }
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}
