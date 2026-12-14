using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.SignElectronicContract;

public sealed record SignElectronicContractCommand(
    string SigningToken,
    string OtpCode,
    string SignatureImageBase64,
    bool AcceptedTerms,
    string? SignerIpAddress,
    string? SignerUserAgent)
    : IRequest<Result<SignElectronicContractResultDto>>;
