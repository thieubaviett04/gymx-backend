using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Training;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface ITrainerRepository : IGenericRepository<Trainer>
{
    Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default);
    Task<TrainerOverviewDto?> GetMyOverviewAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<TrainerClientsPageDto?> GetMyClientsPagedAsync(
        Guid userId,
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<TrainerClientDetailDto?> GetMyClientDetailAsync(
        Guid userId,
        Guid memberPackageId,
        CancellationToken cancellationToken = default);
    Task<(Trainer? Trainer, MemberPackage? Contract, bool IsAssigned)> GetContractForCompletionAsync(
        Guid userId,
        Guid memberPackageId,
        CancellationToken cancellationToken = default);
    Task AddTrainingSessionAsync(TrainingSession session, CancellationToken cancellationToken = default);
    Task<Trainer?> ResolveTrainerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default);
    Task<Trainer?> GetByIdTrackingAsync(Guid trainerId, CancellationToken cancellationToken = default);
    Task<Guid?> GetTrainerOwnerUserIdAsync(Guid trainerId, CancellationToken cancellationToken = default);
    Task<TrainerDocumentsPageDto> GetTrainerDocumentsPagedAsync(
        Guid? trainerId,
        string? search,
        string? documentType,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default);
    Task<TrainerDocumentListItemDto?> GetTrainerDocumentDetailAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);
    Task<TrainerDocument?> GetTrackedDocumentByIdAsync(
        Guid documentId,
        CancellationToken cancellationToken = default);
    Task AddTrainerDocumentAsync(
        TrainerDocument document,
        CancellationToken cancellationToken = default);
}
