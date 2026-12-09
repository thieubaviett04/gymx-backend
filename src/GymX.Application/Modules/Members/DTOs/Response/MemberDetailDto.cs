using GymX.Application.Modules.Contracts.DTOs.Response;

namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberDetailDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? EmergencyContactRelation { get; set; }
    public string? HealthNote { get; set; }
    public string? NationalId { get; set; }
    public string? Province { get; set; }
    public string? Ward { get; set; }
    public string? CustomerSource { get; set; }
    public Guid? AssignedEmployeeId { get; set; }
    public string? AssignedEmployeeName { get; set; }
    public Guid? ReferredByMemberId { get; set; }
    public string? ReferredByMemberName { get; set; }
    public string Status { get; set; } = string.Empty;
    public string JoinedAt { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public MemberPackageDetailDto? ActivePackage { get; set; }
    public decimal TotalPaid { get; set; }
    public decimal RemainingDebt { get; set; }
    public int TotalCheckins { get; set; }
    public string? LastCheckinAt { get; set; }
    public int? DaysSinceLastCheckin { get; set; }
    public bool HasFaceEnrolled { get; set; }
    public int ViolationCount { get; set; }
    public string CurrentViolationPolicy { get; set; } = string.Empty;
    public int NextViolationCount { get; set; }
    public string SuggestedViolationPolicy { get; set; } = string.Empty;
    public string? ViolationSuspendedFrom { get; set; }
    public string? ViolationSuspendedUntil { get; set; }
}
