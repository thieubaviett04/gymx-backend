namespace GymX.Application.Modules.Payroll.DTOs.Response;

public sealed class MonthlyAttendanceSummaryDto
{
    public Guid? PeriodId { get; init; }
    public string? PeriodStatus { get; init; }
    public int Month { get; init; }
    public int Year { get; init; }
    public bool IsLive { get; init; }
    public int TotalEmployees { get; init; }
    public decimal TotalSalary { get; init; }
    public IReadOnlyCollection<PayslipSummaryDto> Items { get; init; } = [];
}
