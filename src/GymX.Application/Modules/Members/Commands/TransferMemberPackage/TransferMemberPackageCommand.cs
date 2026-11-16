using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.TransferMemberPackage;

public record TransferMemberPackageCommand(
    Guid SourceMemberId,
    Guid PackageId,
    Guid TargetMemberId,
    decimal? TransferFee = null,
    string? PaymentMethod = null,
    string? Note = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static TransferMemberPackageCommand FromRequest(Guid sourceMemberId, Guid packageId, TransferPackageRequest req) => new(
        sourceMemberId,
        packageId,
        req.TargetMemberId,
        req.TransferFee,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim());
}
