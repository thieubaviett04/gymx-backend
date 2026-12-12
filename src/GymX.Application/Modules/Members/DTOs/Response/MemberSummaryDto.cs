namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberSummaryDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ActivePackageName { get; set; }
    public string? ActivePackageExpiry { get; set; }
    public string? NationalId { get; set; }
    public string? CustomerSource { get; set; }
    public Guid? AssignedEmployeeId { get; set; }
    public string? AssignedEmployeeName { get; set; }
    public decimal RemainingDebt { get; set; }
    public int? DaysSinceLastCheckin { get; set; }
    public bool HasFaceEnrolled { get; set; }
    public int ViolationCount { get; set; }
    public string CurrentViolationPolicy { get; set; } = string.Empty;
    public int NextViolationCount { get; set; }
    public string SuggestedViolationPolicy { get; set; } = string.Empty;
    public string JoinedAt { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
}
