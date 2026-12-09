using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractTransfers.DTOs.Request;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.ContractTransfers.Commands.TransferMemberPackage;

public sealed record TransferMemberPackageCommand(
    Guid SourceMemberId,
    Guid PackageId,
    Guid TargetMemberId,
    decimal? TransferFee = null,
    string? PaymentMethod = null,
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
    Guid? TrainerId = null,
    DateOnly? NewStartDate = null) : IRequest<Result<MemberPackageDetailDto>>
{
    public static TransferMemberPackageCommand FromRequest(Guid sourceMemberId, Guid packageId, TransferPackageRequest req) => new(
        sourceMemberId,
        packageId,
        req.TargetMemberId,
        req.TransferFee,
        string.IsNullOrWhiteSpace(req.PaymentMethod) ? null : req.PaymentMethod.Trim(),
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
        req.TrainerId,
        req.NewStartDate);
}
