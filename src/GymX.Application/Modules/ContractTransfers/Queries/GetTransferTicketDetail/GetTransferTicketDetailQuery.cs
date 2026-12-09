using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferTicketDetail;

public sealed record GetTransferTicketDetailQuery(Guid TicketId) : IRequest<Result<TransferTicketDetailDto>>;
