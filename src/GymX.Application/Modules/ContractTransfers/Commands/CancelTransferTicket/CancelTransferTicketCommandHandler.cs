using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;

public sealed class CancelTransferTicketCommandHandler(
    IContractTransferRepository transferRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(CancelTransferTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferNotFound);

        if (ticket.Status == TransferTicketStatus.Cancelled)
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferAlreadyCancelled);

        await lifecycleService.RevertTransferOnCancelAsync(
            ticket,
            command.Reason,
            currentUserService.Email ?? "System",
            cancellationToken);

        if (ticket.InvoiceId.HasValue)
        {
            var invoice = await invoiceRepository.GetByIdAsync(ticket.InvoiceId.Value, cancellationToken);
            if (invoice is not null && invoice.Status == InvoiceStatus.Pending)
            {
                invoice.Cancel();
            }
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await transferRepository.GetTransferTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu chuyển nhượng",
                $"Đã hủy phiếu chuyển nhượng {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferCancelFailed);
    }
}
