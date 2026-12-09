using GymX.Application.Modules.Contracts.DTOs.Response;

namespace GymX.Application.Modules.ContractRenewals.DTOs.Response;

public sealed class RenewalTicketDetailDto : RenewalTicketSummaryDto
{
    public string PreviousStartDate { get; set; } = string.Empty;
    public string NewStartDate { get; set; } = string.Empty;
    public decimal BasePrice { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public string? Note { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}
