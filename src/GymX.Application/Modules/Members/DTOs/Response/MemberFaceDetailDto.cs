namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberFaceDetailDto
{
    public Guid MemberId { get; set; }
    public Guid UserId { get; set; }
    public string MemberCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public bool HasFaceEnrolled { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? Provider { get; set; }
    public string? ExternalFaceId { get; set; }
    public DateTime? EnrolledAt { get; set; }
    public Guid? EnrolledBy { get; set; }
    public string? EnrolledByName { get; set; }
    public DateTime? UpdatedAt { get; set; }
}
