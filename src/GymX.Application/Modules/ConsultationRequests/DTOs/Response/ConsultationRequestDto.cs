namespace GymX.Application.Modules.ConsultationRequests.DTOs.Response;

public class ConsultationRequestDto
{
    public Guid Id { get; set; }
    public string RequestCode { get; set; } = string.Empty;
    public string FullName { get; set; } = string.Empty;
    public string PhoneNumber { get; set; } = string.Empty;
    public string? Email { get; set; }
    public Guid? InterestedPackageId { get; set; }
    public string? InterestedPackageName { get; set; }
    public Guid? InterestedTrainerId { get; set; }
    public string? InterestedTrainerName { get; set; }
    public string PreferredTimeSlot { get; set; } = string.Empty;
    public DateTime? AppointmentAt { get; set; }
    public string Source { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string Status { get; set; } = string.Empty;
    public Guid? HandledByEmployeeId { get; set; }
    public string? HandledByName { get; set; }
    public DateTime? HandledAt { get; set; }
    public string? StaffNote { get; set; }
    public DateTime CreatedDate { get; set; }
    public bool EmailNotificationSent { get; set; }
}

public class ConsultationPagedResponseDto
{
    public IReadOnlyList<ConsultationRequestDto> Items { get; set; } = [];
    public int PageIndex { get; set; }
    public int PageSize { get; set; }
    public long TotalCount { get; set; }
    public int TotalPages { get; set; }
    public bool HasPreviousPage { get; set; }
    public bool HasNextPage { get; set; }
    public int PendingCount { get; set; }
    public int ConfirmedCount { get; set; }
    public int RejectedCount { get; set; }
}
