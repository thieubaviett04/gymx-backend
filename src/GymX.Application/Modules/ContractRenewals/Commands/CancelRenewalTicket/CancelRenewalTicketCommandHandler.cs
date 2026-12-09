using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.CancelRenewalTicket;

public sealed class CancelRenewalTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractRenewalRepository renewalRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelRenewalTicketCommand, Result<RenewalTicketDetailDto>>
{
    public async Task<Result<RenewalTicketDetailDto>> Handle(CancelRenewalTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await renewalRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalNotFound);

        if (ticket.Status == RenewalTicketStatus.Cancelled)
            return Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalAlreadyCancelled);

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null && (mp.Status == MemberPackageStatus.Cancelled || mp.Status == MemberPackageStatus.TransferredOut))
            return Result.Failure<RenewalTicketDetailDto>(
                Error.Conflict(MemberPackageErrors.InvalidStatus.Code, "Không thể hủy phiếu gia hạn trên hợp đồng đã hủy hoặc đã sang nhượng."));

        if (mp is not null && ticket.Status == RenewalTicketStatus.Active)
        {
            var preVat = Math.Max(0m, ticket.TotalAmount - ticket.VatAmount);
            var targetStatus = !string.IsNullOrWhiteSpace(ticket.PreviousPackageStatus)
                ? ticket.PreviousPackageStatus
                : (mp.Status == MemberPackageStatus.Suspended ? MemberPackageStatus.Suspended : MemberPackageStatus.Active);
            mp.Renew(ticket.PreviousEndDate, ticket.AddedSessions > 0 ? -ticket.AddedSessions : null, -preVat, -ticket.VatAmount, targetStatus);
        }

        ticket.Cancel(command.Reason, currentUserService.Email ?? "System");

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
            {
                invoice.Cancel();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await renewalRepository.GetRenewalTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu gia hạn",
                $"Đã hủy phiếu gia hạn {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<RenewalTicketDetailDto>(ContractTicketErrors.RenewalCancelFailed);
    }
}
