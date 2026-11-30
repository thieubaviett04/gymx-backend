using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.SuspendMemberPackage;

public class SuspendMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SuspendMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        SuspendMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên."));
        }

        if (memberPackage.Status != MemberPackageStatus.Active)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.NotActive", "Chỉ có thể bảo lưu gói tập đang trong trạng thái hiệu lực."));
        }

        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var freezeStartDate = command.FreezeStartDate ?? vnToday;
        var suspendedUntil = freezeStartDate.AddDays(command.FreezeDays);
        var ticketCode = string.IsNullOrWhiteSpace(command.TicketCode)
            ? $"BL-{vnToday:yyyyMMdd}-{Guid.NewGuid().ToString("N")[..6].ToUpperInvariant()}"
            : command.TicketCode;

        memberPackage.Suspend(
            suspendedUntil,
            command.Reason,
            freezeStartDate,
            command.FreezeFee,
            ticketCode,
            command.Note);

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var package = await packageRepository.GetByIdAsync(memberPackage.PackageId, cancellationToken);

        return Result.Success(new MemberPackageDetailDto
        {
            Id = memberPackage.Id,
            PackageId = memberPackage.PackageId,
            PackageName = package?.Name ?? string.Empty,
            PackageCode = package?.PackageCode ?? string.Empty,
            Status = memberPackage.Status,
            StartDate = memberPackage.StartDate.ToString("yyyy-MM-dd"),
            EndDate = memberPackage.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = memberPackage.TotalSessions,
            UsedSessions = memberPackage.UsedSessions,
            RemainingSessions = memberPackage.RemainingCheckins,
            Price = memberPackage.PriceAtPurchase,
            FrozenDays = command.FreezeDays,
            FrozenFrom = freezeStartDate.ToString("yyyy-MM-dd"),
            FrozenUntil = suspendedUntil.ToString("yyyy-MM-dd"),
            FreezeReason = command.Reason,
            FreezeFee = command.FreezeFee,
            LastTicketCode = ticketCode,
            Note = memberPackage.NoteForAdmin,
            CreatedDate = memberPackage.CreatedDate
        });
    }
}
