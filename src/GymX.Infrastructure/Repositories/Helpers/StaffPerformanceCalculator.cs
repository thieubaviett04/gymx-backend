using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories.Helpers;

/// <summary>
/// Nguồn tính toán chung cho doanh số, số buổi dạy PT, hội viên mới và tiến độ KPI
/// theo đúng múi giờ Việt Nam (UTC+7), đảm bảo KPI và Bảng lương dùng chung một chuẩn dữ liệu.
/// </summary>
internal static class StaffPerformanceCalculator
{
    private static readonly string[] InvalidContractStatuses =
    [
        MemberPackageStatus.PendingSignature,
        MemberPackageStatus.PendingPayment,
        MemberPackageStatus.Cancelled,
        MemberPackageStatus.TransferredOut
    ];

    public static (DateOnly PeriodStart, DateOnly PeriodEnd, DateTime PeriodStartUtc, DateTime PeriodEndUtc)
        GetVietnamMonthRange(int month, int year)
    {
        var periodStart = new DateOnly(year, month, 1);
        var periodEnd = periodStart.AddMonths(1).AddDays(-1);
        var periodStartUtc = periodStart.ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc).AddHours(-7);
        var periodEndUtc = periodEnd.ToDateTime(TimeOnly.MaxValue, DateTimeKind.Utc).AddHours(-7);
        return (periodStart, periodEnd, periodStartUtc, periodEndUtc);
    }

    public static async Task<Dictionary<Guid, int>> GetCompletedPtSessionsByTrainerAsync(
        ApplicationDbContext context,
        IReadOnlyCollection<Guid> trainerIds,
        DateTime periodStartUtc,
        DateTime periodEndUtc,
        CancellationToken cancellationToken)
    {
        var stats = await GetCompletedPtSessionStatsByTrainerAsync(
            context, trainerIds, periodStartUtc, periodEndUtc, cancellationToken);
        return stats.ToDictionary(kv => kv.Key, kv => kv.Value.Count);
    }

    public static async Task<Dictionary<Guid, (int Count, decimal TotalSessionRevenue)>> GetCompletedPtSessionStatsByTrainerAsync(
        ApplicationDbContext context,
        IReadOnlyCollection<Guid> trainerIds,
        DateTime periodStartUtc,
        DateTime periodEndUtc,
        CancellationToken cancellationToken)
    {
        if (trainerIds.Count == 0) return [];

        var trainerDefaultPrices = await context.Trainers
            .AsNoTracking()
            .Where(t => trainerIds.Contains(t.Id))
            .ToDictionaryAsync(t => t.Id, t => t.PricePerSession, cancellationToken);

        var sessions = await context.TrainingSessions
            .AsNoTracking()
            .Where(s => trainerIds.Contains(s.TrainerId) &&
                        s.StartAt >= periodStartUtc &&
                        s.StartAt <= periodEndUtc &&
                        s.Status == TrainingSessionStatus.Completed)
            .Select(s => new { s.TrainerId, s.PriceAtBooking })
            .ToListAsync(cancellationToken);

        return sessions
            .GroupBy(s => s.TrainerId)
            .ToDictionary(
                g => g.Key,
                g =>
                {
                    var fallbackPrice = trainerDefaultPrices.TryGetValue(g.Key, out var p) ? p : 0m;
                    var totalRevenue = g.Sum(x => x.PriceAtBooking > 0m ? x.PriceAtBooking : fallbackPrice);
                    return (g.Count(), totalRevenue);
                });
    }

    private static readonly string[] CommissionableInvoiceTypes =
    [
        InvoiceReferenceType.Package,
        InvoiceReferenceType.PtSession,
        InvoiceReferenceType.PackageRenewal
    ];

    /// <summary>
    /// Tính doanh thu ròng bán gói tập theo UserId nhân viên trong kỳ (giờ VN, lọc theo PaidAt ?? IssuedAt).
    /// - Chỉ tính cho hợp đồng gói mới (PACKAGE, PT_SESSION) và gia hạn gói tập (PACKAGE_RENEWAL) đã thanh toán (PAID).
    /// - Không tính phí sang nhượng, phí bảo lưu, phí hủy, vé ngày và bán lẻ POS.
    /// - Phân bổ theo SalesEmployeeId gắn trên hợp đồng / phiếu gia hạn (mặc định CreatorId nếu không chọn).
    /// - Khấu trừ khoản hoàn tiền hủy hợp đồng (RefundAmount) phát sinh trong kỳ.
    /// </summary>
    public static async Task<Dictionary<Guid, decimal>> GetNetSalesRevenueByUserAsync(
        ApplicationDbContext context,
        IReadOnlyCollection<Guid> targetUserIds,
        IReadOnlyDictionary<Guid, Guid> trainerIdToUserId,
        int month,
        int year,
        bool includeTrainerPackageAttribution,
        CancellationToken cancellationToken)
    {
        var revenueMap = new Dictionary<Guid, decimal>();
        foreach (var uid in targetUserIds)
        {
            revenueMap[uid] = 0m;
        }

        if (revenueMap.Count == 0) return revenueMap;

        var (periodStart, periodEnd, periodStartUtc, periodEndUtc) = GetVietnamMonthRange(month, year);

        var paidInvoices = await context.Invoices
            .AsNoTracking()
            .Where(i => i.Status == InvoiceStatus.Paid &&
                        CommissionableInvoiceTypes.Contains(i.ReferenceType) &&
                        (i.PaidAt ?? i.IssuedAt) >= periodStartUtc &&
                        (i.PaidAt ?? i.IssuedAt) <= periodEndUtc)
            .Select(i => new
            {
                i.Id,
                i.ReferenceType,
                i.ReferenceId,
                i.CreatorId,
                i.TotalAmount
            })
            .ToListAsync(cancellationToken);

        var renewalInvoiceIds = paidInvoices
            .Where(i => i.ReferenceType == InvoiceReferenceType.PackageRenewal)
            .Select(i => i.Id)
            .Distinct()
            .ToList();

        var packageRefIds = paidInvoices
            .Where(i => i.ReferenceId != Guid.Empty &&
                        (i.ReferenceType == InvoiceReferenceType.Package || i.ReferenceType == InvoiceReferenceType.PtSession))
            .Select(i => i.ReferenceId)
            .Distinct()
            .ToList();

        var mpMap = packageRefIds.Count > 0
            ? await context.MemberPackages
                .AsNoTracking()
                .Where(mp => packageRefIds.Contains(mp.Id))
                .Select(mp => new { mp.Id, mp.SalesEmployeeId, mp.TrainerId })
                .ToDictionaryAsync(x => x.Id, cancellationToken)
            : [];

        var renewalInfoByInvoice = renewalInvoiceIds.Count > 0
            ? await (from r in context.MemberPackageRenewalHistories.AsNoTracking()
                     join mp in context.MemberPackages.AsNoTracking() on r.MemberPackageId equals mp.Id
                     where r.InvoiceId.HasValue && renewalInvoiceIds.Contains(r.InvoiceId.Value)
                     select new
                     {
                         InvoiceId = r.InvoiceId!.Value,
                         r.SalesEmployeeId,
                         mp.TrainerId
                     }).ToDictionaryAsync(x => x.InvoiceId, cancellationToken)
            : [];

        foreach (var inv in paidInvoices)
        {
            Guid? salesUserId = inv.CreatorId;
            Guid? packageTrainerId = null;

            if (inv.ReferenceType == InvoiceReferenceType.PackageRenewal)
            {
                if (renewalInfoByInvoice.TryGetValue(inv.Id, out var renewalInfo))
                {
                    salesUserId = renewalInfo.SalesEmployeeId ?? inv.CreatorId;
                    packageTrainerId = renewalInfo.TrainerId;
                }
            }
            else if ((inv.ReferenceType == InvoiceReferenceType.Package || inv.ReferenceType == InvoiceReferenceType.PtSession) &&
                     inv.ReferenceId != Guid.Empty &&
                     mpMap.TryGetValue(inv.ReferenceId, out var mpInfo))
            {
                salesUserId = mpInfo.SalesEmployeeId ?? inv.CreatorId;
                packageTrainerId = mpInfo.TrainerId;
            }

            if (salesUserId.HasValue && revenueMap.ContainsKey(salesUserId.Value))
            {
                revenueMap[salesUserId.Value] += inv.TotalAmount;
            }

            if (includeTrainerPackageAttribution &&
                packageTrainerId.HasValue &&
                trainerIdToUserId.TryGetValue(packageTrainerId.Value, out var trainerUserId) &&
                trainerUserId != salesUserId &&
                revenueMap.ContainsKey(trainerUserId))
            {
                revenueMap[trainerUserId] += inv.TotalAmount;
            }
        }

        // Khấu trừ hoàn tiền khi hủy hợp đồng trong kỳ
        var activeRefunds = await (from c in context.MemberPackageCancellationHistories.AsNoTracking()
                                   join mp in context.MemberPackages.AsNoTracking() on c.MemberPackageId equals mp.Id
                                   where c.Status == CancellationTicketStatus.Active &&
                                         c.RefundAmount > 0 &&
                                         c.CancelDate >= periodStart &&
                                         c.CancelDate <= periodEnd
                                   select new
                                   {
                                       c.RefundAmount,
                                       SalesUserId = mp.SalesEmployeeId ?? mp.RegisteredBy,
                                       mp.TrainerId
                                   }).ToListAsync(cancellationToken);

        foreach (var refund in activeRefunds)
        {
            if (refund.SalesUserId.HasValue && revenueMap.ContainsKey(refund.SalesUserId.Value))
            {
                revenueMap[refund.SalesUserId.Value] = Math.Max(0m, revenueMap[refund.SalesUserId.Value] - refund.RefundAmount);
            }

            if (includeTrainerPackageAttribution &&
                refund.TrainerId.HasValue &&
                trainerIdToUserId.TryGetValue(refund.TrainerId.Value, out var refundTrainerUserId) &&
                refundTrainerUserId != refund.SalesUserId &&
                revenueMap.ContainsKey(refundTrainerUserId))
            {
                revenueMap[refundTrainerUserId] = Math.Max(0m, revenueMap[refundTrainerUserId] - refund.RefundAmount);
            }
        }

        return revenueMap;
    }

    /// <summary>
    /// Đếm số hội viên mới hợp lệ (lần đầu đăng ký gói có hiệu lực/đã thanh toán trong tháng) theo UserId nhân viên.
    /// </summary>
    public static async Task<Dictionary<Guid, int>> GetNewMembersByUserAsync(
        ApplicationDbContext context,
        IReadOnlyCollection<Guid> targetUserIds,
        DateTime periodStartUtc,
        DateTime periodEndUtc,
        CancellationToken cancellationToken)
    {
        if (targetUserIds.Count == 0) return [];

        var periodPackages = await context.MemberPackages
            .AsNoTracking()
            .Where(mp => !InvalidContractStatuses.Contains(mp.Status) &&
                         mp.CreatedDate >= periodStartUtc &&
                         mp.CreatedDate <= periodEndUtc &&
                         (mp.SalesEmployeeId != null
                             ? targetUserIds.Contains(mp.SalesEmployeeId.Value)
                             : (mp.RegisteredBy != null && targetUserIds.Contains(mp.RegisteredBy.Value))))
            .Select(mp => new
            {
                SalesUserId = (mp.SalesEmployeeId ?? mp.RegisteredBy)!.Value,
                mp.MemberId,
                mp.CreatedDate
            })
            .ToListAsync(cancellationToken);

        if (periodPackages.Count == 0) return [];

        var candidateMemberIds = periodPackages.Select(x => x.MemberId).Distinct().ToList();

        // Loại bỏ hội viên đã từng có hợp đồng hợp lệ trước kỳ này
        var existingMemberIdsBeforePeriod = await context.MemberPackages
            .AsNoTracking()
            .Where(mp => candidateMemberIds.Contains(mp.MemberId) &&
                         !InvalidContractStatuses.Contains(mp.Status) &&
                         mp.CreatedDate < periodStartUtc)
            .Select(mp => mp.MemberId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var existingSet = existingMemberIdsBeforePeriod.ToHashSet();

        return periodPackages
            .Where(x => !existingSet.Contains(x.MemberId))
            .GroupBy(x => x.MemberId)
            .Select(g => g.OrderBy(x => x.CreatedDate).First())
            .GroupBy(x => x.SalesUserId)
            .ToDictionary(g => g.Key, g => g.Count());
    }

    public static (decimal SessionProgress, decimal RevenueProgress, decimal MemberProgress, decimal OverallProgress)
        CalculateKpiProgress(
            int? targetSessions,
            int actualSessions,
            decimal targetRevenue,
            decimal actualRevenue,
            int? targetMembers,
            int actualMembers)
    {
        var sessionProgress = targetSessions.HasValue && targetSessions.Value > 0
            ? Math.Round((decimal)actualSessions / targetSessions.Value * 100m, 1)
            : 0m;

        var revenueProgress = targetRevenue > 0
            ? Math.Round(actualRevenue / targetRevenue * 100m, 1)
            : 0m;

        var memberProgress = targetMembers.HasValue && targetMembers.Value > 0
            ? Math.Round((decimal)actualMembers / targetMembers.Value * 100m, 1)
            : 0m;

        // Giới hạn từng tiêu chí ở mức 100% khi tính trung bình chung để tránh tiêu chí vượt định mức bù cho tiêu chí chưa đạt
        var cappedActiveMetrics = new List<decimal>();
        if (targetSessions.HasValue && targetSessions.Value > 0) cappedActiveMetrics.Add(Math.Min(100m, sessionProgress));
        if (targetRevenue > 0) cappedActiveMetrics.Add(Math.Min(100m, revenueProgress));
        if (targetMembers.HasValue && targetMembers.Value > 0) cappedActiveMetrics.Add(Math.Min(100m, memberProgress));

        var overallProgress = cappedActiveMetrics.Count > 0
            ? Math.Round(cappedActiveMetrics.Average(), 1)
            : 0m;

        return (sessionProgress, revenueProgress, memberProgress, overallProgress);
    }
}
