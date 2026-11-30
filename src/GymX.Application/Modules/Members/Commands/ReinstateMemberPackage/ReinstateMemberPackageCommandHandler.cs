using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.ReinstateMemberPackage;

public class ReinstateMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ReinstateMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        ReinstateMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy gói tập của hội viên."));
        }

        if (memberPackage.Status != MemberPackageStatus.Suspended)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.Conflict("MemberPackage.NotSuspended", "Gói tập không ở trạng thái bảo lưu."));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var extensionDays = 0;
        if (memberPackage.SuspendedUntil.HasValue && memberPackage.SuspendedUntil.Value > today)
        {
            extensionDays = memberPackage.SuspendedUntil.Value.DayNumber - today.DayNumber;
        }

        memberPackage.Reinstate(Math.Max(0, extensionDays));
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
            CreatedDate = memberPackage.CreatedDate
        });
    }
}
