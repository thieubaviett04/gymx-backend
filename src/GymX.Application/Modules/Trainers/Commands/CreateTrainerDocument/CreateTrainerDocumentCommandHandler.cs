using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.CreateTrainerDocument;

public class CreateTrainerDocumentCommandHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository,
    INotificationService notificationService,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateTrainerDocumentCommand, Result<TrainerDocumentListItemDto>>
{
    public async Task<Result<TrainerDocumentListItemDto>> Handle(
        CreateTrainerDocumentCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var actorUserId))
        {
            return Result.Failure<TrainerDocumentListItemDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        if (request.IssuedDate.HasValue && request.ExpiryDate.HasValue && request.ExpiryDate.Value < request.IssuedDate.Value)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.InvalidDocumentDates);
        }

        var normalizedType = request.DocumentType.Trim().ToUpperInvariant();
        if (!TrainerDocumentTypes.All.Contains(normalizedType))
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.InvalidDocumentType);
        }

        Trainer? trainer = request.AdminSelectedTrainerId.HasValue
            ? await trainerRepository.GetByIdTrackingAsync(request.AdminSelectedTrainerId.Value, cancellationToken)
            : await trainerRepository.ResolveTrainerByUserIdAsync(actorUserId, cancellationToken);

        if (trainer is null)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.NotFound);
        }

        var document = TrainerDocument.Create(
            trainer.Id,
            normalizedType,
            request.DocumentName.Trim(),
            request.FileUrl.Trim(),
            request.IssuingOrganization.Trim(),
            string.IsNullOrWhiteSpace(request.DocumentNumber) ? null : request.DocumentNumber.Trim(),
            request.IssuedDate,
            request.ExpiryDate);

        if (request.AutoVerify)
        {
            document.Verify(actorUserId);
        }

        await trainerRepository.AddTrainerDocumentAsync(document, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var detail = await trainerRepository.GetTrainerDocumentDetailAsync(document.Id, cancellationToken);
        if (detail is null)
        {
            return Result.Failure<TrainerDocumentListItemDto>(TrainerErrors.DocumentNotFound);
        }

        if (request.AutoVerify)
        {
            var trainerUserId = await trainerRepository.GetTrainerOwnerUserIdAsync(trainer.Id, cancellationToken);
            if (trainerUserId.HasValue && trainerUserId.Value != actorUserId)
            {
                await notificationService.SendNotificationAsync(
                    trainerUserId.Value,
                    "Chứng chỉ huấn luyện viên mới được cập nhật",
                    $"Quản trị viên đã thêm và xác minh chứng chỉ \"{detail.DocumentName}\" vào hồ sơ của bạn.",
                    NotificationType.Document,
                    cancellationToken);
            }
        }
        else
        {
            await notificationService.SendToAdminsAsync(
                "Chứng chỉ huấn luyện viên mới chờ duyệt",
                $"Huấn luyện viên {detail.TrainerName} ({detail.EmployeeCode}) vừa gửi chứng chỉ \"{detail.DocumentName}\" chờ phê duyệt.",
                NotificationType.Document,
                cancellationToken);
        }

        return Result.Success(detail);
    }
}
