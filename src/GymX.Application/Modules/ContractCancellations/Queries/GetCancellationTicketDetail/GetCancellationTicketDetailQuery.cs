using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancellationTicketDetail;

public sealed record GetCancellationTicketDetailQuery(Guid TicketId) : IRequest<Result<CancellationTicketDetailDto>>;
