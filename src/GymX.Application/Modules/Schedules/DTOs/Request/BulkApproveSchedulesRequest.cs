namespace GymX.Application.Modules.Schedules.DTOs.Request;

public class BulkApproveSchedulesRequest
{
    public List<Guid> Ids { get; set; } = [];
}
