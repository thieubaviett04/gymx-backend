using GymX.Application.Modules.Payments.DTOs;

namespace GymX.Application.Modules.Members.DTOs.Response;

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
    public DateTime CreatedDate { get; set; }
    public PaymentGatewayInfoDto? PaymentInfo { get; set; }
}
