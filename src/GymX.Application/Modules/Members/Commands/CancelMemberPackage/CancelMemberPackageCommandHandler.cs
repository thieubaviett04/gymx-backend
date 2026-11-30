using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using MediatR;

namespace GymX.Application.Modules.Members.Commands.CancelMemberPackage;

public class CancelMemberPackageCommandHandler(
    IMemberPackageRepository memberPackageRepository,
    ICurrentUserService currentUserService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelMemberPackageCommand, Result<bool>>
{
    public async Task<Result<bool>> Handle(
        CancelMemberPackageCommand command,
        CancellationToken cancellationToken)
    {
        var memberPackage = await memberPackageRepository.GetByIdAndMemberIdAsync(
            command.PackageId, command.MemberId, cancellationToken);

        if (memberPackage is null)
        {
            return Result.Failure<bool>(
                Error.NotFound("MemberPackage.NotFound", "Không tìm thấy thông tin gói tập của hội viên"));
        }

        var userName = currentUserService.UserId?.ToString();
        memberPackage.Cancel(command.Reason ?? "Hủy hợp đồng từ quản trị viên", userName);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success(true);
    }
}
