using GymX.Application.Modules.Contracts.DTOs.Response;

namespace GymX.Application.Modules.ContractTransfers.DTOs.Response;

public sealed class TransferTicketDetailDto : TransferTicketSummaryDto
{
    public Guid? SequentialPackageId { get; set; }
    public decimal SourcePaidSnapshot { get; set; }
    public decimal UsedValueSnapshot { get; set; }
    public decimal RemainingValueSnapshot { get; set; }
    public string NewStartDate { get; set; } = string.Empty;
    public string NewEndDate { get; set; } = string.Empty;
    public decimal TransferFee { get; set; }
    public decimal TrainerUpgradeFee { get; set; }
    public bool ApplyVat { get; set; }
    public decimal VatPercent { get; set; }
    public decimal VatAmount { get; set; }
    public bool PriceIncludesVat { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public bool ActivateImmediately { get; set; }
    public DateTime? CancelledAt { get; set; }
    public string? CancelReason { get; set; }
    public string? CancelledByName { get; set; }
    public TicketContractImpactDto ContractImpact { get; set; } = new();
    public List<TicketInvoiceItemDto> Invoices { get; set; } = [];
}
