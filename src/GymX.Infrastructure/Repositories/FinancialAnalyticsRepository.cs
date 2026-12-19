using System.Globalization;
using System.Text;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Analytics.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Payroll;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class FinancialAnalyticsRepository(ApplicationDbContext context) : IFinancialAnalyticsRepository
{
    private static readonly CultureInfo VnCulture = new("vi-VN");

    private sealed record InvoiceAnalyticsRow(
        Guid Id,
        decimal TotalAmount,
        DateTime EffectiveAtUtc,
        string ReferenceType);

    private sealed record ExpenseAnalyticsRow(
        Guid Id,
        decimal Amount,
        DateOnly ExpenseDate,
        string Category);

    private static DateTime ToVnDateTime(DateTime dt)
    {
        var utc = dt.Kind == DateTimeKind.Unspecified
            ? DateTime.SpecifyKind(dt, DateTimeKind.Utc)
            : dt.ToUniversalTime();
        return utc.AddHours(7);
    }

    public async Task<RevenueAnalyticsDto> GetRevenueAnalyticsAsync(
        string period,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? metric,
        CancellationToken cancellationToken = default)
    {
        var (startDate, endDate, priorStartDate, priorEndDate) = ResolvePeriodDateRanges(period, fromDate, toDate);

        var periodStartUtc = startDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var periodEndUtc = endDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var priorPeriodStartUtc = priorStartDate.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var priorPeriodEndUtc = priorEndDate.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var currentInvoices = await context.Invoices
            .AsNoTracking()
            .Where(invoice => invoice.Status == InvoiceStatus.Paid &&
                              (invoice.PaidAt ?? invoice.IssuedAt) >= periodStartUtc &&
                              (invoice.PaidAt ?? invoice.IssuedAt) <= periodEndUtc)
            .Select(invoice => new InvoiceAnalyticsRow(
                invoice.Id,
                invoice.TotalAmount,
                invoice.PaidAt ?? invoice.IssuedAt,
                invoice.ReferenceType))
            .ToListAsync(cancellationToken);

        var priorRevenue = await context.Invoices
            .AsNoTracking()
            .Where(invoice => invoice.Status == InvoiceStatus.Paid &&
                              (invoice.PaidAt ?? invoice.IssuedAt) >= priorPeriodStartUtc &&
                              (invoice.PaidAt ?? invoice.IssuedAt) <= priorPeriodEndUtc)
            .SumAsync(invoice => invoice.TotalAmount, cancellationToken);

        var currentExpenses = await context.Expenses
            .AsNoTracking()
            .Where(expense => expense.Status == ExpenseStatus.Confirmed &&
                              expense.ExpenseDate >= startDate &&
                              expense.ExpenseDate <= endDate)
            .Select(expense => new ExpenseAnalyticsRow(
                expense.Id,
                expense.Amount,
                expense.ExpenseDate,
                expense.Category))
            .ToListAsync(cancellationToken);

        var totalRevenue = currentInvoices.Sum(x => x.TotalAmount);
        var totalExpense = currentExpenses.Sum(x => x.Amount);
        var netProfit = totalRevenue - totalExpense;
        var totalTransactions = currentInvoices.Count;
        var averageOrderValue = totalTransactions > 0 ? Math.Round(totalRevenue / totalTransactions, 2) : 0m;

        var revenueGrowthRate = CalculateGrowthRate(totalRevenue, priorRevenue);

        var summary = new FinancialSummaryDto
        {
            TotalRevenue = totalRevenue,
            TotalExpense = totalExpense,
            NetProfit = netProfit,
            TotalTransactions = totalTransactions,
            RevenueGrowthRate = revenueGrowthRate,
            AverageOrderValue = averageOrderValue
        };

        var chartData = BuildChartSlots(period, startDate, endDate, currentInvoices, currentExpenses, totalRevenue);
        var categoryBreakdown = BuildCategoryBreakdown(currentInvoices, totalRevenue);

        return new RevenueAnalyticsDto
        {
            HasData = totalTransactions > 0 || totalExpense > 0,
            Summary = summary,
            ChartData = chartData,
            CategoryBreakdown = categoryBreakdown
        };
    }

    public async Task<DashboardOverviewDto> GetDashboardOverviewAsync(
        string chartPeriod,
        CancellationToken cancellationToken = default)
    {
        var nowVn = DateTime.UtcNow.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);
        var currentMonthStart = new DateOnly(todayVn.Year, todayVn.Month, 1);
        var currentMonthEnd = currentMonthStart.AddMonths(1).AddDays(-1);
        var prevMonthStart = currentMonthStart.AddMonths(-1);
        var prevMonthEnd = currentMonthStart.AddDays(-1);

        var monthStartUtc = currentMonthStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var monthEndUtc = currentMonthEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);
        var prevMonthStartUtc = prevMonthStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var prevMonthEndUtc = prevMonthEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var monthlyRevenue = await context.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Paid &&
                        (i.PaidAt ?? i.IssuedAt) >= monthStartUtc &&
                        (i.PaidAt ?? i.IssuedAt) <= monthEndUtc)
            .SumAsync(i => i.TotalAmount, cancellationToken);

        var prevMonthlyRevenue = await context.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Paid &&
                        (i.PaidAt ?? i.IssuedAt) >= prevMonthStartUtc &&
                        (i.PaidAt ?? i.IssuedAt) <= prevMonthEndUtc)
            .SumAsync(i => i.TotalAmount, cancellationToken);

        var activeEmployeesCount = await context.Employees
            .AsNoTracking()
            .CountAsync(e => !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active, cancellationToken);

        var activePackagesCount = await context.Packages
            .AsNoTracking()
            .CountAsync(p => !p.IsDeleted && p.Status == PackageStatus.Active, cancellationToken);

        var monthlyViolationsCount = await context.Violations
            .AsNoTracking()
            .CountAsync(v => v.Status == ViolationStatus.Confirmed &&
                             v.OccurredAt >= monthStartUtc &&
                             v.OccurredAt <= monthEndUtc, cancellationToken);

        var prevMonthlyViolationsCount = await context.Violations
            .AsNoTracking()
            .CountAsync(v => v.Status == ViolationStatus.Confirmed &&
                             v.OccurredAt >= prevMonthStartUtc &&
                             v.OccurredAt <= prevMonthEndUtc, cancellationToken);

        var mappedAnalyticsPeriod = chartPeriod.ToLowerInvariant() switch
        {
            "day" or "today" => "today",
            "week" or "7days" => "7days",
            "month" or "this_month" => "this_month",
            _ => "this_year"
        };

        var (chartStart, chartEnd, _, _) = ResolvePeriodDateRanges(mappedAnalyticsPeriod, null, null);
        var chartStartUtc = chartStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var chartEndUtc = chartEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);

        var chartInvoices = await context.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Paid &&
                        (i.PaidAt ?? i.IssuedAt) >= chartStartUtc &&
                        (i.PaidAt ?? i.IssuedAt) <= chartEndUtc)
            .Select(i => new InvoiceAnalyticsRow(
                i.Id,
                i.TotalAmount,
                i.PaidAt ?? i.IssuedAt,
                i.ReferenceType))
            .ToListAsync(cancellationToken);

        var chartTotalRevenue = chartInvoices.Sum(x => x.TotalAmount);
        var rawSlots = BuildChartSlots(mappedAnalyticsPeriod, chartStart, chartEnd, chartInvoices, [], chartTotalRevenue);

        var chartSlots = rawSlots.Select(slot =>
        {
            string shortLabel;
            bool isCurrent;

            if (mappedAnalyticsPeriod == "today")
            {
                var hourPrefix = slot.Label.Length >= 2 ? slot.Label[..2] : slot.Label;
                shortLabel = $"{hourPrefix}h";
                isCurrent = int.TryParse(hourPrefix, out var h) && h == nowVn.Hour;
            }
            else if (mappedAnalyticsPeriod == "this_year")
            {
                // "Tháng 01/2026" -> "T1"
                var monthPart = slot.Label.Replace("Tháng ", string.Empty).Split('/')[0];
                isCurrent = int.TryParse(monthPart, out var m) && m == todayVn.Month;
                shortLabel = int.TryParse(monthPart, out var mNum) ? $"T{mNum}" : slot.Label;
            }
            else
            {
                // "yyyy-MM-dd" -> "dd/MM" or "dd" when 30 days
                if (DateOnly.TryParseExact(slot.Label, "yyyy-MM-dd", out var d))
                {
                    shortLabel = mappedAnalyticsPeriod == "7days" ? d.ToString("dd/MM") : d.Day.ToString();
                    isCurrent = d == todayVn;
                }
                else
                {
                    shortLabel = slot.Label;
                    isCurrent = false;
                }
            }

            return new DashboardChartPointDto
            {
                Label = shortLabel,
                FullLabel = DateOnly.TryParseExact(slot.Label, "yyyy-MM-dd", out var fullDate)
                    ? fullDate.ToString("dd/MM/yyyy")
                    : slot.Label,
                Revenue = slot.Revenue,
                IsCurrent = isCurrent
            };
        }).ToList();

        var topPackages = await BuildTopPackagesAsync(cancellationToken);
        var recentTransactions = await BuildRecentTransactionsAsync(cancellationToken);

        return new DashboardOverviewDto
        {
            KpiStats = new DashboardKpiStatsDto
            {
                MonthlyRevenue = monthlyRevenue,
                MonthlyRevenueGrowthRate = CalculateGrowthRate(monthlyRevenue, prevMonthlyRevenue),
                ActiveEmployeesCount = activeEmployeesCount,
                ActivePackagesCount = activePackagesCount,
                MonthlyViolationsCount = monthlyViolationsCount,
                ViolationDeltaFromLastMonth = monthlyViolationsCount - prevMonthlyViolationsCount
            },
            ChartTotalRevenue = chartTotalRevenue,
            ChartSlots = chartSlots,
            TopPackages = topPackages,
            RecentTransactions = recentTransactions,
            GeneratedAtUtc = DateTime.UtcNow
        };
    }

    private async Task<IReadOnlyCollection<DashboardTopPackageDto>> BuildTopPackagesAsync(CancellationToken cancellationToken)
    {
        var paidInvoices = await context.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Paid)
            .Select(i => new
            {
                i.ReferenceType,
                i.ReferenceId,
                i.TotalAmount
            })
            .ToListAsync(cancellationToken);

        if (paidInvoices.Count == 0)
        {
            return [];
        }

        var memberPackageIds = paidInvoices
            .Where(i => i.ReferenceType != InvoiceReferenceType.DayTicket)
            .Select(i => i.ReferenceId)
            .Distinct()
            .ToList();

        var packageNamesByMemberPackageId = await context.MemberPackages
            .AsNoTracking()
            .Where(mp => memberPackageIds.Contains(mp.Id))
            .Select(mp => new
            {
                mp.Id,
                PackageName = mp.Package != null ? mp.Package.Name : "Gói tập hội viên"
            })
            .ToDictionaryAsync(x => x.Id, x => x.PackageName, cancellationToken);

        var aggregated = paidInvoices
            .Select(inv =>
            {
                var isDayTicket = string.Equals(inv.ReferenceType, InvoiceReferenceType.DayTicket, StringComparison.OrdinalIgnoreCase);
                var name = isDayTicket
                    ? "Vé tập theo ngày"
                    : packageNamesByMemberPackageId.TryGetValue(inv.ReferenceId, out var pkgName)
                        ? pkgName
                        : MapReferenceTypeLabel(inv.ReferenceType);

                return new { Name = name, inv.TotalAmount, IsDayTicket = isDayTicket };
            })
            .GroupBy(x => x.Name)
            .Select(g => new
            {
                Name = g.Key,
                Count = g.Count(),
                Revenue = g.Sum(x => x.TotalAmount),
                IsSpecial = g.Any(x => x.IsDayTicket)
            })
            .OrderByDescending(x => x.Revenue)
            .ThenByDescending(x => x.Count)
            .Take(5)
            .ToList();

        if (aggregated.Count == 0)
        {
            return [];
        }

        var maxRevenue = aggregated.Max(x => x.Revenue);

        return aggregated
            .Select((item, idx) => new DashboardTopPackageDto
            {
                Rank = idx + 1,
                Name = item.Name,
                Count = item.Count,
                Revenue = item.Revenue,
                Percentage = maxRevenue > 0
                    ? Math.Clamp((int)Math.Round(item.Revenue / maxRevenue * 100m), 8, 100)
                    : 0,
                IsSpecial = item.IsSpecial
            })
            .ToList();
    }

    private async Task<IReadOnlyCollection<DashboardRecentTransactionDto>> BuildRecentTransactionsAsync(CancellationToken cancellationToken)
    {
        var latestInvoices = await context.Invoices
            .AsNoTracking()
            .OrderByDescending(i => i.PaidAt ?? i.IssuedAt)
            .Take(5)
            .Select(i => new
            {
                i.Id,
                i.InvoiceNumber,
                i.CustomerName,
                i.CustomerPhone,
                i.MemberId,
                i.Description,
                i.ReferenceType,
                i.TotalAmount,
                i.Status,
                EffectiveAt = i.PaidAt ?? i.IssuedAt
            })
            .ToListAsync(cancellationToken);

        var invoiceIds = latestInvoices.Select(i => i.Id).ToList();

        var paymentMethodByInvoiceId = invoiceIds.Count > 0
            ? (await context.Payments
                    .AsNoTracking()
                    .Where(p => invoiceIds.Contains(p.InvoiceId))
                    .OrderByDescending(p => p.PaidAt ?? p.CreatedDate)
                    .Select(p => new { p.InvoiceId, p.Method })
                    .ToListAsync(cancellationToken))
                .GroupBy(p => p.InvoiceId)
                .ToDictionary(g => g.Key, g => g.First().Method)
            : new Dictionary<Guid, string>();

        var memberIdsNeeded = latestInvoices
            .Where(i => i.MemberId.HasValue && (string.IsNullOrWhiteSpace(i.CustomerName) || string.IsNullOrWhiteSpace(i.CustomerPhone)))
            .Select(i => i.MemberId!.Value)
            .Distinct()
            .ToList();

        var memberProfiles = memberIdsNeeded.Count > 0
            ? await (
                    from m in context.Members.AsNoTracking()
                    join u in context.Users.AsNoTracking() on m.UserId equals u.Id
                    where memberIdsNeeded.Contains(m.Id)
                    select new { m.Id, FullName = (string?)u.FullName, PhoneNumber = (string?)u.PhoneNumber }
                )
                .ToDictionaryAsync(x => x.Id, x => (FullName: x.FullName, PhoneNumber: x.PhoneNumber), cancellationToken)
            : new Dictionary<Guid, (string? FullName, string? PhoneNumber)>();

        return latestInvoices.Select(inv =>
        {
            memberProfiles.TryGetValue(inv.MemberId ?? Guid.Empty, out var memberInfo);

            var customerName = !string.IsNullOrWhiteSpace(inv.CustomerName)
                ? inv.CustomerName.Trim()
                : !string.IsNullOrWhiteSpace(memberInfo.FullName)
                    ? memberInfo.FullName.Trim()
                    : "Khách vãng lai";

            var customerPhone = !string.IsNullOrWhiteSpace(inv.CustomerPhone)
                ? inv.CustomerPhone.Trim()
                : !string.IsNullOrWhiteSpace(memberInfo.PhoneNumber)
                    ? memberInfo.PhoneNumber.Trim()
                    : null;

            paymentMethodByInvoiceId.TryGetValue(inv.Id, out var paymentMethod);

            var vnTime = ToVnDateTime(inv.EffectiveAt);
            var (statusKey, statusText) = inv.Status switch
            {
                InvoiceStatus.Paid => ("completed", "Thành công"),
                InvoiceStatus.Cancelled => ("failed", "Đã hủy"),
                _ => ("pending", "Chờ thanh toán")
            };

            return new DashboardRecentTransactionDto
            {
                Id = inv.Id.ToString(),
                CustomerName = customerName,
                CustomerPhone = customerPhone,
                Code = inv.InvoiceNumber,
                PackageName = !string.IsNullOrWhiteSpace(inv.Description)
                    ? inv.Description.Trim()
                    : MapReferenceTypeLabel(inv.ReferenceType),
                PaymentMethod = paymentMethod,
                Time = vnTime.ToString("dd/MM/yyyy HH:mm"),
                Amount = inv.TotalAmount,
                Status = statusKey,
                StatusText = statusText
            };
        }).ToList();
    }

    public async Task<byte[]> GenerateRevenueReportCsvAsync(
        string period,
        DateOnly? fromDate,
        DateOnly? toDate,
        CancellationToken cancellationToken = default)
    {
        var analytics = await GetRevenueAnalyticsAsync(period, fromDate, toDate, null, cancellationToken);

        var stringBuilder = new StringBuilder();

        stringBuilder.AppendLine("GYMX - BÁO CÁO THỐNG KÊ DOANH THU & TÀI CHÍNH");
        stringBuilder.AppendLine($"Kỳ thống kê:;{GetPeriodDisplayName(period, fromDate, toDate)}");
        stringBuilder.AppendLine($"Thời gian xuất:;{DateTime.UtcNow.AddHours(7):yyyy-MM-dd HH:mm:ss}");
        stringBuilder.AppendLine();

        stringBuilder.AppendLine("CHỈ SỐ TỔNG QUAN");
        stringBuilder.AppendLine("Chỉ số;Giá trị;Ghi chú");
        stringBuilder.AppendLine($"Tổng doanh thu;{analytics.Summary.TotalRevenue.ToString("N0", VnCulture)} VNĐ;Doanh thu từ các hóa đơn đã thanh toán");
        stringBuilder.AppendLine($"Chi phí vận hành;{analytics.Summary.TotalExpense.ToString("N0", VnCulture)} VNĐ;Tổng các phiếu chi đã duyệt");
        stringBuilder.AppendLine($"Lợi nhuận ròng;{analytics.Summary.NetProfit.ToString("N0", VnCulture)} VNĐ;Doanh thu trừ Chi phí");
        stringBuilder.AppendLine($"Tổng lượt giao dịch;{analytics.Summary.TotalTransactions};Số hóa đơn thanh toán thành công");
        stringBuilder.AppendLine($"Giá trị trung bình/lượt;{analytics.Summary.AverageOrderValue.ToString("N0", VnCulture)} VNĐ;Trung bình mỗi hóa đơn");
        stringBuilder.AppendLine($"Tăng trưởng so với kỳ trước;{analytics.Summary.RevenueGrowthRate:F1}%;So sánh cùng kỳ trước đó");
        stringBuilder.AppendLine();

        stringBuilder.AppendLine("CHI TIẾT PHÂN BỔ THEO THỜI GIAN");
        stringBuilder.AppendLine("Khoảng thời gian;Số giao dịch;Doanh thu (VNĐ);Chi phí (VNĐ);Lợi nhuận (VNĐ);Tỷ trọng doanh thu (%)");
        foreach (var slot in analytics.ChartData)
        {
            stringBuilder.AppendLine($"{slot.Label};{slot.Transactions};{slot.Revenue.ToString("N0", VnCulture)};{slot.Expense.ToString("N0", VnCulture)};{slot.Profit.ToString("N0", VnCulture)};{slot.Percentage:F1}%");
        }
        stringBuilder.AppendLine();

        stringBuilder.AppendLine("CƠ CẤU DOANH THU THEO NGUỒN");
        stringBuilder.AppendLine("Danh mục nguồn thu;Doanh thu (VNĐ);Tỷ trọng (%)");
        foreach (var category in analytics.CategoryBreakdown)
        {
            stringBuilder.AppendLine($"{category.CategoryName};{category.Revenue.ToString("N0", VnCulture)};{category.Percentage:F1}%");
        }

        var encoding = new UTF8Encoding(true);
        return encoding.GetPreamble().Concat(encoding.GetBytes(stringBuilder.ToString())).ToArray();
    }

    private static double CalculateGrowthRate(decimal current, decimal prior)
    {
        if (prior > 0)
        {
            return Math.Round((double)((current - prior) / prior) * 100, 1);
        }

        return current > 0 ? 100.0 : 0.0;
    }

    private static (DateOnly startDate, DateOnly endDate, DateOnly priorStartDate, DateOnly priorEndDate) ResolvePeriodDateRanges(
        string period,
        DateOnly? fromDate,
        DateOnly? toDate)
    {
        var nowVn = DateTime.UtcNow.AddHours(7);
        var todayVn = DateOnly.FromDateTime(nowVn);

        if (fromDate.HasValue || toDate.HasValue)
        {
            var start = fromDate ?? toDate ?? todayVn.AddDays(-30);
            var end = toDate ?? fromDate ?? todayVn;
            if (start > end)
            {
                (start, end) = (end, start);
            }

            if (start.Day == 1 && end == start.AddMonths(1).AddDays(-1))
            {
                var priorStart = start.AddMonths(-1);
                var priorEnd = start.AddDays(-1);
                return (start, end, priorStart, priorEnd);
            }

            if (start.Month == 1 && start.Day == 1 && end.Month == 12 && end.Day == 31 && start.Year == end.Year)
            {
                var priorStart = new DateOnly(start.Year - 1, 1, 1);
                var priorEnd = new DateOnly(start.Year - 1, 12, 31);
                return (start, end, priorStart, priorEnd);
            }

            var duration = end.DayNumber - start.DayNumber + 1;
            var customPriorEnd = start.AddDays(-1);
            var customPriorStart = customPriorEnd.AddDays(-duration + 1);
            return (start, end, customPriorStart, customPriorEnd);
        }

        switch (period.ToLowerInvariant())
        {
            case "today":
            {
                var priorDay = todayVn.AddDays(-1);
                return (todayVn, todayVn, priorDay, priorDay);
            }
            case "7days":
            {
                var start = todayVn.AddDays(-6);
                var priorStart = start.AddDays(-7);
                var priorEnd = start.AddDays(-1);
                return (start, todayVn, priorStart, priorEnd);
            }
            case "this_month":
            {
                var start = new DateOnly(todayVn.Year, todayVn.Month, 1);
                var end = start.AddMonths(1).AddDays(-1);
                var priorStart = start.AddMonths(-1);
                var priorEnd = start.AddDays(-1);
                return (start, end, priorStart, priorEnd);
            }
            case "this_year":
            {
                var start = new DateOnly(todayVn.Year, 1, 1);
                var end = new DateOnly(todayVn.Year, 12, 31);
                var priorStart = new DateOnly(todayVn.Year - 1, 1, 1);
                var priorEnd = new DateOnly(todayVn.Year - 1, 12, 31);
                return (start, end, priorStart, priorEnd);
            }
            case "custom":
            default:
            {
                var start = todayVn.AddDays(-30);
                var end = todayVn;
                var duration = end.DayNumber - start.DayNumber + 1;
                var priorEnd = start.AddDays(-1);
                var priorStart = priorEnd.AddDays(-duration + 1);
                return (start, end, priorStart, priorEnd);
            }
        }
    }

    private static IReadOnlyCollection<RevenueSlotDto> BuildChartSlots(
        string period,
        DateOnly startDate,
        DateOnly endDate,
        IReadOnlyCollection<InvoiceAnalyticsRow> invoices,
        IReadOnlyCollection<ExpenseAnalyticsRow> expenses,
        decimal totalRevenue)
    {
        var slots = new List<RevenueSlotDto>();

        if (period.Equals("today", StringComparison.OrdinalIgnoreCase) || startDate == endDate)
        {
            var invoiceHours = invoices.Select(i => ToVnDateTime(i.EffectiveAtUtc).Hour).ToList();
            var startHour = invoiceHours.Count > 0 ? Math.Min(6, invoiceHours.Min()) : 6;
            var endHour = invoiceHours.Count > 0 ? Math.Max(21, invoiceHours.Max()) : 21;

            for (var hour = startHour; hour <= endHour; hour++)
            {
                var label = $"{hour:D2}:00 - {(hour + 1):D2}:00";
                var slotInvoices = invoices.Where(i => ToVnDateTime(i.EffectiveAtUtc).Hour == hour).ToList();

                var slotRevenue = slotInvoices.Sum(i => i.TotalAmount);
                var slotTxCount = slotInvoices.Count;
                var percentage = totalRevenue > 0 ? Math.Round((double)(slotRevenue / totalRevenue) * 100, 1) : 0.0;

                slots.Add(new RevenueSlotDto
                {
                    Label = label,
                    Revenue = slotRevenue,
                    Expense = 0m,
                    Profit = slotRevenue,
                    Transactions = slotTxCount,
                    Percentage = percentage
                });
            }
            return slots;
        }

        var daySpan = endDate.DayNumber - startDate.DayNumber + 1;

        if (period.Equals("this_year", StringComparison.OrdinalIgnoreCase) || daySpan > 35)
        {
            var cursor = new DateOnly(startDate.Year, startDate.Month, 1);
            var limit = new DateOnly(endDate.Year, endDate.Month, 1);

            while (cursor <= limit)
            {
                var monthStart = cursor;
                var monthEnd = cursor.AddMonths(1).AddDays(-1);
                var label = $"Tháng {monthStart.Month:D2}/{monthStart.Year}";

                var monthInvoices = invoices.Where(i =>
                {
                    var vnDate = DateOnly.FromDateTime(ToVnDateTime(i.EffectiveAtUtc));
                    return vnDate >= monthStart && vnDate <= monthEnd;
                }).ToList();

                var monthExpenses = expenses.Where(e =>
                    e.ExpenseDate >= monthStart && e.ExpenseDate <= monthEnd).ToList();

                var slotRevenue = monthInvoices.Sum(i => i.TotalAmount);
                var slotExpense = monthExpenses.Sum(e => e.Amount);
                var slotProfit = slotRevenue - slotExpense;
                var slotTxCount = monthInvoices.Count;
                var percentage = totalRevenue > 0 ? Math.Round((double)(slotRevenue / totalRevenue) * 100, 1) : 0.0;

                slots.Add(new RevenueSlotDto
                {
                    Label = label,
                    Revenue = slotRevenue,
                    Expense = slotExpense,
                    Profit = slotProfit,
                    Transactions = slotTxCount,
                    Percentage = percentage
                });

                cursor = cursor.AddMonths(1);
            }

            return slots;
        }

        var currentDate = startDate;
        while (currentDate <= endDate)
        {
            var label = currentDate.ToString("yyyy-MM-dd");
            var targetDate = currentDate;

            var dayInvoices = invoices.Where(i =>
                DateOnly.FromDateTime(ToVnDateTime(i.EffectiveAtUtc)) == targetDate).ToList();

            var dayExpenses = expenses.Where(e => e.ExpenseDate == targetDate).ToList();

            var slotRevenue = dayInvoices.Sum(i => i.TotalAmount);
            var slotExpense = dayExpenses.Sum(e => e.Amount);
            var slotProfit = slotRevenue - slotExpense;
            var slotTxCount = dayInvoices.Count;
            var percentage = totalRevenue > 0 ? Math.Round((double)(slotRevenue / totalRevenue) * 100, 1) : 0.0;

            slots.Add(new RevenueSlotDto
            {
                Label = label,
                Revenue = slotRevenue,
                Expense = slotExpense,
                Profit = slotProfit,
                Transactions = slotTxCount,
                Percentage = percentage
            });

            currentDate = currentDate.AddDays(1);
        }

        return slots;
    }

    private static IReadOnlyCollection<CategoryBreakdownDto> BuildCategoryBreakdown(
        IReadOnlyCollection<InvoiceAnalyticsRow> invoices,
        decimal totalRevenue)
    {
        return invoices
            .GroupBy(i => MapReferenceTypeLabel(i.ReferenceType))
            .Select(group =>
            {
                var revenue = group.Sum(x => x.TotalAmount);
                var percentage = totalRevenue > 0 ? Math.Round((double)(revenue / totalRevenue) * 100, 1) : 0.0;

                return new CategoryBreakdownDto
                {
                    CategoryName = group.Key,
                    Revenue = revenue,
                    Percentage = percentage
                };
            })
            .OrderByDescending(x => x.Revenue)
            .ToList();
    }

    private static string MapReferenceTypeLabel(string? referenceType)
    {
        var normalized = string.IsNullOrWhiteSpace(referenceType) ? "OTHER" : referenceType.Trim().ToUpperInvariant();
        return normalized switch
        {
            InvoiceReferenceType.Package => "Gói tập hội viên",
            InvoiceReferenceType.PtSession or "PT_PACKAGE" => "Gói tập PT",
            InvoiceReferenceType.PackageRenewal => "Gia hạn gói tập",
            InvoiceReferenceType.PackageFreeze or InvoiceReferenceType.PackageTransfer or InvoiceReferenceType.PackageCancellation => "Phí dịch vụ hợp đồng",
            InvoiceReferenceType.DayTicket => "Vé tập theo ngày",
            _ => "Bán lẻ & Dịch vụ khác"
        };
    }

    private static string GetPeriodDisplayName(string period, DateOnly? fromDate, DateOnly? toDate)
    {
        return period.ToLowerInvariant() switch
        {
            "today" => "Hôm nay",
            "7days" => "7 ngày qua",
            "this_month" => "Tháng này",
            "this_year" => "Năm nay",
            "custom" => $"Tùy chọn ({fromDate:dd/MM/yyyy} - {toDate:dd/MM/yyyy})",
            _ => period
        };
    }
}
