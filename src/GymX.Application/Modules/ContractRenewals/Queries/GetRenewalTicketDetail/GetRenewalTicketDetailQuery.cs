using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Queries.GetRenewalTicketDetail;

public sealed record GetRenewalTicketDetailQuery(Guid TicketId) : IRequest<Result<RenewalTicketDetailDto>>;
