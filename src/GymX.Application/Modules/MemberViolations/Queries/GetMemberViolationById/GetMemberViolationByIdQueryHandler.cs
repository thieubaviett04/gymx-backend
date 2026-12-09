using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.MemberViolations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.MemberViolations.Queries.GetMemberViolationById;

public class GetMemberViolationByIdQueryHandler(IMemberViolationRepository repository)
    : IRequestHandler<GetMemberViolationByIdQuery, Result<MemberViolationDetailDto>>
{
    public async Task<Result<MemberViolationDetailDto>> Handle(
        GetMemberViolationByIdQuery request,
        CancellationToken cancellationToken)
    {
        var detail = await repository.GetDetailByIdAsync(request.Id, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<MemberViolationDetailDto>(
                Error.NotFound("MemberViolation.NotFound", "Biên bản vi phạm hội viên không tồn tại."));
        }

        return Result.Success(detail);
    }
}
