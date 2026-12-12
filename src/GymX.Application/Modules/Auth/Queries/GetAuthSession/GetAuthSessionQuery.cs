using MediatR;

namespace GymX.Application.Modules.Auth.Queries.GetAuthSession;

public sealed record GetAuthSessionQuery(Guid UserId) : IRequest<bool>;
