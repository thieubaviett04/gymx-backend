using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.CancelFreezeTicket;

public sealed class CancelFreezeTicketCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IContractFreezeRepository freezeRepository,
    IInvoiceRepository invoiceRepository,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelFreezeTicketCommand, Result<FreezeTicketDetailDto>>
{
    public async Task<Result<FreezeTicketDetailDto>> Handle(CancelFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeNotFound);

        if (ticket.Status == FreezeTicketStatus.Cancelled)
            return Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeAlreadyCancelled);

        var mp = await memberPackageRepository.GetByIdAsync(ticket.MemberPackageId, cancellationToken);
        if (mp is not null)
        {
            if (ticket.Status == FreezeTicketStatus.Active)
            {
                if (mp.Status == MemberPackageStatus.Suspended)
                {
                    mp.Reinstate(0);
                    mp.AdjustDatesForFreeze(-ticket.AddedExtensionDays);
                }
            }
            else if (ticket.Status == FreezeTicketStatus.EarlyResumed || ticket.Status == FreezeTicketStatus.Resumed)
            {
                var actualDays = Math.Max(0, (ticket.ActualResumeDate ?? ticket.ResumeDate).DayNumber - ticket.FreezeStartDate.DayNumber);
                mp.AdjustDatesForFreeze(-actualDays);
            }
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

        var detail = await freezeRepository.GetFreezeTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu bảo lưu",
                $"Đã hủy phiếu bảo lưu {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<FreezeTicketDetailDto>(ContractTicketErrors.FreezeCancelFailed);
    }
}
