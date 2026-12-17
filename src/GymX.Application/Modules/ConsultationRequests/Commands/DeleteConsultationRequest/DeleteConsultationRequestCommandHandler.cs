using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Domain.Common.Models;
using GymX.Domain.Errors;
using MediatR;

namespace GymX.Application.Modules.ConsultationRequests.Commands.DeleteConsultationRequest;

public sealed class DeleteConsultationRequestCommandHandler(
    IConsultationRequestRepository consultationRepository,
    IUnitOfWork unitOfWork)
    : IRequestHandler<DeleteConsultationRequestCommand, Result>
{
    public async Task<Result> Handle(
        DeleteConsultationRequestCommand request,
        CancellationToken cancellationToken)
    {
        var consultation = await consultationRepository.GetByIdAsync(request.Id, cancellationToken);
        if (consultation is null || consultation.IsDeleted)
        {
            return Result.Failure(ConsultationErrors.NotFound);
        }

        if (!consultation.CanDelete())
        {
            return Result.Failure(ConsultationErrors.CannotDeleteNonRejected);
        }

        consultation.MarkDeleted();
        consultationRepository.Update(consultation);
        await unitOfWork.SaveChangesAsync(cancellationToken);

        return Result.Success();
    }
}
