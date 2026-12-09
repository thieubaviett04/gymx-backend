namespace GymX.Application.Modules.Employees.DTOs.Response;

public class EmployeeCheckinItemDto
{
    public Guid Id { get; set; }
    public Guid WorkScheduleId { get; set; }
    public Guid EmployeeId { get; set; }
    public string EmployeeCode { get; set; } = string.Empty;
    public string EmployeeName { get; set; } = string.Empty;
    public string? EmployeePhone { get; set; }
    public string? EmployeeEmail { get; set; }
    public string? EmployeeAvatarUrl { get; set; }
    public string Position { get; set; } = string.Empty;

    public DateOnly WorkDate { get; set; }
    public Guid ShiftId { get; set; }
    public string ShiftName { get; set; } = string.Empty;
    public string? ShiftCode { get; set; }
    public TimeOnly? ShiftStartTime { get; set; }
    public TimeOnly? ShiftEndTime { get; set; }
    public string? ShiftColor { get; set; }
    public int ScheduledMinutes { get; set; }

    public DateTime? CheckInAt { get; set; }
    public DateTime? CheckOutAt { get; set; }
    public string? CheckInMethod { get; set; }
    public string? CheckOutMethod { get; set; }
    public int LateMinutes { get; set; }
    public int EarlyLeaveMinutes { get; set; }
    public int? ActualWorkMinutes { get; set; }
    public int? OvertimeMinutes { get; set; }

    public string Status { get; set; } = string.Empty;
    public string RawStatus { get; set; } = string.Empty;
    public string ScheduleStatus { get; set; } = string.Empty;
    public string? Note { get; set; }
    public string? ScheduleNote { get; set; }
    public string? ApprovedByName { get; set; }
    public DateTime? ApprovedAt { get; set; }
    public DateTime CreatedDate { get; set; }
    public DateTime? LastModifiedDate { get; set; }
}
