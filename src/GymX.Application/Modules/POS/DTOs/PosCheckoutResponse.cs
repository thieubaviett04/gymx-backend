using GymX.Application.Modules.Payments.DTOs;
using GymX.Domain.Constants;

namespace GymX.Application.Modules.POS.DTOs;

public class PosCheckoutResponse
{
    public Guid InvoiceId { get; set; }
    public string InvoiceNumber { get; set; } = string.Empty;
    public string InvoiceStatus { get; set; } = Domain.Constants.InvoiceStatus.Paid;
    public decimal TotalAmount { get; set; }
    public string PaymentMethod { get; set; } = string.Empty;
    public DateTime IssuedAt { get; set; }
    public string? CustomerName { get; set; }
    public string? CustomerPhone { get; set; }
    public List<DayTicketDto> DayTicketsCreated { get; set; } = [];
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}
