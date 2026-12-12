using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Training;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.Trainers.Commands.CompletePtSession;

public class CompletePtSessionCommandHandler(
    ICurrentUserService currentUserService,
    ITrainerRepository trainerRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CompletePtSessionCommand, Result<CompletePtSessionResultDto>>
{
    public async Task<Result<CompletePtSessionResultDto>> Handle(
        CompletePtSessionCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrEmpty(currentUserService.UserId) || !Guid.TryParse(currentUserService.UserId, out var userId))
        {
            return Result.Failure<CompletePtSessionResultDto>(
                Error.Unauthorized("Auth.Unauthorized", "Vui lòng đăng nhập để thực hiện thao tác này."));
        }

        var (trainer, contract, isAssigned) = await trainerRepository.GetContractForCompletionAsync(
            userId,
            request.MemberPackageId,
            cancellationToken);

        if (trainer is null)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.NotFound);
        }

        if (contract is null)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.ContractNotFound);
        }

        if (!isAssigned)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.ContractNotAssignedToTrainer);
        }

        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var sessionDate = request.SessionDate ?? todayVn;

        if (sessionDate > todayVn)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.InvalidSessionDate);
        }

        if (!string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase))
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.ContractNotActive);
        }

        if (sessionDate < contract.StartDate)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.ContractNotStartedYet);
        }

        if (sessionDate > contract.EndDate)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.ContractExpired);
        }

        var remainingBefore = contract.GetRemainingPtSessions();
        if (remainingBefore <= 0)
        {
            return Result.Failure<CompletePtSessionResultDto>(TrainerErrors.NoRemainingSessions);
        }

        var priceAtBooking = contract.TotalSessions is > 0 && contract.PriceAtPurchase > 0
            ? Math.Round(contract.PriceAtPurchase / contract.TotalSessions.Value, 0, MidpointRounding.AwayFromZero)
            : trainer.PricePerSession;

        var trainingSession = TrainingSession.CreateCompletedPtSession(
            contract.MemberId,
            trainer.Id,
            contract.Id,
            trainer.Id,
            sessionDate,
            priceAtBooking,
            request.Notes);

        contract.CompletePtSession();

        await trainerRepository.AddTrainingSessionAsync(trainingSession, cancellationToken);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        var remainingAfter = contract.GetRemainingPtSessions();
        var usedSessions = contract.UsedSessions ?? 0;
        var totalSessions = contract.TotalSessions ?? (usedSessions + remainingAfter);

        return Result.Success(new CompletePtSessionResultDto(
            trainingSession.Id,
            contract.Id,
            sessionDate,
            totalSessions,
            usedSessions,
            remainingAfter));
    }
}
