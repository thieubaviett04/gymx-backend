using GymX.Application.Modules.ContractCancellations.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractCancellations.Queries.GetCancelPreview;

public sealed record GetCancelPreviewQuery(Guid MemberId, Guid MemberPackageId) : IRequest<Result<CancelPreviewDto>>;
