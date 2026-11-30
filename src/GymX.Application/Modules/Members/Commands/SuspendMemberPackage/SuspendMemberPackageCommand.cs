using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.SuspendMemberPackage;

public record SuspendMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    int FreezeDays,
    string? Reason = null,
    string? Note = null,
    string? TicketCode = null,
    DateOnly? FreezeStartDate = null,
    decimal? FreezeFee = null,
    string? PaymentMethod = null) : IRequest<Result<MemberPackageDetailDto>>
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
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim());
}
