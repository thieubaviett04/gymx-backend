using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.CancelMemberPackage;

public sealed class CancelMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository contractFreezeRepository,
    IContractRenewalRepository contractRenewalRepository,
    IContractTransferRepository contractTransferRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository? electronicContractRepository = null)
    : IRequestHandler<CancelMemberPackageCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        CancelMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<bool>(MemberPackageErrors.NotFound);
        }

        var userName = currentUserService.UserId?.ToString();
        memberPackage.Cancel(command.Reason ?? "Hủy hợp đồng từ quản trị viên", userName);

        var activeOrScheduledFreezes = await contractFreezeRepository.GetOpenByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        foreach (var freezeTicket in activeOrScheduledFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
        }

        var pendingRenewals = await contractRenewalRepository.GetPendingByPackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        foreach (var renewalTicket in pendingRenewals)
        {
            renewalTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
        }

        var pendingTransfers = await contractTransferRepository.GetPendingBySourcePackageIdAsync(
            memberPackage.Id,
            cancellationToken);
        foreach (var transferTicket in pendingTransfers)
        {
            transferTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
        }

        if (electronicContractRepository is not null)
        {
            var pendingContract = await electronicContractRepository.GetByReferenceAsync(
                ElectronicContractDocumentType.Registration,
                memberPackage.Id,
                cancellationToken);
            if (pendingContract is not null && !pendingContract.IsSigned() && !pendingContract.IsCancelled())
            {
                pendingContract.MarkCancelled();
                electronicContractRepository.Update(pendingContract);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "hội viên" : memberPackage.ContractNumber;
        await notificationService.NotifyActivityAsync(
            "Hủy hợp đồng hội viên",
            $"đã hủy hợp đồng {contractRef}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
