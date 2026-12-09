using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.POS.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.POS.Queries.GetDayTicketDetail;

public sealed class GetDayTicketDetailQueryHandler(IDayTicketRepository dayTicketRepository)
    : IRequestHandler<GetDayTicketDetailQuery, Result<DayTicketDto>>
{
    public async Task<Result<DayTicketDto>> Handle(
        GetDayTicketDetailQuery request,
        CancellationToken cancellationToken)
    {
        var dto = await dayTicketRepository.GetTicketDetailByIdAsync(request.Id, cancellationToken);
        return dto is not null
            ? Result.Success(dto)
            : Result.Failure<DayTicketDto>(DayTicketErrors.NotFound);
    }
}
