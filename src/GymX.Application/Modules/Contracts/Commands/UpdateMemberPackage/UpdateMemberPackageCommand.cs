using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.UpdateMemberPackage;

public sealed record UpdateMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    DateOnly? StartDate,
    Guid? TrainerId,
    Guid? SalesEmployeeId,
    DateOnly? ContractDate,
    DateOnly? CustomerSignedDate,
    int? BonusMonths,
    int? BonusDays,
    int? BonusSessions,
    decimal? DiscountAmount,
    decimal? DiscountPercent,
    bool? ApplyVat,
    decimal? VatPercent,
    string? PaymentMethod,
    string? CouponCode,
    string? PromotionName,
    string? Note,
    string? Terms,
    Guid? NewPackageId = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static UpdateMemberPackageCommand FromRequest(Guid memberId, Guid packageId, UpdateMemberPackageRequest request)
    {
        return new UpdateMemberPackageCommand(
            memberId,
            packageId,
            request.StartDate,
            request.TrainerId,
            request.SalesEmployeeId,
            request.ContractDate,
            request.CustomerSignedDate,
            request.BonusMonths,
            request.BonusDays,
            request.BonusSessions,
            request.DiscountAmount,
            request.DiscountPercent,
            request.ApplyVat,
            request.VatPercent,
            request.PaymentMethod,
            request.CouponCode,
            request.PromotionName,
            request.Note,
            request.Terms,
            request.NewPackageId);
    }
}
