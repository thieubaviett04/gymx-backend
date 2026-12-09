namespace GymX.Application.Modules.Members.DTOs.Request;

public class UpdateMemberProfileRequest
{
    public string? FullName { get; set; }
    public string? Email { get; set; }
    public string? PhoneNumber { get; set; }
    public DateOnly? DateOfBirth { get; set; }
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
    public Guid? ReferredByMemberId { get; set; }
    public string? MemberStatus { get; set; }
}
