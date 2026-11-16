using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RegisterMemberPackage;

public record RegisterMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    DateOnly StartDate,
    decimal? Price = null,
    string? PaymentMethod = null,
    string? Note = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static RegisterMemberPackageCommand FromRequest(Guid memberId, RegisterMemberPackageRequest req) => new(
        memberId,
        req.PackageId,
        req.StartDate ?? DateOnly.FromDateTime(DateTime.UtcNow),
        req.EffectivePrice,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim());
}
