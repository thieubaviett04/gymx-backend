using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.DeleteFreezeTicket;

public sealed class DeleteFreezeTicketCommandHandler(
    IContractFreezeRepository freezeRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteFreezeTicketCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(DeleteFreezeTicketCommand command, CancellationToken cancellationToken)
    {
        var ticket = await freezeRepository.GetByIdAsync(command.TicketId, cancellationToken);
        if (ticket is null || ticket.Status == FreezeTicketStatus.Deleted)
            return Result.Failure<bool>(ContractTicketErrors.FreezeNotFound);

        if (ticket.Status != FreezeTicketStatus.Cancelled)
            return Result.Failure<bool>(ContractTicketErrors.FreezeNotCancelled);

        ticket.SoftDelete();
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa phiếu bảo lưu",
            $"Đã xóa phiếu bảo lưu {ticket.TicketCode}.",
            NotificationType.Document,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
