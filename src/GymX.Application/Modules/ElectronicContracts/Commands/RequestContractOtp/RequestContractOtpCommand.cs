using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.RequestContractOtp;

public sealed record RequestContractOtpCommand(string SigningToken)
    : IRequest<Result<ContractOtpResponseDto>>;
