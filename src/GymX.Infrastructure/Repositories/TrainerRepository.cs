using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Employees;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class TrainerRepository(ApplicationDbContext context) : GenericRepository<Trainer>(context), ITrainerRepository
{
    public Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(t => t.EmployeeId == employeeId, cancellationToken);

    public async Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default)
    {
        var query = from tr in Context.Trainers.AsNoTracking()
                    join e in Context.Employees.AsNoTracking() on tr.EmployeeId equals e.Id
                    join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                    join s in Context.Specializations.AsNoTracking() on tr.SpecializationId equals s.Id into specs
                    from spec in specs.DefaultIfEmpty()
                    where !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active
                    select new TrainerListItemDto
                    {
                        Id = tr.Id,
                        EmployeeId = tr.EmployeeId,
                        FullName = u.FullName,
                        PhoneNumber = u.PhoneNumber,
                        Email = u.Email,
                        AvatarUrl = u.AvatarUrl,
                        SpecializationName = spec != null ? spec.Name : "Thể hình & Sức mạnh",
                        ExperienceYears = tr.ExperienceYears,
                        RatingAvg = tr.RatingAvg,
                        RatingCount = tr.RatingCount,
                        PricePerSession = tr.PricePerSession,
                        Description = tr.Description
                    };

        var list = await query.ToListAsync(cancellationToken);

        var trainerEmpIds = list.Select(l => l.EmployeeId).ToHashSet();
        var missingTrainerEmployees = await Context.Employees
            .Where(e => !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active && e.Position == RoleCode.Trainer && !trainerEmpIds.Contains(e.Id))
            .ToListAsync(cancellationToken);

        if (missingTrainerEmployees.Count != 0)
        {
            var defaultSpec = await Context.Specializations.FirstOrDefaultAsync(cancellationToken);
            var specId = defaultSpec?.Id ?? Guid.NewGuid();
            if (defaultSpec is null)
            {
                defaultSpec = Specialization.Create("Fitness & Bodybuilding", "Thể hình & Giảm mỡ chuyên sâu");
                await Context.Specializations.AddAsync(defaultSpec, cancellationToken);
                await Context.SaveChangesAsync(cancellationToken);
                specId = defaultSpec.Id;
            }

            foreach (var emp in missingTrainerEmployees)
            {
                var newTrainer = Trainer.Create(emp.Id, specId, 3, 0m, "Huấn luyện viên cá nhân.");
                await Context.Trainers.AddAsync(newTrainer, cancellationToken);
            }
            await Context.SaveChangesAsync(cancellationToken);

            list = await (from tr in Context.Trainers.AsNoTracking()
                          join e in Context.Employees.AsNoTracking() on tr.EmployeeId equals e.Id
                          join u in Context.Users.AsNoTracking() on e.UserId equals u.Id
                          join s in Context.Specializations.AsNoTracking() on tr.SpecializationId equals s.Id into specs
                          from spec in specs.DefaultIfEmpty()
                          where !e.IsDeleted && e.EmploymentStatus == EmployeeStatus.Active
                          select new TrainerListItemDto
                          {
                              Id = tr.Id,
                              EmployeeId = tr.EmployeeId,
                              FullName = u.FullName,
                              PhoneNumber = u.PhoneNumber,
                              Email = u.Email,
                              AvatarUrl = u.AvatarUrl,
                              SpecializationName = spec != null ? spec.Name : "Thể hình & Sức mạnh",
                              ExperienceYears = tr.ExperienceYears,
                              RatingAvg = tr.RatingAvg,
                              RatingCount = tr.RatingCount,
                              PricePerSession = tr.PricePerSession,
                              Description = tr.Description
                          }).ToListAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            list = list.Where(t => t.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                                || (t.PhoneNumber != null && t.PhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                                || t.SpecializationName.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        return list.OrderBy(t => t.FullName).ToList();
    }
}
