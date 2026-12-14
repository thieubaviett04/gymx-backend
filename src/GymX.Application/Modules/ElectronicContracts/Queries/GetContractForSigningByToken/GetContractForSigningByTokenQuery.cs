using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.GetContractForSigningByToken;

public sealed record GetContractForSigningByTokenQuery(string SigningToken)
    : IRequest<Result<PublicContractSigningDto>>;
