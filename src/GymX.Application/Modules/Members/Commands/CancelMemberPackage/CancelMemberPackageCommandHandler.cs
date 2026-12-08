using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants.Members;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.CancelMemberPackage;

public class CancelMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IGenericRepository<MemberPackageFreezeHistory> freezeRepository,
    IGenericRepository<MemberPackageRenewalHistory> renewalRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IGenericRepository<MemberPackageTransferHistory>? transferRepository = null)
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
            return Result.Failure<bool>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy thông tin gói tập của hội viên"));
        }

        var userName = currentUserService.UserId?.ToString();
        memberPackage.Cancel(command.Reason ?? "Hủy hợp đồng từ quản trị viên", userName);

        var activeOrScheduledFreezes = (await freezeRepository.GetAllAsync(cancellationToken))
            .Where(f => f.MemberPackageId == memberPackage.Id &&
                 (f.Status == FreezeTicketStatus.Active ||
                  f.Status == FreezeTicketStatus.Scheduled ||
                  f.Status == FreezeTicketStatus.PendingPayment))
            .ToList();
        foreach (var freezeTicket in activeOrScheduledFreezes)
        {
            freezeTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
        }

        var pendingRenewals = (await renewalRepository.GetAllAsync(cancellationToken))
            .Where(r => r.MemberPackageId == memberPackage.Id && r.Status == RenewalTicketStatus.PendingPayment)
            .ToList();
        foreach (var renewalTicket in pendingRenewals)
        {
            renewalTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
        }

        if (transferRepository is not null)
        {
            var pendingTransfers = (await transferRepository.GetAllAsync(cancellationToken))
                .Where(t => t.SourceMemberPackageId == memberPackage.Id && t.Status == TransferTicketStatus.PendingPayment)
                .ToList();
            foreach (var transferTicket in pendingTransfers)
            {
                transferTicket.Cancel("Hợp đồng đã bị hủy", currentUserService.Email ?? userName);
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var contractRef = string.IsNullOrWhiteSpace(memberPackage.ContractNumber) ? "hội viên" : memberPackage.ContractNumber;
        await notificationService.NotifyActivityAsync(
            "Hủy hợp đồng hội viên",
            $"đã hủy hợp đồng {contractRef}.",
            GymX.Domain.Constants.NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
