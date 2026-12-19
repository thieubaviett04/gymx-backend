namespace GymX.Application.Modules.Analytics.DTOs.Response;

public sealed class DashboardOverviewDto
{
    public DashboardKpiStatsDto KpiStats { get; init; } = new();
    public decimal ChartTotalRevenue { get; init; }
    public IReadOnlyCollection<DashboardChartPointDto> ChartSlots { get; init; } = [];
    public IReadOnlyCollection<DashboardTopPackageDto> TopPackages { get; init; } = [];
    public IReadOnlyCollection<DashboardRecentTransactionDto> RecentTransactions { get; init; } = [];
    public DateTime GeneratedAtUtc { get; init; } = DateTime.UtcNow;
}

public sealed class DashboardKpiStatsDto
{
    public decimal MonthlyRevenue { get; init; }
    public double MonthlyRevenueGrowthRate { get; init; }
    public int ActiveEmployeesCount { get; init; }
    public int ActivePackagesCount { get; init; }
    public int MonthlyViolationsCount { get; init; }
    public int ViolationDeltaFromLastMonth { get; init; }
}

public sealed class DashboardChartPointDto
{
    public string Label { get; init; } = string.Empty;
    public string FullLabel { get; init; } = string.Empty;
    public decimal Revenue { get; init; }
    public bool IsCurrent { get; init; }
}

public sealed class DashboardTopPackageDto
{
    public int Rank { get; init; }
    public string Name { get; init; } = string.Empty;
    public int Count { get; init; }
    public decimal Revenue { get; init; }
    public int Percentage { get; init; }
    public bool IsSpecial { get; init; }
}

public sealed class DashboardRecentTransactionDto
{
    public string Id { get; init; } = string.Empty;
    public string CustomerName { get; init; } = string.Empty;
    public string? CustomerPhone { get; init; }
    public string Code { get; init; } = string.Empty;
    public string PackageName { get; init; } = string.Empty;
    public string? PaymentMethod { get; init; }
    public string Time { get; init; } = string.Empty;
    public decimal Amount { get; init; }
    public string Status { get; init; } = "completed";
    public string StatusText { get; init; } = "Thành công";
}
