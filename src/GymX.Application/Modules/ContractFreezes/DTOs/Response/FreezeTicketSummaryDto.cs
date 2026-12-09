namespace GymX.Application.Modules.ContractFreezes.DTOs.Response;

public class FreezeTicketSummaryDto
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
    public int FreezeNumber { get; set; }
    public string FreezeStartDate { get; set; } = string.Empty;
    public string ResumeDate { get; set; } = string.Empty;
    public string? ActualResumeDate { get; set; }
    public int FreezeMonths { get; set; }
    public int FreezeDays { get; set; }
    public int AddedExtensionDays { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Reason { get; set; }
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}
