using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.ContractCancellations.DTOs.Response;

public sealed class CancellationTicketDetailDto : CancellationTicketSummaryDto
{
    public string? RefundPaymentMethod { get; set; }
    public Guid? ExpenseId { get; set; }
    public string? Note { get; set; }
    public string PreviousPackageStatus { get; set; } = string.Empty;
    public DateTime? RevokedAt { get; set; }
    public string? RevokedByName { get; set; }
    public string? RevokeReason { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}
