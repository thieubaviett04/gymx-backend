using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.ReviewTrainerDocument;

public class ReviewTrainerDocumentCommandHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<ReviewTrainerDocumentCommand, Result<TrainerDocumentListItemDto>>
{
    public async Task<Result<TrainerDocumentListItemDto>> Handle(
        ReviewTrainerDocumentCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var reviewerUserId))
        {
            return Result.Failure<TrainerDocumentListItemDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        if (!request.Approve && string.IsNullOrWhiteSpace(request.RejectionReason))
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.RejectionReasonRequired);
        }

        var document = await trainerRepository.GetTrackedDocumentByIdAsync(request.DocumentId, cancellationToken);
        if (document is null)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentNotFound);
        }

        if (!string.Equals(document.VerificationStatus, VerificationStatus.Pending, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentAlreadyReviewed);
        }

        if (request.Approve)
        {
            document.Verify(reviewerUserId);
        }
        else
        {
            document.Reject(reviewerUserId, request.RejectionReason!.Trim());
        }

        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await trainerRepository.GetTrainerDocumentDetailAsync(document.Id, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentNotFound);
        }

        var trainerUserId = await trainerRepository.GetTrainerOwnerUserIdAsync(document.TrainerId, cancellationToken);
        if (trainerUserId.HasValue)
        {
            var title = request.Approve
                ? "Chứng chỉ huấn luyện viên đã được phê duyệt"
                : "Chứng chỉ huấn luyện viên bị từ chối";
            var content = request.Approve
                ? $"Chứng chỉ \"{detail.DocumentName}\" của bạn đã được phê duyệt và hiển thị công khai trên hệ thống."
                : $"Chứng chỉ \"{detail.DocumentName}\" chưa đạt yêu cầu. Lý do: {detail.RejectionReason}";

            await notificationService.SendNotificationAsync(
                trainerUserId.Value,
                title,
                content,
                NotificationType.Document,
                cancellationToken);
        }

        return Result.Success(detail);
    }
}
