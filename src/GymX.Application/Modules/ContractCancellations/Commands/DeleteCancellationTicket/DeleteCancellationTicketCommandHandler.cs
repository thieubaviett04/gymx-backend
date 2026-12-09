using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Commands.DeleteCancellationTicket;

public sealed class DeleteCancellationTicketCommandHandler(
    IContractCancellationRepository cancellationRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteCancellationTicketCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteCancellationTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await cancellationRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null || ticket.Status == CancellationTicketStatus.Deleted)
            return Result.Failure<bool>(ContractTicketErrors.CancellationNotFound);

        if (ticket.Status != CancellationTicketStatus.Revoked)
            return Result.Failure<bool>(ContractTicketErrors.CancellationNotRevoked);

        ticket.SoftDelete();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa phiếu hủy hợp đồng",
            $"Đã xóa phiếu hủy {ticket.TicketCode}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
