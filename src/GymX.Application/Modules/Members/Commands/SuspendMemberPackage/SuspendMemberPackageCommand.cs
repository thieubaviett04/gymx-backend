using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.SuspendMemberPackage;

public record SuspendMemberPackageCommand(
    Guid MemberId,
    Guid PackageId,
    int FreezeDays,
    string Reason,
    string? Note = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static SuspendMemberPackageCommand FromRequest(Guid memberId, Guid packageId, FreezePackageRequest req) => new(
        memberId,
        packageId,
        req.FreezeDays,
        req.Reason.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim());
}
