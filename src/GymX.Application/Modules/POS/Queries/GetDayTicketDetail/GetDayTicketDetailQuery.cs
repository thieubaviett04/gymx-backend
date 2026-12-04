using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTicketDetail;

public record GetDayTicketDetailQuery(Guid Id) : IRequest<Result<DayTicketDto>>;

public class GetDayTicketDetailQueryHandler(IDayTicketRepository dayTicketRepository)
    : IRequestHandler<GetDayTicketDetailQuery, Result<DayTicketDto>>
{
    public async Task<Result<DayTicketDto>> Handle(
        GetDayTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var dto = await dayTicketRepository.GetTicketDetailByIdAsync(request.Id, cancellationToken);
        if (dto is null)
        {
            return Result.Failure<DayTicketDto>(Error.NotFound("DayTicket.NotFound", "Không tìm thấy vé ngày."));
        }

        return Result.Success(dto);
    }
}
