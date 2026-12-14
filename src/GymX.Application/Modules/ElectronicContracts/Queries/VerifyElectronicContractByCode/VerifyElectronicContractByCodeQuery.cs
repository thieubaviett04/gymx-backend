using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.VerifyElectronicContractByCode;

public sealed record VerifyElectronicContractByCodeQuery(string ContractNumber)
    : IRequest<Result<ContractVerificationResultDto>>;
