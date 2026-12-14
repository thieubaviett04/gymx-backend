using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Commands.VerifyElectronicContractPdf;

public sealed record VerifyElectronicContractPdfCommand(byte[] PdfBytes)
    : IRequest<Result<ContractVerificationResultDto>>;
