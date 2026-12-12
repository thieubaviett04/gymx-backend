using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Contracts;

namespace GymX.Domain.Entities.Members;

public class ConsultationRequest : EntityAuditBase, ISoftDelete
{
    public string RequestCode { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public Guid? InterestedPackageId { get; private set; }
    public string? InterestedPackageName { get; private set; }
    public Guid? InterestedTrainerId { get; private set; }
    public string? InterestedTrainerName { get; private set; }
    public string PreferredTimeSlot { get; private set; } = ConsultationTimeSlot.Flexible;
    public string? Note { get; private set; }
    public string Status { get; private set; } = ConsultationStatus.New;
    public Guid? HandledByEmployeeId { get; private set; }
    public string? HandledByName { get; private set; }
    public DateTime? HandledAt { get; private set; }
    public string? StaffNote { get; private set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    protected ConsultationRequest() { }

    public static ConsultationRequest Create(
        string requestCode,
        string fullName,
        string phoneNumber,
        string? email,
        Guid? interestedPackageId,
        string? interestedPackageName,
        Guid? interestedTrainerId,
        string? interestedTrainerName,
        string preferredTimeSlot,
        string? note)
    {
        return new ConsultationRequest
        {
            RequestCode = requestCode,
            FullName = fullName,
            PhoneNumber = phoneNumber,
            Email = email,
            InterestedPackageId = interestedPackageId,
            InterestedPackageName = interestedPackageName,
            InterestedTrainerId = interestedTrainerId,
            InterestedTrainerName = interestedTrainerName,
            PreferredTimeSlot = preferredTimeSlot,
            Note = note,
            Status = ConsultationStatus.New
        };
    }

    public void UpdateConsultation(
        string nextStatus,
        Guid? handledByEmployeeId,
        string? handledByName,
        string? staffNote)
    {
        Status = nextStatus;
        HandledByEmployeeId = handledByEmployeeId;
        HandledByName = handledByName;
        HandledAt = DateTime.UtcNow;
        StaffNote = string.IsNullOrWhiteSpace(staffNote) ? StaffNote : staffNote.Trim();
    }
}
