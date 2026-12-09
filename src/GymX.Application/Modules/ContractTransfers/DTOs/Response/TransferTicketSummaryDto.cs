namespace GymX.Application.Modules.ContractTransfers.DTOs.Response;

public class TransferTicketSummaryDto
{
    public Guid Id { get; set; }
    public string TicketCode { get; set; } = string.Empty;
    public Guid SourceMemberPackageId { get; set; }
    public Guid? TargetMemberPackageId { get; set; }
    public string? SourceContractNumber { get; set; }
    public string? NewContractNumber { get; set; }
    public Guid SourceMemberId { get; set; }
    public string SourceMemberCode { get; set; } = string.Empty;
    public string SourceMemberName { get; set; } = string.Empty;
    public string? SourceMemberPhone { get; set; }
    public Guid TargetMemberId { get; set; }
    public string TargetMemberCode { get; set; } = string.Empty;
    public string TargetMemberName { get; set; } = string.Empty;
    public string? TargetMemberPhone { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string TransferDate { get; set; } = string.Empty;
    public int RemainingDays { get; set; }
    public int? RemainingSessions { get; set; }
    public decimal TransferredDebtAmount { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public decimal RemainingDebt { get; set; }
    public string FeePayer { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? CreatedByName { get; set; }
    public DateTime CreatedDate { get; set; }
}
