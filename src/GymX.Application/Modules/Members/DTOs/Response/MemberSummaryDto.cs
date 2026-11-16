namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberSummaryDto
{
    public Guid Id { get; set; }
    public Guid UserId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? PhoneNumber { get; set; }
    public string? AvatarUrl { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? ActivePackageName { get; set; }
    public string? ActivePackageExpiry { get; set; }
    public string JoinedAt { get; set; } = string.Empty;
    public DateTime CreatedDate { get; set; }
}
