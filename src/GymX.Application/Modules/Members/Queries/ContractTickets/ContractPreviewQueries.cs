using GymX.Application.Common.Exceptions;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.Commands.ContractTickets;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Packages;
using MediatR;

namespace GymX.Application.Modules.Members.Queries.ContractTickets;

public record GetTransferPreviewQuery(Guid MemberId, Guid MemberPackageId, Guid? TargetMemberId = null, Guid? TrainerId = null) : IRequest<TransferPreviewDto>;

public class GetTransferPreviewQueryHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<Invoice> invoiceRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetTransferPreviewQuery, TransferPreviewDto>
{
    public async Task<TransferPreviewDto> Handle(GetTransferPreviewQuery request, CancellationToken cancellationToken)
    {
        var mp = await memberPackageRepository.GetByIdAndMemberIdAsync(request.MemberPackageId, request.MemberId, cancellationToken)
            ?? throw new NotFoundException("MemberPackage", request.MemberPackageId);

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var totalDays = Math.Max(1, mp.EndDate.DayNumber - mp.StartDate.DayNumber);
        var remainingDays = Math.Max(0, mp.EndDate.DayNumber - todayVn.DayNumber);

        var invoices = (await invoiceRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == mp.Id).ToList();
        var paidAmount = invoices
            .Where(i =>
                string.Equals(i.Status, "PAID", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_FREEZE", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_TRANSFER", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_CANCELLATION", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var remainingDebt = Math.Max(0m, mp.PriceAtPurchase + mp.VatAmount - paidAmount);

        decimal usedValue;
        if (mp.TotalSessions.HasValue && mp.TotalSessions.Value > 0)
        {
            var usedSessions = mp.UsedSessions ?? 0;
            usedValue = Math.Round(mp.PriceAtPurchase * usedSessions / mp.TotalSessions.Value, 0, MidpointRounding.AwayFromZero);
        }
        else
        {
            var usedDays = Math.Clamp(totalDays - remainingDays, 0, totalDays);
            usedValue = Math.Round(mp.PriceAtPurchase * usedDays / totalDays, 0, MidpointRounding.AwayFromZero);
        }

        var remainingValue = Math.Max(0m, mp.PriceAtPurchase - usedValue);

        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(mp.PackageId, cancellationToken);
        var isPtPackage = mp.TotalSessions is > 0
            || mp.TrainerId.HasValue
            || packageDetail?.TotalSessions is > 0
            || Package.IsPtCategory(packageDetail?.CategoryCode, packageDetail?.CategoryName);

        Guid? effectiveTrainerId = isPtPackage
            ? (request.TrainerId.HasValue
                ? (request.TrainerId.Value == Guid.Empty ? null : request.TrainerId)
                : mp.TrainerId)
            : mp.TrainerId;

        var trainers = isPtPackage
            ? await trainerRepository.GetActiveTrainersAsync(null, cancellationToken)
            : [];
        var trainerDict = trainers.ToDictionary(t => t.Id, t => t.FullName);
        var trainerPriceDict = trainers.ToDictionary(t => t.Id, t => t.PricePerSession);

        var (sourceUnitPrice, targetUnitPrice, trainerUpgradeFee) = ContractTicketActivationHelper.CalculateTrainerUpgradeFee(
            isPtPackage,
            mp.TrainerId,
            mp.TrainerId.HasValue ? trainerPriceDict.GetValueOrDefault(mp.TrainerId.Value) : 0m,
            effectiveTrainerId,
            effectiveTrainerId.HasValue ? trainerPriceDict.GetValueOrDefault(effectiveTrainerId.Value) : 0m,
            mp.PriceAtPurchase,
            mp.TotalSessions,
            mp.RemainingCheckins);

        var sequentialPackages = new List<SequentialPackageOptionDto>();
        if (request.TargetMemberId.HasValue)
        {
            var targetPackages = (await memberPackageRepository.GetAllAsync(cancellationToken))
                .Where(x => x.MemberId == request.TargetMemberId.Value &&
                     x.PackageId == mp.PackageId &&
                     x.EndDate >= todayVn &&
                     (x.Status == MemberPackageStatus.Active ||
                      x.Status == MemberPackageStatus.Suspended ||
                      x.Status == "PENDING"))
                .ToList();
            var pkgIds = targetPackages.Select(x => x.PackageId).Distinct().ToList();
            var pkgs = (await packageRepository.GetAllAsync(cancellationToken)).Where(p => pkgIds.Contains(p.Id)).ToList();
            var pkgDict = pkgs.ToDictionary(p => p.Id, p => p.Name);

            sequentialPackages = targetPackages
                .OrderByDescending(x => x.EndDate)
                .Select(x => new SequentialPackageOptionDto
                {
                    MemberPackageId = x.Id,
                    ContractNumber = x.ContractNumber,
                    PackageName = pkgDict.GetValueOrDefault(x.PackageId, "Gói tập"),
                    EndDate = x.EndDate.ToString("yyyy-MM-dd"),
                    Status = x.Status,
                    TrainerId = x.TrainerId,
                    TrainerName = x.TrainerId.HasValue ? trainerDict.GetValueOrDefault(x.TrainerId.Value) : null,
                    MatchesTrainer = !isPtPackage
                        || (!effectiveTrainerId.HasValue && !x.TrainerId.HasValue)
                        || (effectiveTrainerId.HasValue && x.TrainerId.HasValue && effectiveTrainerId.Value == x.TrainerId.Value)
                })
                .ToList();
        }

        return new TransferPreviewDto
        {
            MemberPackageId = mp.Id,
            SourcePaidAmount = paidAmount,
            UsedValue = usedValue,
            RemainingValue = remainingValue,
            RemainingDays = remainingDays,
            RemainingSessions = mp.RemainingCheckins,
            RemainingDebt = remainingDebt,
            IsPtPackage = isPtPackage,
            SourceTrainerId = mp.TrainerId,
            SourceTrainerName = mp.TrainerId.HasValue ? trainerDict.GetValueOrDefault(mp.TrainerId.Value) : null,
            SourceTrainerPricePerSession = sourceUnitPrice,
            TargetTrainerPricePerSession = targetUnitPrice,
            TrainerUpgradeFee = trainerUpgradeFee,
            RequireSequential = sequentialPackages.Any(s => s.MatchesTrainer),
            SequentialPackages = sequentialPackages
        };
    }
}

public record GetCancelPreviewQuery(Guid MemberId, Guid MemberPackageId) : IRequest<CancelPreviewDto>;

public class GetCancelPreviewQueryHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<Invoice> invoiceRepository)
    : IRequestHandler<GetCancelPreviewQuery, CancelPreviewDto>
{
    public async Task<CancelPreviewDto> Handle(GetCancelPreviewQuery request, CancellationToken cancellationToken)
    {
        var mp = await memberPackageRepository.GetByIdAndMemberIdAsync(request.MemberPackageId, request.MemberId, cancellationToken)
            ?? throw new NotFoundException("MemberPackage", request.MemberPackageId);

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var totalDays = Math.Max(1, mp.EndDate.DayNumber - mp.StartDate.DayNumber);
        var remainingDays = Math.Max(0, mp.EndDate.DayNumber - todayVn.DayNumber);

        var invoices = (await invoiceRepository.GetAllAsync(cancellationToken)).Where(i => i.ReferenceId == mp.Id).ToList();
        var totalPaid = invoices
            .Where(i =>
                string.Equals(i.Status, "PAID", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_FREEZE", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_TRANSFER", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, "PACKAGE_CANCELLATION", StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var remainingDebt = Math.Max(0m, mp.PriceAtPurchase + mp.VatAmount - totalPaid);

        decimal usedValue;
        if (mp.TotalSessions.HasValue && mp.TotalSessions.Value > 0)
        {
            var usedSessions = mp.UsedSessions ?? 0;
            usedValue = Math.Round(mp.PriceAtPurchase * usedSessions / mp.TotalSessions.Value, 0, MidpointRounding.AwayFromZero);
        }
        else
        {
            var usedDays = Math.Clamp(totalDays - remainingDays, 0, totalDays);
            usedValue = Math.Round(mp.PriceAtPurchase * usedDays / totalDays, 0, MidpointRounding.AwayFromZero);
        }

        return new CancelPreviewDto
        {
            MemberPackageId = mp.Id,
            PackagePrice = mp.PriceAtPurchase,
            TotalPaid = totalPaid,
            UsedValue = usedValue,
            RemainingDebt = remainingDebt,
            CurrentStatus = mp.Status
        };
    }
}
