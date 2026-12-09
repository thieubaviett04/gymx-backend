using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;

public class MarkDayTicketUsedCommandHandler(
    IDayTicketRepository dayTicketRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork) : IRequestHandler<MarkDayTicketUsedCommand, Result<DayTicketDto>>
{
    public async Task<Result<DayTicketDto>> Handle(
        MarkDayTicketUsedCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket == null)
        {
            return Result.Failure<DayTicketDto>(Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày."));
        }

        if (ticket.Status == TicketStatus.PendingPayment)
        {
            return Result.Failure<DayTicketDto>(Error.Validation("DayTicket.PendingPayment", "Vé chưa hoàn tất thanh toán, không thể check-in."));
        }

        if (ticket.Status == TicketStatus.Used)
        {
            return Result.Failure<DayTicketDto>(Error.Conflict("DayTicket.AlreadyUsed", "Vé ngày đã được sử dụng trước đó."));
        }

        if (ticket.Status == TicketStatus.Cancelled)
        {
            return Result.Failure<DayTicketDto>(Error.Validation("DayTicket.Cancelled", "Vé ngày đã bị hủy, không thể sử dụng."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        if (ticket.TicketDate > vnToday)
        {
            return Result.Failure<DayTicketDto>(Error.Validation(
                "DayTicket.NotEffectiveYet",
                $"Vé ngày có hiệu lực vào ngày {ticket.TicketDate:dd/MM/yyyy}, chưa đến ngày sử dụng."));
        }

        if (ticket.TicketDate < vnToday)
        {
            return Result.Failure<DayTicketDto>(Error.Validation(
                "DayTicket.Expired",
                $"Vé ngày có hiệu lực ngày {ticket.TicketDate:dd/MM/yyyy} đã hết hạn sử dụng."));
        }

        ticket.MarkAsUsed();
        dayTicketRepository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var dto = await dayTicketRepository.GetTicketDetailByIdAsync(ticket.Id, cancellationToken);
        await notificationService.NotifyActivityAsync(
            "Check-in vé ngày",
            $"đã xác nhận sử dụng vé {ticket.TicketCode} ({dto?.CustomerName ?? ticket.GuestName ?? "Khách vãng lai"}).",
            NotificationType.System,
            cancellationToken: cancellationToken);

        return dto is not null
            ? Result.Success(dto)
            : Result.Failure<DayTicketDto>(Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày."));
    }
}
