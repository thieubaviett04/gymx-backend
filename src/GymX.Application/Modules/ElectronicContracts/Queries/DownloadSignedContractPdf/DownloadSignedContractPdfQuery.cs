using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ElectronicContracts.Queries.DownloadSignedContractPdf;

public sealed record DownloadSignedContractPdfQuery(Guid? ContractId, string? SigningToken)
    : IRequest<Result<ContractPdfFileDto>>;
