namespace GymX.Application.Modules.ContractRenewals.DTOs.Response;

public class RenewalTicketSummaryDto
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
    public int RenewalNumber { get; set; }
    public string RenewalType { get; set; } = string.Empty;
    public string ExtensionDate { get; set; } = string.Empty;
    public int AddedMonths { get; set; }
    public int AddedDays { get; set; }
    public int AddedSessions { get; set; }
    public string PreviousEndDate { get; set; } = string.Empty;
    public string NewEndDate { get; set; } = string.Empty;
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}
