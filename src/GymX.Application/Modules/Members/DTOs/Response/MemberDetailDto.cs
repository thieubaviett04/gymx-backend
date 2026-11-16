namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberDetailDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public string? DateOfBirth { get; set; }
    public string? Gender { get; set; }
    public string? Address { get; set; }
    public string? EmergencyContactName { get; set; }
    public string? EmergencyContactPhone { get; set; }
    public string? HealthNote { get; set; }
    public string Status { get; set; } = string.Empty;
    public string JoinedAt { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
    public MemberPackageDetailDto? ActivePackage { get; set; }
    public int TotalCheckins { get; set; }
    public string? LastCheckinAt { get; set; }
}
