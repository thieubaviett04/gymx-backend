using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.UpdateCancellationTicket;

public sealed class UpdateCancellationTicketCommandHandler(
    IContractCancellationRepository cancellationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdateCancellationTicketCommand, Result<CancellationTicketDetailDto>>
{
    public async Task<Result<CancellationTicketDetailDto>> Handle(UpdateCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationNotFound);

        if (ticket.Status == CancellationTicketStatus.Revoked)
            return Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationRevoked);

        ticket.UpdateDetails(command.CancelFee, command.RefundAmount, command.RefundDate, command.Reason, command.Note);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await cancellationRepository.GetCancellationTicketDetailAsync(ticket.Id, cancellationToken);
        if (detail is not null)
        {
            await notificationService.NotifyActivityAsync(
                "Cập nhật phiếu hủy hợp đồng",
                $"Đã cập nhật phiếu hủy {ticket.TicketCode}.",
                NotificationType.Document,
                cancellationToken: cancellationToken);
        }

        return detail is not null
            ? Result.Success(detail)
            : Result.Failure<CancellationTicketDetailDto>(ContractTicketErrors.CancellationUpdateFailed);
    }
}
