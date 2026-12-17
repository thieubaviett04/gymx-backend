namespace GymX.Application.Modules.ConsultationRequests.DTOs.Request;

public class CreateConsultationRequestPayload
{
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public Guid? InterestedPackageId { get; set; }
    public Guid? InterestedTrainerId { get; set; }
    public string? PreferredTimeSlot { get; set; }
    public DateTime? AppointmentAt { get; set; }
    public string? Source { get; set; }
    public string? Note { get; set; }
}
