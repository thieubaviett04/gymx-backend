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
    string? Note = null,
    string? TicketCode = null,
    string? NewContractNumber = null,
    DateOnly? TransferDate = null,
    string? FeePayer = null,
    Guid? SequentialPackageId = null,
    bool ApplyVat = false,
    decimal VatPercent = 0m,
    bool PriceIncludesVat = false,
    decimal? PaidAmount = null,
    bool ActivateImmediately = true,
    Guid? SalesEmployeeId = null,
    string? Reason = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static TransferMemberPackageCommand FromRequest(Guid sourceMemberId, Guid packageId, TransferPackageRequest req) => new(
        sourceMemberId,
        packageId,
        req.TargetMemberId,
        req.TransferFee,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
        string.IsNullOrWhiteSpace(req.Note) ? null : req.Note.Trim(),
        string.IsNullOrWhiteSpace(req.TicketCode) ? null : req.TicketCode.Trim(),
        string.IsNullOrWhiteSpace(req.NewContractNumber) ? null : req.NewContractNumber.Trim(),
        req.TransferDate,
        string.IsNullOrWhiteSpace(req.FeePayer) ? null : req.FeePayer.Trim().ToUpperInvariant(),
        req.SequentialPackageId,
        req.ApplyVat,
        req.VatPercent,
        req.PriceIncludesVat,
        req.PaidAmount,
        req.ActivateImmediately,
        req.SalesEmployeeId,
        string.IsNullOrWhiteSpace(req.Reason) ? null : req.Reason.Trim());
}
