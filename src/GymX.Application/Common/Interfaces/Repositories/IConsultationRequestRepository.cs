using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface IConsultationRequestRepository : IGenericRepository<ConsultationRequest>
{
    Task<string> GenerateNextCodeAsync(DateTime dateVn, CancellationToken cancellationToken = default);
    Task<bool> HasRecentByPhoneAsync(string phoneNumber, DateTime thresholdUtc, CancellationToken cancellationToken = default);
    Task<string?> GetActivePackageNameAsync(Guid packageId, CancellationToken cancellationToken = default);
    Task<string?> GetActiveTrainerNameAsync(Guid trainerId, CancellationToken cancellationToken = default);
    Task<(Guid? EmployeeId, string? FullName)> ResolveActorEmployeeAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<ConsultationRequestDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default);
    Task<ConsultationPagedResponseDto> GetPagedAsync(
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
}
