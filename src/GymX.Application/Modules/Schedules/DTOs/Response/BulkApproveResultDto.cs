namespace GymX.Application.Modules.Schedules.DTOs.Response;

public class BulkApproveResultItemDto
{
    public Guid ScheduleId { get; set; }
    public bool Success { get; set; }
    public string? ErrorCode { get; set; }
}

public class BulkApproveResultDto
{
    public int TotalRequested { get; set; }
    public int ApprovedCount { get; set; }
    public int FailedCount { get; set; }
    public List<BulkApproveResultItemDto> Items { get; set; } = [];
}
