using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.UpdateTransferTicket;

public sealed class UpdateTransferTicketCommandHandler(
    IContractTransferRepository transferRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateTransferTicketCommand, Result<TransferTicketDetailDto>>
{
    public async Task<Result<TransferTicketDetailDto>> Handle(UpdateTransferTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await transferRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferNotFound);

        if (ticket.Status == TransferTicketStatus.Cancelled)
            return Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferCancelled);

        ticket.UpdateDetails(null, null, command.FeePayer);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await transferRepository.GetTransferTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu chuyển nhượng",
                $"Đã cập nhật phiếu chuyển nhượng {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<TransferTicketDetailDto>(ContractTicketErrors.TransferUpdateFailed);
    }
}
