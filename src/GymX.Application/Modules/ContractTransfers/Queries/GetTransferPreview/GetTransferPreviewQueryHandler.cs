using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Packages;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferPreview;

public sealed class GetTransferPreviewQueryHandler(
    IMemberPackageRepository memberPackageRepository,
    IInvoiceRepository invoiceRepository,
    IPackageRepository packageRepository,
    ITrainerRepository trainerRepository)
    : IRequestHandler<GetTransferPreviewQuery, Result<TransferPreviewDto>>
{
    public async Task<Result<TransferPreviewDto>> Handle(GetTransferPreviewQuery request, CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(request.MemberPackageId, request.MemberId, cancellationToken);
        if (memberPackage is null)
        {
            return Result.Failure<TransferPreviewDto>(MemberPackageErrors.NotFound);
        }

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var remainingDays = Math.Max(0, memberPackage.EndDate.DayNumber - todayVn.DayNumber);

        var invoices = await invoiceRepository.GetByReferenceIdAsync(memberPackage.Id, cancellationToken);
        var paidAmount = invoices
            .Where(i =>
                string.Equals(i.Status, InvoiceStatus.Paid, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageFreeze, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageTransfer, StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(i.ReferenceType, InvoiceReferenceType.PackageCancellation, StringComparison.OrdinalIgnoreCase))
            .Sum(i => i.TotalAmount);
        var remainingDebt = Math.Max(0m, memberPackage.PriceAtPurchase + memberPackage.VatAmount - paidAmount);

        var usedValue = memberPackage.CalculateUsedValue(todayVn);
        var remainingValue = Math.Max(0m, memberPackage.PriceAtPurchase - usedValue);

        var packageDetail = await packageRepository.GetPackageDetailByIdAsync(memberPackage.PackageId, cancellationToken);
        var isPtPackage = memberPackage.TotalSessions is > 0
            || memberPackage.TrainerId.HasValue
            || packageDetail?.TotalSessions is > 0
            || Package.IsPtCategory(packageDetail?.CategoryCode, packageDetail?.CategoryName);

        var effectiveTrainerId = isPtPackage
            ? (request.TrainerId.HasValue
                ? (request.TrainerId.Value == Guid.Empty ? null : request.TrainerId)
                : memberPackage.TrainerId)
            : memberPackage.TrainerId;

        var trainers = isPtPackage
            ? await trainerRepository.GetActiveTrainersAsync(null, cancellationToken)
            : [];
        var trainerDict = trainers.ToDictionary(t => t.Id, t => t.FullName);
        var trainerPriceDict = trainers.ToDictionary(t => t.Id, t => t.PricePerSession);

        var (sourceUnitPrice, targetUnitPrice, trainerUpgradeFee) = memberPackage.CalculateTrainerUpgradeFee(
            isPtPackage,
            memberPackage.TrainerId.HasValue ? trainerPriceDict.GetValueOrDefault(memberPackage.TrainerId.Value) : 0m,
            effectiveTrainerId,
            effectiveTrainerId.HasValue ? trainerPriceDict.GetValueOrDefault(effectiveTrainerId.Value) : 0m);

        var sequentialPackages = request.TargetMemberId.HasValue
            ? await memberPackageRepository.GetSequentialPackageOptionsAsync(
                request.TargetMemberId.Value,
                memberPackage.PackageId,
                todayVn,
                effectiveTrainerId,
                isPtPackage,
                cancellationToken)
            : [];

        return Result.Success(new TransferPreviewDto
        {
            MemberPackageId = memberPackage.Id,
            SourcePaidAmount = paidAmount,
            UsedValue = usedValue,
            RemainingValue = remainingValue,
            RemainingDays = remainingDays,
            RemainingSessions = memberPackage.RemainingCheckins,
            RemainingDebt = remainingDebt,
            IsPtPackage = isPtPackage,
            SourceTrainerId = memberPackage.TrainerId,
            SourceTrainerName = memberPackage.TrainerId.HasValue ? trainerDict.GetValueOrDefault(memberPackage.TrainerId.Value) : null,
            SourceTrainerPricePerSession = sourceUnitPrice,
            TargetTrainerPricePerSession = targetUnitPrice,
            TrainerUpgradeFee = trainerUpgradeFee,
            RequireSequential = sequentialPackages.Any(s => s.MatchesTrainer),
            SequentialPackages = sequentialPackages
        });
    }
}
