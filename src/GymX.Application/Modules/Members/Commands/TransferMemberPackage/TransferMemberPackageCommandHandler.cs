using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.TransferMemberPackage;

public class TransferMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<TransferMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        TransferMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        if (command.SourceMemberId == command.TargetMemberId)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.InvalidTarget", "Không thể chuyển nhượng gói tập cho chính hội viên này."));
        }

        var sourcePackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.SourceMemberId, cancellationToken);

        if (sourcePackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên chuyển nhượng."));
        }

        if (sourcePackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.NotActive", "Chỉ có thể chuyển nhượng gói tập đang trong trạng thái hiệu lực."));
        }

        var targetMember = await memberRepository.GetByIdAsync(command.TargetMemberId, cancellationToken);
        if (targetMember is null || targetMember.IsDeleted)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Member.TargetNotFound", "Không tìm thấy thông tin hội viên nhận chuyển nhượng."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var transferDate = command.TransferDate ?? vnToday;
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? $"CN-{vnToday:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : command.TicketCode;
        var newContractNumber = string.IsNullOrWhiteSpace(command.NewContractNumber)
            ? $"HD-{vnToday:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : command.NewContractNumber;
        var feePayer = string.IsNullOrWhiteSpace(command.FeePayer) ? "RECIPIENT" : command.FeePayer;

        sourcePackage.TransferTo(command.TargetMemberId, command.TransferFee, feePayer, ticketCode, command.Note);

        var remainingDays = sourcePackage.EndDate > transferDate ? sourcePackage.EndDate.DayNumber - transferDate.DayNumber : 30;
        var newEndDate = transferDate.AddDays(Math.Max(1, remainingDays));

        var newPackage = MemberPackage.Create(
            command.TargetMemberId,
            sourcePackage.PackageId,
            command.TransferFee ?? 0,
            transferDate,
            newEndDate,
            sourcePackage.RemainingCheckins,
            registeredBy: null,
            totalSessions: sourcePackage.TotalSessions,
            trainerId: sourcePackage.TrainerId);

        newPackage.SetContractMetadata(
            newContractNumber,
            transferDate,
            0m,
            0m,
            0,
            0,
            sourcePackage.SalesEmployeeId,
            null,
            sourcePackage.Terms,
            command.Note);

        newPackage.Activate();
        await memberPackageRepository.AddAsync(newPackage, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var package = await packageRepository.GetByIdAsync(newPackage.PackageId, cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = newPackage.Id,
            PackageId = newPackage.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = newPackage.Status,
            StartDate = newPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = newPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = newPackage.TotalSessions,
            UsedSessions = 0,
            RemainingSessions = newPackage.RemainingCheckins,
            Price = newPackage.PriceAtPurchase,
            TrainerId = newPackage.TrainerId,
            ContractNumber = newPackage.ContractNumber,
            ContractDate = newPackage.ContractDate?.ToString("yyyy-MM-dd"),
            LastTicketCode = ticketCode,
            TransferFee = command.TransferFee,
            FeePayer = feePayer,
            Note = command.Note,
            CreatedDate = newPackage.CreatedDate
        });
    }
}
