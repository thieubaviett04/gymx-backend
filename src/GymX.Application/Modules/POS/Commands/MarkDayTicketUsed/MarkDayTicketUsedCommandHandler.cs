using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;

public class MarkDayTicketUsedCommandHandler(
    IDayTicketRepository dayTicketRepository,
    IUserRepository userRepository,
    IUnitOfWork unitOfWork) : IRequestHandler<MarkDayTicketUsedCommand, Result<DayTicketDto>>
{
    public async Task<Result<DayTicketDto>> Handle(
        MarkDayTicketUsedCommand request,
        CancellationToken cancellationToken)
    {
        var ticket = await dayTicketRepository.GetByIdAsync(request.Id, cancellationToken);
        if (ticket == null)
        {
            return Result.Failure<DayTicketDto>(Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé tập."));
        }

        if (ticket.Status == TicketStatus.Used)
        {
            return Result.Failure<DayTicketDto>(Error.Conflict("DayTicket.AlreadyUsed", "Vé tập đã được sử dụng trước đó."));
        }

        if (ticket.Status == TicketStatus.Cancelled)
        {
            return Result.Failure<DayTicketDto>(Error.Validation("DayTicket.Cancelled", "Vé tập đã bị hủy, không thể sử dụng."));
        }

        ticket.MarkAsUsed();
        dayTicketRepository.Update(ticket);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var staff = await userRepository.GetByIdAsync(ticket.SoldBy, cancellationToken);
        var staffName = staff != null ? (string.IsNullOrWhiteSpace(staff.FullName) ? staff.Email : staff.FullName) : null;

        var dto = new DayTicketDto
        {
            Id = ticket.Id,
            TicketCode = $"DT-{ticket.Id.ToString()[..8].ToUpperInvariant()}",
            GuestName = ticket.GuestName,
            GuestPhone = ticket.GuestPhone,
            MemberId = ticket.MemberId,
            TicketDate = ticket.TicketDate,
            PriceAtPurchase = ticket.PriceAtPurchase,
            Status = ticket.Status,
            UsedAt = ticket.UsedAt,
            SoldByName = staffName,
            SoldBy = ticket.SoldBy
        };

        return Result.Success(dto);
    }
}
