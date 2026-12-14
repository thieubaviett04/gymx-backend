using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.Contracts.DTOs.Response;

public class MemberPackageDetailDto
{
    public Guid Id { get; set; }
    public Guid PackageId { get; set; }
    public string PackageName { get; set; } = string.Empty;
    public string PackageCode { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string StartDate { get; set; } = string.Empty;
    public string EndDate { get; set; } = string.Empty;
    public int? TotalSessions { get; set; }
    public int? UsedSessions { get; set; }
    public int? RemainingSessions { get; set; }
    public decimal Price { get; set; }
    public int? FrozenDays { get; set; }
    public string? FrozenFrom { get; set; }
    public string? FrozenUntil { get; set; }
    public string? FreezeReason { get; set; }
    public string? TransferredToMemberId { get; set; }
    public string? TransferredToMemberName { get; set; }
    public Guid? TrainerId { get; set; }
    public string? TrainerName { get; set; }
    public string? ContractNumber { get; set; }
    public string? ContractDate { get; set; }
    public decimal DiscountPercent { get; set; }
    public decimal DiscountAmount { get; set; }
    public int BonusMonths { get; set; }
    public int BonusDays { get; set; }
    public int BonusSessions { get; set; }
    public Guid? SalesEmployeeId { get; set; }
    public string? SalesEmployeeName { get; set; }
    public string? CustomerSignedDate { get; set; }
    public string? Terms { get; set; }
    public decimal? FreezeFee { get; set; }
    public Guid? TicketId { get; set; }
    public string? LastTicketCode { get; set; }
    public decimal? TransferFee { get; set; }
    public string? FeePayer { get; set; }
    public string? Note { get; set; }
    public DateTime CreatedDate { get; set; }
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
    public ElectronicContractSummaryDto? ElectronicContract { get; set; }
}
