namespace GymX.Application.Modules.Members.DTOs.Response;

public class MemberCheckinDto
{
    public Guid Id { get; set; }
    public string CheckinAt { get; set; } = string.Empty;
    public string? CheckoutAt { get; set; }
    public string Method { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? StaffId { get; set; }
    public string? StaffName { get; set; }
}
