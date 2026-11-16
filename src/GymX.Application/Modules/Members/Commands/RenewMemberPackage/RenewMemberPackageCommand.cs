using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RenewMemberPackage;

public record RenewMemberPackageCommand(
    Guid MemberId,
    int? ExtensionDays,
    int? AdditionalSessions,
    decimal Price,
    string? PaymentMethod = null,
    string? Note = null,
    Guid? PackageId = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static RenewMemberPackageCommand FromRequest(Guid memberId, RenewPackageRequest req) => new(
        memberId,
        req.ExtensionDays,
        req.AdditionalSessions,
        req.Price,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        req.PackageId);
}
