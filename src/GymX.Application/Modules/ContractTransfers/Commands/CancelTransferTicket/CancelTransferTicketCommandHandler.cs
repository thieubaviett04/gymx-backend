using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.CancelTransferTicket;

public sealed class CancelTransferTicketCommandHandler(
    IContractTransferRepository transferRepository,
    IInvoiceRepository invoiceRepository,
    IContractTicketLifecycleService lifecycleService,
    ICurrentUserService currentUserService,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository)
    : IRequestHandler<CancelTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(
        CancelTransferTicketCommand command,
        CancellationToken cancellationToken)
    {
        var transferTicket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (transferTicket is null)
        {
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferNotFound);
        }

        if (transferTicket.Status == TransferTicketStatus.Cancelled)
        {
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferAlreadyCancelled);
        }

        var electronicContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Transfer,
            transferTicket.Id,
            cancellationToken);

        var pendingInvoice = transferTicket.InvoiceId.HasValue
            ? await invoiceRepository.GetByIdAsync(transferTicket.InvoiceId.Value, cancellationToken)
            : null;

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await lifecycleService.RevertTransferOnCancelAsync(
                transferTicket,
                command.Reason,
                currentUserService.Email ?? ElectronicContractDefaults.SystemActorName,
                cancellationToken);

            if (electronicContract is not null && !electronicContract.IsSigned() && !electronicContract.IsCancelled())
            {
                electronicContract.MarkCancelled();
                electronicContractRepository.Update(electronicContract);
            }

            if (pendingInvoice is not null && pendingInvoice.Status == InvoiceStatus.Pending)
            {
                pendingInvoice.Cancel();
            }

            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        var detailDto = await transferRepository.GetTransferTicketDetailAsync(transferTicket.Id, cancellationToken);
        if (detailDto is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Hủy phiếu chuyển nhượng",
                $"Đã hủy phiếu chuyển nhượng {transferTicket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detailDto is not null
            ? Result.Success(detailDto)
            : Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferCancelFailed);
    }
}
