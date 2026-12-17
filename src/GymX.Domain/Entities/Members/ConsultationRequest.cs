using System.Text.RegularExpressions;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Contracts;
using GymX.Domain.Errors;

namespace GymX.Domain.Entities.Members;

public partial class ConsultationRequest : EntityAuditBase, ISoftDelete
{
    private const int OpeningMinutes = 5 * 60 + 30;
    private const int ClosingMinutes = 22 * 60 + 30;

    [GeneratedRegex(@"^0[35789]\d{8}$")]
    private static partial Regex VnPhoneRegex();

    public string RequestCode { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public string PhoneNumber { get; private set; } = string.Empty;
    public string? Email { get; private set; }
    public Guid? InterestedPackageId { get; private set; }
    public string? InterestedPackageName { get; private set; }
    public Guid? InterestedTrainerId { get; private set; }
    public string? InterestedTrainerName { get; private set; }
    public string PreferredTimeSlot { get; private set; } = ConsultationTimeSlot.Flexible;
    public DateTime? AppointmentAt { get; private set; }
    public string Source { get; private set; } = ConsultationSource.Website;
    public string? Note { get; private set; }
    public string Status { get; private set; } = ConsultationStatus.Pending;
    public Guid? HandledByEmployeeId { get; private set; }
    public string? HandledByName { get; private set; }
    public DateTime? HandledAt { get; private set; }
    public string? StaffNote { get; private set; }

    public bool IsDeleted { get; set; }
    public DateTime? DeletedDate { get; set; }

    protected ConsultationRequest() { }

    public static Result<string> NormalizeAndValidatePhone(string rawPhone)
    {
        var cleaned = rawPhone.Trim()
            .Replace(" ", string.Empty)
            .Replace(".", string.Empty)
            .Replace("-", string.Empty);

        if (cleaned.StartsWith("+84", StringComparison.Ordinal))
        {
            cleaned = "0" + cleaned[3..];
        }
        else if (cleaned.StartsWith("84", StringComparison.Ordinal) && cleaned.Length == 11)
        {
            cleaned = "0" + cleaned[2..];
        }

        return VnPhoneRegex().IsMatch(cleaned)
            ? Result.Success(cleaned)
            : Result.Failure<string>(ConsultationErrors.InvalidPhoneNumber);
    }

    public static Result<(DateTime? AppointmentAtUtc, string PreferredTimeSlot)> ResolveSchedule(
        DateTime? rawAppointment,
        string? rawPreferredTimeSlot,
        DateTime utcNow)
    {
        var appointmentAtUtc = NormalizeAppointmentToUtc(rawAppointment);
        if (appointmentAtUtc.HasValue)
        {
            if (appointmentAtUtc.Value < utcNow.AddMinutes(-5))
            {
                return Result.Failure<(DateTime?, string)>(ConsultationErrors.AppointmentInPast);
            }

            var appointmentVn = appointmentAtUtc.Value.AddHours(7);
            var minuteOfDay = appointmentVn.Hour * 60 + appointmentVn.Minute;
            if (minuteOfDay < OpeningMinutes || minuteOfDay > ClosingMinutes)
            {
                return Result.Failure<(DateTime?, string)>(ConsultationErrors.AppointmentOutsideWorkingHours);
            }

            return Result.Success<(DateTime?, string)>((
                appointmentAtUtc,
                ConsultationTimeSlot.ResolveFromVietnamTime(appointmentVn)));
        }

        var normalizedTimeSlot = string.IsNullOrWhiteSpace(rawPreferredTimeSlot)
            ? ConsultationTimeSlot.Flexible
            : rawPreferredTimeSlot.Trim().ToUpperInvariant();

        return ConsultationTimeSlot.IsValid(normalizedTimeSlot)
            ? Result.Success<(DateTime?, string)>((null, normalizedTimeSlot))
            : Result.Failure<(DateTime?, string)>(ConsultationErrors.InvalidTimeSlot);
    }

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
        DateTime? appointmentAt,
        string? note,
        string source = ConsultationSource.Website)
    {
        return new ConsultationRequest
        {
            RequestCode = requestCode,
            FullName = fullName.Trim(),
            PhoneNumber = phoneNumber,
            Email = string.IsNullOrWhiteSpace(email) ? null : email.Trim(),
            InterestedPackageId = string.IsNullOrEmpty(interestedPackageName) ? null : interestedPackageId,
            InterestedPackageName = interestedPackageName,
            InterestedTrainerId = string.IsNullOrEmpty(interestedTrainerName) ? null : interestedTrainerId,
            InterestedTrainerName = interestedTrainerName,
            PreferredTimeSlot = preferredTimeSlot,
            AppointmentAt = appointmentAt,
            Source = ConsultationSource.Normalize(source),
            Note = string.IsNullOrWhiteSpace(note) ? null : note.Trim(),
            Status = ConsultationStatus.Pending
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

    public bool CanDelete() =>
        ConsultationStatus.Normalize(Status) == ConsultationStatus.Rejected;

    public void MarkDeleted()
    {
        IsDeleted = true;
        DeletedDate = DateTime.UtcNow;
    }

    private static DateTime? NormalizeAppointmentToUtc(DateTime? rawAppointment)
    {
        if (!rawAppointment.HasValue)
        {
            return null;
        }

        var value = rawAppointment.Value;
        return value.Kind switch
        {
            DateTimeKind.Utc => value,
            DateTimeKind.Local => value.ToUniversalTime(),
            _ => DateTime.SpecifyKind(value.AddHours(-7), DateTimeKind.Utc)
        };
    }
}
