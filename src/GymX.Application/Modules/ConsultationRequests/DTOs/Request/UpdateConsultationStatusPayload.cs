namespace GymX.Application.Modules.ConsultationRequests.DTOs.Request;

public class UpdateConsultationStatusPayload
{
    public string Status { get; set; } = string.Empty;
    public string? StaffNote { get; set; }
}
