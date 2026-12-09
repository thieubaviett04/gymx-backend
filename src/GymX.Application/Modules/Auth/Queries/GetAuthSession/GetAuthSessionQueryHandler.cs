using GymX.Application.Common.Interfaces.Repositories;
using MediatR;

namespace GymX.Application.Modules.Auth.Queries.GetAuthSession;

public sealed class GetAuthSessionQueryHandler(IUserRepository userRepository)
    : IRequestHandler<GetAuthSessionQuery, bool>
{
    public Task<bool> Handle(GetAuthSessionQuery request, CancellationToken cancellationToken)
        => userRepository.HasEmployeeProfileAsync(request.UserId, cancellationToken);
}
