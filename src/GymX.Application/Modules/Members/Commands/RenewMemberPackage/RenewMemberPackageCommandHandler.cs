using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.RenewMemberPackage;

public class RenewMemberPackageCommandHandler(
    IMemberRepository memberRepository,
    IMemberPackageRepository memberPackageRepository,
    IPackageRepository packageRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RenewMemberPackageCommand, Result<MemberPackageDetailDto>>
{
    public async Task<Result<MemberPackageDetailDto>> Handle(
        RenewMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var member = await memberRepository.GetByIdAsync(command.MemberId, cancellationToken);
        if (member is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("Member.NotFound", "Không tìm thấy hội viên."));
        }

        var memberPackage = await memberPackageRepository.GetActiveByMemberIdAsync(member.Id, cancellationToken);
        if (memberPackage is null)
        {
            var packages = await memberPackageRepository.GetPackagesByMemberIdAsync(member.Id, cancellationToken);
            var latest = packages.FirstOrDefault();
            if (latest is null)
            {
                return Result.Failure<MemberPackageDetailDto>(
                    Error.NotFound("MemberPackage.NotFound", "Hội viên chưa có gói tập nào để gia hạn."));
            }

            memberPackage = await memberPackageRepository.GetByIdAsync(latest.Id, cancellationToken);
        }

        if (memberPackage is null)
        {
            return Result.Failure<MemberPackageDetailDto>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy thông tin gói tập."));
        }

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var baseDate = memberPackage.EndDate > today ? memberPackage.EndDate : today;
        var extensionDays = command.ExtensionDays ?? 30;
        var newEndDate = baseDate.AddDays(extensionDays);

        memberPackage.Renew(newEndDate, command.AdditionalSessions, command.Price);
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
