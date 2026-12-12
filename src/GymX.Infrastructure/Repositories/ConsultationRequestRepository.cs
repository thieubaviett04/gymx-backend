using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class ConsultationRequestRepository(ApplicationDbContext context)
    : GenericRepository<ConsultationRequest>(context), IConsultationRequestRepository
{
    public async Task<string> GenerateNextCodeAsync(DateTime dateVn, CancellationToken cancellationToken = default)
    {
        var codePrefix = $"TV-{dateVn:yyyyMMdd}-";

        var latestCode = await DbSet.AsNoTracking()
            .Where(request => request.RequestCode.StartsWith(codePrefix))
            .OrderByDescending(request => request.RequestCode)
            .Select(request => request.RequestCode)
            .FirstOrDefaultAsync(cancellationToken);

        var maxSequence = 0;
        if (!string.IsNullOrEmpty(latestCode))
        {
            var codeParts = latestCode.Split('-');
            if (codeParts.Length == 3 && int.TryParse(codeParts[2], out var parsedSequence))
            {
                maxSequence = parsedSequence;
            }
        }

        return $"{codePrefix}{(maxSequence + 1):D4}";
    }

    public Task<bool> HasRecentByPhoneAsync(string phoneNumber, DateTime thresholdUtc, CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking()
            .AnyAsync(
                request => !request.IsDeleted &&
                           request.PhoneNumber == phoneNumber &&
                           request.CreatedDate >= thresholdUtc,
                cancellationToken);
    }

    public Task<string?> GetActivePackageNameAsync(Guid packageId, CancellationToken cancellationToken = default)
    {
        return Context.Packages.AsNoTracking()
            .Where(packageItem => packageItem.Id == packageId && !packageItem.IsDeleted)
            .Select(packageItem => packageItem.Name)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<string?> GetActiveTrainerNameAsync(Guid trainerId, CancellationToken cancellationToken = default)
    {
        return await (
            from trainer in Context.Trainers.AsNoTracking()
            join employee in Context.Employees.AsNoTracking() on trainer.EmployeeId equals employee.Id
            join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
            where trainer.Id == trainerId && !employee.IsDeleted
            select user.FullName
        ).FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<(Guid? EmployeeId, string? FullName)> ResolveActorEmployeeAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var actor = await (
            from user in Context.Users.AsNoTracking()
            join employee in Context.Employees.AsNoTracking().Where(emp => !emp.IsDeleted)
                on user.Id equals employee.UserId into employeeGroup
            from employee in employeeGroup.DefaultIfEmpty()
            where user.Id == userId
            select new
            {
                EmployeeId = employee != null ? (Guid?)employee.Id : null,
                user.FullName
            }
        ).FirstOrDefaultAsync(cancellationToken);

        return actor is null ? (null, null) : (actor.EmployeeId, actor.FullName);
    }

    public Task<ConsultationRequestDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        return DbSet.AsNoTracking()
            .Where(request => request.Id == id && !request.IsDeleted)
            .Select(request => new ConsultationRequestDto
            {
                Id = request.Id,
                RequestCode = request.RequestCode,
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Email = request.Email,
                InterestedPackageId = request.InterestedPackageId,
                InterestedPackageName = request.InterestedPackageName,
                InterestedTrainerId = request.InterestedTrainerId,
                InterestedTrainerName = request.InterestedTrainerName,
                PreferredTimeSlot = request.PreferredTimeSlot,
                Note = request.Note,
                Status = request.Status,
                HandledByEmployeeId = request.HandledByEmployeeId,
                HandledByName = request.HandledByName,
                HandledAt = request.HandledAt,
                StaffNote = request.StaffNote,
                CreatedDate = request.CreatedDate
            })
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<ConsultationPagedResponseDto> GetPagedAsync(
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var baseQuery = DbSet.AsNoTracking().Where(request => !request.IsDeleted);

        var newCount = await baseQuery.CountAsync(request => request.Status == ConsultationStatus.New, cancellationToken);
        var contactedCount = await baseQuery.CountAsync(request => request.Status == ConsultationStatus.Contacted, cancellationToken);
        var convertedCount = await baseQuery.CountAsync(request => request.Status == ConsultationStatus.Converted, cancellationToken);

        var filteredQuery = baseQuery;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            filteredQuery = filteredQuery.Where(request =>
                EF.Functions.ILike(request.RequestCode, $"%{keyword}%") ||
                EF.Functions.ILike(request.FullName, $"%{keyword}%") ||
                EF.Functions.ILike(request.PhoneNumber, $"%{keyword}%") ||
                (request.Email != null && EF.Functions.ILike(request.Email, $"%{keyword}%")) ||
                (request.InterestedPackageName != null && EF.Functions.ILike(request.InterestedPackageName, $"%{keyword}%")) ||
                (request.InterestedTrainerName != null && EF.Functions.ILike(request.InterestedTrainerName, $"%{keyword}%")));
        }

        if (!string.IsNullOrWhiteSpace(status) && !status.Trim().Equals("ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            filteredQuery = filteredQuery.Where(request => request.Status == normalizedStatus);
        }

        var orderedQuery = filteredQuery
            .OrderBy(request => request.Status == ConsultationStatus.New ? 0 : 1)
            .ThenByDescending(request => request.CreatedDate);

        var totalCount = await orderedQuery.LongCountAsync(cancellationToken);
        var safePageIndex = Math.Max(1, pageIndex);
        var safePageSize = Math.Clamp(pageSize, 1, 100);
        var totalPages = totalCount == 0 ? 0 : (int)Math.Ceiling(totalCount / (double)safePageSize);

        var items = await orderedQuery
            .Skip((safePageIndex - 1) * safePageSize)
            .Take(safePageSize)
            .Select(request => new ConsultationRequestDto
            {
                Id = request.Id,
                RequestCode = request.RequestCode,
                FullName = request.FullName,
                PhoneNumber = request.PhoneNumber,
                Email = request.Email,
                InterestedPackageId = request.InterestedPackageId,
                InterestedPackageName = request.InterestedPackageName,
                InterestedTrainerId = request.InterestedTrainerId,
                InterestedTrainerName = request.InterestedTrainerName,
                PreferredTimeSlot = request.PreferredTimeSlot,
                Note = request.Note,
                Status = request.Status,
                HandledByEmployeeId = request.HandledByEmployeeId,
                HandledByName = request.HandledByName,
                HandledAt = request.HandledAt,
                StaffNote = request.StaffNote,
                CreatedDate = request.CreatedDate
            })
            .ToListAsync(cancellationToken);

        return new ConsultationPagedResponseDto
        {
            Items = items,
            PageIndex = safePageIndex,
            PageSize = safePageSize,
            TotalCount = totalCount,
            TotalPages = totalPages,
            HasPreviousPage = safePageIndex > 1,
            HasNextPage = safePageIndex < totalPages,
            NewCount = newCount,
            ContactedCount = contactedCount,
            ConvertedCount = convertedCount
        };
    }
}
