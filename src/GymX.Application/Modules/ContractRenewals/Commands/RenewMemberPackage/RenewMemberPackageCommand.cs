using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractRenewals.DTOs.Request;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;

public sealed record RenewMemberPackageCommand(
    Guid MemberId,
    int? ExtensionDays,
    int? AdditionalSessions,
    decimal Price,
    string? PaymentMethod = null,
    string? Note = null,
    Guid? PackageId = null,
    string? TicketCode = null,
    string? RenewalType = null,
    int? ExtensionMonths = null,
    DateOnly? ExtensionDate = null,
    decimal DiscountPercent = 0m,
    decimal DiscountAmount = 0m,
    Guid? SalesEmployeeId = null,
    bool ApplyVat = false,
    decimal VatPercent = 0m,
    bool PriceIncludesVat = false,
    DateOnly? NewEndDate = null,
    decimal? PaidAmount = null,
    bool ActivateImmediately = true) : IRequest<Result<MemberPackageDetailDto>>
{
    public static RenewMemberPackageCommand FromRequest(Guid memberId, RenewPackageRequest req) => new(
        memberId,
        req.ExtensionDays,
        req.AdditionalSessions,
        req.Price,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        req.PackageId,
        string.IsNullOrWhiteSpace(req.TicketCode) ? null : req.TicketCode.Trim(),
        string.IsNullOrWhiteSpace(req.RenewalType) ? null : req.RenewalType.Trim().ToUpperInvariant(),
        req.ExtensionMonths,
        req.ExtensionDate,
        req.DiscountPercent,
        req.DiscountAmount,
        req.SalesEmployeeId,
        req.ApplyVat,
        req.VatPercent,
        req.PriceIncludesVat,
        req.NewEndDate,
        req.PaidAmount,
        req.ActivateImmediately);
}
