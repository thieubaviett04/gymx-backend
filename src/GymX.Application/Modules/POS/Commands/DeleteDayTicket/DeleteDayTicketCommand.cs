using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.DeleteDayTicket;

public record DeleteDayTicketCommand(Guid Id) : IRequest<Result<bool>>;

public class DeleteDayTicketCommandHandler(
    IDayTicketRepository dayTicketRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<DeleteDayTicketCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        DeleteDayTicketCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket is null)
        {
            return Result.Failure<bool>(Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày."));
        }

        if (ticket.Status != TicketStatus.Cancelled)
        {
            return Result.Failure<bool>(Error.Conflict(
                "DayTicket.CannotDelete",
                "Chỉ có thể xóa vé đã ở trạng thái Đã hủy."));
        }

        dayTicketRepository.Delete(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        await notificationService.NotifyActivityAsync(
            "Xóa vé ngày",
            $"Đã xóa vé ngày {ticket.TicketCode}.",
            NotificationType.Payment,
            cancellationToken: cancellationToken);

        return Result.Success(true);
    }
}
