using GymX.Application.Modules.ContractFreezes.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Queries.GetFreezeTicketDetail;

public sealed record GetFreezeTicketDetailQuery(Guid TicketId) : IRequest<Result<FreezeTicketDetailDto>>;
