using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Application.Modules.ElectronicContracts.Commands.RefreshPendingElectronicContract;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;

public sealed class UpdateTransferTicketCommandHandler(
    IContractTransferRepository transferRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork,
    IElectronicContractRepository electronicContractRepository,
    ISender sender)
    : IRequestHandler<UpdateTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(
        UpdateTransferTicketCommand command,
        CancellationToken cancellationToken)
    {
        var transferTicket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (transferTicket is null)
        {
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferNotFound);
        }

        if (transferTicket.Status == TransferTicketStatus.Cancelled)
        {
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferCancelled);
        }

        if (transferTicket.Status != TransferTicketStatus.PendingSignature)
        {
            return Result.Failure<TransferTicketDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);
        }

        var electronicContract = await electronicContractRepository.GetByReferenceAsync(
            ElectronicContractDocumentType.Transfer,
            transferTicket.Id,
            cancellationToken);
        if (electronicContract is not null &&
            (electronicContract.Status != ElectronicContractStatus.PendingSignature ||
             electronicContract.HasAnyPartySigned()))
        {
            return Result.Failure<TransferTicketDetailDto>(ElectronicContractErrors.ContractLockedAfterSigning);
        }

        transferTicket.UpdateDetails(null, null, command.FeePayer);

        await unitOfWork.ExecuteInTransactionAsync(async () =>
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }, cancellationToken);

        await sender.Send(
            new RefreshPendingElectronicContractCommand(ElectronicContractDocumentType.Transfer, transferTicket.Id),
            cancellationToken);

        var detailDto = await transferRepository.GetTransferTicketDetailAsync(transferTicket.Id, cancellationToken);
        if (detailDto is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu chuyển nhượng",
                $"Đã cập nhật phiếu chuyển nhượng {transferTicket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detailDto is not null
            ? Result.Success(detailDto)
            : Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferUpdateFailed);
    }
}
