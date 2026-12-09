using GymX.Application.Modules.ContractFreezes.DTOs.Request;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractFreezes.Commands.SuspendMemberPackage;

public sealed record SuspendMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    int FreezeDays,
    string? Reason = null,
    string? Note = null,
    string? TicketCode = null,
    DateOnly? FreezeStartDate = null,
    decimal? FreezeFee = null,
    string? PaymentMethod = null,
    int FreezeMonths = 0,
    DateOnly? ResumeDate = null,
    bool ApplyVat = false,
    decimal VatPercent = 0m,
    bool PriceIncludesVat = false,
    decimal? PaidAmount = null,
    bool ActivateImmediately = true,
    Guid? SalesEmployeeId = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static SuspendMemberPackageCommand FromRequest(Guid memberId, Guid packageId, FreezePackageRequest req) => new(
        memberId,
        packageId,
        req.FreezeDays,
        string.IsNullOrWhiteSpace(req.Reason) ? null : req.Reason.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        string.IsNullOrWhiteSpace(req.TicketCode) ? null : req.TicketCode.Trim(),
        req.FreezeStartDate,
        req.FreezeFee,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        req.FreezeMonths,
        req.ResumeDate,
        req.ApplyVat,
        req.VatPercent,
        req.PriceIncludesVat,
        req.PaidAmount,
        req.ActivateImmediately,
        req.SalesEmployeeId);
}
