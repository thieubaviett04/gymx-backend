using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Queries.GetTransferPreview;

public sealed record GetTransferPreviewQuery(
    Guid MemberId,
    Guid MemberPackageId,
    Guid? TargetMemberId = null,
    Guid? TrainerId = null) : IRequest<Result<TransferPreviewDto>>;
