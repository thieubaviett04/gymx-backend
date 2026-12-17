namespace GymX.Application.Modules.ContractCancellations.DTOs.Response;

public class CancellationTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid MemberPackageId { get; set; }
    public string? ContractNumber { get; set; }
    public Guid MemberId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string MemberName { get; set; } = string.Empty;
    public string? MemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string CancelDate { get; set; } = string.Empty;
    public decimal TotalPaidSnapshot { get; set; }
    public decimal UsedValueSnapshot { get; set; }
    public decimal CancelFee { get; set; }
    public decimal NetCollectableFee { get; set; }
    public decimal PaidAmount { get; set; }
    public string? PaymentMethod { get; set; }
    public Guid? InvoiceId { get; set; }
    public decimal RefundAmount { get; set; }
    public string? RefundDate { get; set; }
    public string? Reason { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}
