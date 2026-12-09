using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.Contracts.DTOs.Response;

public sealed class TicketPaymentResultDto
{
    public Guid TicketId { get; set; }
    public string TicketType { get; set; } = string.Empty;
    public string TicketCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}
