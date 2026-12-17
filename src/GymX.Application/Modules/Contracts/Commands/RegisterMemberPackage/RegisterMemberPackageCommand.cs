using GymX.Application.Modules.Contracts.DTOs.Request;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;

public sealed record RegisterMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    DateOnly StartDate,
    decimal? Price = null,
    string? PaymentMethod = null,
    string? Note = null,
    Guid? TrainerId = null,
    string? ContractNumber = null,
    DateOnly? ContractDate = null,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    int BonusMonths = 0,
    int BonusDays = 0,
    Guid? SalesEmployeeId = null,
    DateOnly? CustomerSignedDate = null,
    string? Terms = null,
    int BonusSessions = 0,
    string? CouponCode = null,
    string? PromotionName = null,
    bool ApplyVat = false,
    decimal VatPercent = 0m,
    Guid? CreatorEmployeeId = null,
    bool RequireElectronicSignature = false) : IRequest<Result<MemberPackageDetailDto>>
{
    public static RegisterMemberPackageCommand FromRequest(Guid memberId, RegisterMemberPackageRequest req) => new(
        memberId,
        req.PackageId,
        req.StartDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
        req.EffectivePrice,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        req.TrainerId,
        string.IsNullOrWhiteSpace(req.ContractNumber) ? null : req.ContractNumber.Trim(),
        req.ContractDate,
        req.DiscountPercent,
        req.DiscountAmount,
        req.BonusMonths,
        req.BonusDays,
        req.SalesEmployeeId,
        req.CustomerSignedDate,
        string.IsNullOrWhiteSpace(req.Terms) ? null : req.Terms.Trim(),
        req.BonusSessions,
        string.IsNullOrWhiteSpace(req.CouponCode) ? null : req.CouponCode.Trim(),
        string.IsNullOrWhiteSpace(req.PromotionName) ? null : req.PromotionName.Trim(),
        req.ApplyVat,
        req.VatPercent,
        req.CreatorEmployeeId,
        req.RequireElectronicSignature);
}
