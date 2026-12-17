using GymX.Application.Modules.ConsultationRequests.DTOs.Response;

namespace GymX.Application.Common.Interfaces;

public interface IConsultationEmailNotificationService
{
    Task<bool> SendStatusNotificationAsync(
        ConsultationRequestDto consultation,
        CancellationToken cancellationToken = default);
}
