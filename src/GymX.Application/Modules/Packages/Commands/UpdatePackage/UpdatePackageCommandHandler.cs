using GymX.Application.Common.Utilities;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Packages.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Entities.Packages;
using MediatR;

namespace GymX.Application.Modules.Packages.Commands.UpdatePackage;

public class UpdatePackageCommandHandler(
    IPackageRepository packageRepository,
    IPackageCategoryRepository packageCategoryRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<UpdatePackageCommand, Result<PackageDetailDto>>
{
    public async Task<Result<PackageDetailDto>> Handle(UpdatePackageCommand command, CancellationToken cancellationToken)
    {
        var package = await packageRepository.GetByIdAsync(command.PackageId, cancellationToken);
        if (package is null || package.IsDeleted)
        {
            return Result.Failure<PackageDetailDto>(
                Error.NotFound("Package.NotFound", "Không tìm thấy thông tin gói tập."));
        }

        string? categoryCode = null;
        string? categoryName = null;
        var targetCategoryId = command.CategoryId ?? package.CategoryId;

        if (targetCategoryId.HasValue)
        {
            var category = await packageCategoryRepository.GetByIdAsync(targetCategoryId.Value, cancellationToken);
            if (category is null || category.IsDeleted)
            {
                return Result.Failure<PackageDetailDto>(
                    Error.NotFound("PackageCategory.NotFound", "Không tìm thấy loại hình gói tập đã chọn."));
            }

            categoryCode = category.Code;
            categoryName = category.Name;
        }

        var isPtPackage = command.TotalSessions is > 0 || Package.IsPtCategory(categoryCode, categoryName);
        decimal effectivePrice;
        int? effectiveTotalSessions;

        if (isPtPackage)
        {
            var targetSessions = command.TotalSessions ?? package.TotalSessions;
            if (!targetSessions.HasValue || targetSessions.Value <= 0)
            {
                return Result.Failure<PackageDetailDto>(
                    Error.Validation("Package.InvalidTotalSessions", "Gói tập PT phải có số buổi tập lớn hơn 0."));
            }

            effectivePrice = command.Price ?? 0m;
            effectiveTotalSessions = targetSessions.Value;
        }
        else
        {
            effectivePrice = command.Price ?? package.Price;
            effectiveTotalSessions = null;
        }

        package.UpdateInfo(
            command.Name,
            effectivePrice,
            command.DurationMonths,
            command.EffectiveStartDate,
            command.Status,
            command.Description,
            targetCategoryId,
            totalSessions: effectiveTotalSessions);

        packageRepository.Update(package);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await packageRepository.GetPackageDetailByIdAsync(package.Id, cancellationToken);
        await notificationService.NotifyActivityAsync(
            "Cập nhật gói tập",
            $"đã cập nhật gói tập {package.Name} ({package.PackageCode} - {NotificationFormatter.Currency(package.Price)}).",
            GymX.Domain.Constants.NotificationType.System,
            cancellationToken: cancellationToken);

        return Result.Success(detail!);
    }
}
