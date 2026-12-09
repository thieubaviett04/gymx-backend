using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.PayMemberPackage;

public sealed record PayMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    decimal Amount,
    string PaymentMethod = PaymentMethodType.Cash,
    string? Note = null) : IRequest<Result<MemberPackageDetailDto>>;
