using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.RevokeCancellationTicket;

public sealed class RevokeCancellationTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractCancellationRepository cancellationRepository,
    IContractFreezeRepository contractFreezeRepository,
    IExpenseRepository expenseRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RevokeCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(RevokeCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationNotFound);

        if (ticket.Status == CancellationTicketStatus.Revoked)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationAlreadyRevoked);

        var memberPackage = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (memberPackage is null)
            return Result.Failure<CancellationTicketDetailDto>(MemberPackageErrors.NotFound);

        var wasPendingPayment = ticket.Status == CancellationTicketStatus.PendingPayment;
        ticket.Revoke(currentUserService.Email ?? "System", command.Reason);
        if (!wasPendingPayment)
        {
            memberPackage.RevokeCancel(ticket.PreviousPackageStatus);

            if (memberPackage.Status == MemberPackageStatus.Suspended)
            {
                var autoCancelledFreeze = await contractFreezeRepository.GetLatestAutoCancelledByPackageIdAsync(
                    memberPackage.Id,
                    "Hợp đồng đã bị hủy",
                    cancellationToken);

                if (autoCancelledFreeze is not null)
                {
                    autoCancelledFreeze.RevokeCancel();
                }
                else
                {
                    memberPackage.Reinstate(0);
                }
            }
        }

        if (ticket.ExpenseId.HasValue)
        {
            var expense = await expenseRepository.GetByIdAsync(ticket.ExpenseId.Value, cancellationToken);
            if (expense is not null && expense.Status != ExpenseStatus.Cancelled)
            {
                var currentUserId = Guid.TryParse(currentUserService.UserId, out var uid) ? uid : Guid.Empty;
                var cancelReason = string.IsNullOrWhiteSpace(command.Reason)
                    ? $"Thu hồi phiếu hủy hợp đồng {ticket.TicketCode}"
                    : $"Thu hồi phiếu hủy {ticket.TicketCode}: {command.Reason.Trim()}";
                expense.Cancel(currentUserId, cancelReason);
            }
        }

        var packageInvoices = await invoiceRepository.GetByReferenceIdAsync(ticket.MemberPackageId, cancellationToken);
        foreach (var inv in packageInvoices.Where(i =>
                     i.ReferenceType == InvoiceReferenceType.PackageCancellation &&
                     i.Status != InvoiceStatus.Cancelled))
        {
            inv.Cancel();
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await cancellationRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Thu hồi phiếu hủy hợp đồng",
                $"Đã thu hồi phiếu hủy {detail.TicketCode} cho hợp đồng {memberPackage.ContractNumber ?? memberPackage.Id.ToString()}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationRevokeFailed);
    }
}
