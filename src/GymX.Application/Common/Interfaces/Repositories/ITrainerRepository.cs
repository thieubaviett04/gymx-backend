using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Entities.Employees;

namespace GymX.Application.Common.Interfaces.Repositories;

public interface ITrainerRepository : IGenericRepository<Trainer>
{
    Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default);
    Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default);
}
