using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Identity;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Training;
using GymX.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace GymX.Infrastructure.Repositories;

public class TrainerRepository(ApplicationDbContext context) : GenericRepository<Trainer>(context), ITrainerRepository
{
    public Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(trainer => trainer.EmployeeId == employeeId, cancellationToken);

    public async Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default)
    {
        var list = await QueryActiveTrainersAsync(cancellationToken);

        var trainerEmpIds = list.Select(item => item.EmployeeId).ToHashSet();
        var missingTrainerEmployees = await Context.Employees
            .Where(employee => !employee.IsDeleted
                && employee.EmploymentStatus == EmployeeStatus.Active
                && employee.Position == RoleCode.Trainer
                && !trainerEmpIds.Contains(employee.Id))
            .ToListAsync(cancellationToken);

        if (missingTrainerEmployees.Count != 0)
        {
            var specId = await EnsureDefaultSpecializationIdAsync(cancellationToken);

            foreach (var employee in missingTrainerEmployees)
            {
                var newTrainer = Trainer.Create(employee.Id, specId, 3, 0m, "Huấn luyện viên cá nhân.");
                await Context.Trainers.AddAsync(newTrainer, cancellationToken);
            }
            await Context.SaveChangesAsync(cancellationToken);

            list = await QueryActiveTrainersAsync(cancellationToken);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            list = list.Where(item => item.FullName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                                || (item.PhoneNumber != null && item.PhoneNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase))
                                || item.SpecializationName.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();
        }

        if (list.Count > 0)
        {
            var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
            var activeTrainerIds = list.Select(item => item.Id).ToList();

            var verifiedDocs = await Context.TrainerDocuments
                .AsNoTracking()
                .Where(document => !document.IsDeleted
                    && activeTrainerIds.Contains(document.TrainerId)
                    && document.VerificationStatus == VerificationStatus.Verified
                    && (document.ExpiryDate == null || document.ExpiryDate >= todayVn))
                .OrderByDescending(document => document.IssuedDate)
                .ThenByDescending(document => document.CreatedDate)
                .Select(document => new
                {
                    document.TrainerId,
                    Dto = new TrainerPublicDocumentDto
                    {
                        Id = document.Id,
                        DocumentType = document.DocumentType,
                        DocumentTypeLabel = TrainerDocumentTypes.GetDisplayLabel(document.DocumentType),
                        DocumentName = document.DocumentName,
                        IssuingOrganization = document.IssuingOrganization,
                        DocumentNumber = document.DocumentNumber,
                        IssuedDate = document.IssuedDate,
                        ExpiryDate = document.ExpiryDate,
                        FileUrl = document.FileUrl
                    }
                })
                .ToListAsync(cancellationToken);

            var docsByTrainer = verifiedDocs
                .GroupBy(item => item.TrainerId)
                .ToDictionary(group => group.Key, group => group.Select(entry => entry.Dto).ToList());

            foreach (var trainerItem in list)
            {
                if (docsByTrainer.TryGetValue(trainerItem.Id, out var docs))
                {
                    trainerItem.VerifiedDocuments = docs;
                }
            }
        }

        return list.OrderBy(item => item.FullName).ToList();
    }

    public async Task<TrainerOverviewDto?> GetMyOverviewAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var contextInfo = await ResolveTrainerContextAsync(userId, cancellationToken);
        if (contextInfo is null)
        {
            return null;
        }

        var (trainer, employee) = contextInfo.Value;
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var assignedContracts = await QueryAssignedContractsAsync(trainer.Id, todayVn, cancellationToken);

        var activeContracts = assignedContracts
            .Where(contract => string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase))
            .ToList();

        var lowSessionsCount = activeContracts.Count(contract =>
            contract.RemainingSessions is > 0 and <= 3 || (contract.DaysRemaining is > 0 and <= 7));

        var completedThisMonth = await CountCompletedSessionsInMonthAsync(trainer.Id, todayVn, cancellationToken);

        var currentKpiTarget = await Context.EmployeeKpis
            .AsNoTracking()
            .Where(kpi => kpi.EmployeeId == employee.Id
                && kpi.Month == todayVn.Month
                && kpi.Year == todayVn.Year)
            .OrderByDescending(kpi => kpi.AssignedAt)
            .Select(kpi => kpi.TargetPtSessions)
            .FirstOrDefaultAsync(cancellationToken);

        var priorityClients = activeContracts
            .OrderByDescending(contract => contract.RemainingSessions is > 0 and <= 3)
            .ThenBy(contract => contract.RemainingSessions)
            .ThenBy(contract => contract.EndDate)
            .Take(6)
            .ToList();

        return new TrainerOverviewDto(
            activeContracts.Count,
            assignedContracts.Count,
            lowSessionsCount,
            completedThisMonth,
            currentKpiTarget,
            priorityClients);
    }

    public async Task<TrainerClientsPageDto?> GetMyClientsPagedAsync(
        Guid userId,
        string? search,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var contextInfo = await ResolveTrainerContextAsync(userId, cancellationToken);
        if (contextInfo is null)
        {
            return null;
        }

        var (trainer, _) = contextInfo.Value;
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var allContracts = await QueryAssignedContractsAsync(trainer.Id, todayVn, cancellationToken);

        var activeCount = allContracts.Count(contract =>
            string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase));
        var lowSessionsCount = allContracts.Count(contract =>
            string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase) &&
            (contract.RemainingSessions is > 0 and <= 3 || (contract.DaysRemaining is > 0 and <= 7)));
        var completedThisMonth = await CountCompletedSessionsInMonthAsync(trainer.Id, todayVn, cancellationToken);

        IEnumerable<TrainerClientSummaryDto> filtered = allContracts;

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim();
            filtered = filtered.Where(contract =>
                contract.MemberName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || contract.MemberCode.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || contract.ContractNumber.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || contract.PackageName.Contains(keyword, StringComparison.OrdinalIgnoreCase)
                || (!string.IsNullOrWhiteSpace(contract.MemberPhone) &&
                    contract.MemberPhone.Contains(keyword, StringComparison.OrdinalIgnoreCase)));
        }

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            filtered = normalizedStatus == "LOW_SESSIONS"
                ? filtered.Where(contract =>
                    string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase)
                    && (contract.RemainingSessions is > 0 and <= 3 || (contract.DaysRemaining is > 0 and <= 7)))
                : filtered.Where(contract =>
                    string.Equals(contract.Status, normalizedStatus, StringComparison.OrdinalIgnoreCase));
        }

        var ordered = filtered
            .OrderByDescending(contract => string.Equals(contract.Status, MemberPackageStatus.Active, StringComparison.OrdinalIgnoreCase))
            .ThenByDescending(contract => contract.RemainingSessions > 0)
            .ThenBy(contract => contract.EndDate)
            .ThenBy(contract => contract.MemberName)
            .ToList();

        var normalizedPageIndex = Math.Max(1, pageIndex);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);
        var pagedItems = ordered
            .Skip((normalizedPageIndex - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToList();

        var paged = new PagedResult<TrainerClientSummaryDto>(
            pagedItems,
            ordered.Count,
            normalizedPageIndex,
            normalizedPageSize);

        return new TrainerClientsPageDto(paged, activeCount, lowSessionsCount, completedThisMonth);
    }

    public async Task<TrainerClientDetailDto?> GetMyClientDetailAsync(
        Guid userId,
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var contextInfo = await ResolveTrainerContextAsync(userId, cancellationToken);
        if (contextInfo is null)
        {
            return null;
        }

        var (trainer, _) = contextInfo.Value;
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var row = await (from memberPkg in Context.MemberPackages.AsNoTracking()
                         where memberPkg.Id == memberPackageId
                         join member in Context.Members.AsNoTracking() on memberPkg.MemberId equals member.Id
                         join memberUser in Context.Users.AsNoTracking() on member.UserId equals memberUser.Id
                         join package in Context.Packages.AsNoTracking() on memberPkg.PackageId equals package.Id
                         join primaryTrainer in Context.Trainers.AsNoTracking() on memberPkg.TrainerId equals primaryTrainer.Id into primaryTrainers
                         from primaryTrainerItem in primaryTrainers.DefaultIfEmpty()
                         join primaryEmp in Context.Employees.AsNoTracking() on primaryTrainerItem.EmployeeId equals primaryEmp.Id into primaryEmps
                         from primaryEmpItem in primaryEmps.DefaultIfEmpty()
                         join primaryUser in Context.Users.AsNoTracking() on primaryEmpItem.UserId equals primaryUser.Id into primaryUsers
                         from primaryUserItem in primaryUsers.DefaultIfEmpty()
                         select new
                         {
                             MemberPackage = memberPkg,
                             Member = member,
                             MemberUser = memberUser,
                             Package = package,
                             PrimaryTrainerName = primaryUserItem != null ? primaryUserItem.FullName : null,
                             IsAssistant = Context.MemberPackageTrainers.Any(assistant =>
                                 assistant.MemberPackageId == memberPkg.Id && assistant.TrainerId == trainer.Id)
                         })
            .FirstOrDefaultAsync(cancellationToken);

        if (row is null || (row.MemberPackage.TrainerId != trainer.Id && !row.IsAssistant))
        {
            return null;
        }

        var summary = MapClientSummary(
            row.MemberPackage,
            row.Member,
            row.MemberUser,
            row.Package,
            row.MemberPackage.TrainerId == trainer.Id,
            todayVn);

        var sessionsRaw = await (from session in Context.TrainingSessions.AsNoTracking()
                                 where session.MemberPackageId == memberPackageId
                                     && session.Status == TrainingSessionStatus.Completed
                                 join sessionTrainer in Context.Trainers.AsNoTracking() on session.TrainerId equals sessionTrainer.Id into sessionTrainers
                                 from sessionTrainerItem in sessionTrainers.DefaultIfEmpty()
                                 join sessionEmp in Context.Employees.AsNoTracking() on sessionTrainerItem.EmployeeId equals sessionEmp.Id into sessionEmps
                                 from sessionEmpItem in sessionEmps.DefaultIfEmpty()
                                 join sessionUser in Context.Users.AsNoTracking() on sessionEmpItem.UserId equals sessionUser.Id into sessionUsers
                                 from sessionUserItem in sessionUsers.DefaultIfEmpty()
                                 orderby session.StartAt descending, session.CompletedAt descending
                                 select new
                                 {
                                     session.Id,
                                     session.StartAt,
                                     session.CompletedAt,
                                     session.Notes,
                                     session.Status,
                                     TrainerName = sessionUserItem != null ? sessionUserItem.FullName : null
                                 })
            .ToListAsync(cancellationToken);

        var sessionHistory = sessionsRaw.Select(session => new TrainerSessionHistoryItemDto(
            session.Id,
            DateOnly.FromDateTime(session.StartAt.AddHours(7)),
            session.CompletedAt ?? session.StartAt,
            session.TrainerName ?? row.PrimaryTrainerName ?? "Huấn luyện viên",
            session.Notes,
            session.Status)).ToList();

        return new TrainerClientDetailDto(
            summary,
            row.MemberUser.DateOfBirth,
            row.MemberUser.Gender,
            row.MemberUser.Email,
            row.Member.HealthNote,
            row.MemberPackage.BranchName,
            row.PrimaryTrainerName,
            sessionHistory);
    }

    public async Task<(Trainer? Trainer, MemberPackage? Contract, bool IsAssigned)> GetContractForCompletionAsync(
        Guid userId,
        Guid memberPackageId,
        CancellationToken cancellationToken = default)
    {
        var contextInfo = await ResolveTrainerContextAsync(userId, cancellationToken);
        if (contextInfo is null)
        {
            return (null, null, false);
        }

        var (trainer, _) = contextInfo.Value;
        var contract = await Context.MemberPackages
            .FirstOrDefaultAsync(memberPkg => memberPkg.Id == memberPackageId, cancellationToken);

        if (contract is null)
        {
            return (trainer, null, false);
        }

        var isAssigned = contract.TrainerId == trainer.Id
            || await Context.MemberPackageTrainers.AnyAsync(
                assistant => assistant.MemberPackageId == contract.Id && assistant.TrainerId == trainer.Id,
                cancellationToken);

        return (trainer, contract, isAssigned);
    }

    public Task AddTrainingSessionAsync(TrainingSession session, CancellationToken cancellationToken = default)
        => Context.TrainingSessions.AddAsync(session, cancellationToken).AsTask();

    public async Task<Trainer?> ResolveTrainerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
    {
        var contextInfo = await ResolveTrainerContextAsync(userId, cancellationToken);
        return contextInfo?.Trainer;
    }

    public Task<Trainer?> GetByIdTrackingAsync(Guid trainerId, CancellationToken cancellationToken = default)
        => DbSet.FirstOrDefaultAsync(trainer => trainer.Id == trainerId, cancellationToken);

    public async Task<Guid?> GetTrainerOwnerUserIdAsync(Guid trainerId, CancellationToken cancellationToken = default)
    {
        return await (from trainer in Context.Trainers.AsNoTracking()
                      join employee in Context.Employees.AsNoTracking() on trainer.EmployeeId equals employee.Id
                      where trainer.Id == trainerId && !employee.IsDeleted
                      select (Guid?)employee.UserId)
            .FirstOrDefaultAsync(cancellationToken);
    }

    public async Task<TrainerDocumentsPageDto> GetTrainerDocumentsPagedAsync(
        Guid? trainerId,
        string? search,
        string? documentType,
        string? status,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var query = from document in Context.TrainerDocuments.AsNoTracking()
                    join trainer in Context.Trainers.AsNoTracking() on document.TrainerId equals trainer.Id
                    join employee in Context.Employees.AsNoTracking() on trainer.EmployeeId equals employee.Id
                    join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
                    join reviewer in Context.Users.AsNoTracking() on document.VerifiedBy equals reviewer.Id into reviewers
                    from reviewerUser in reviewers.DefaultIfEmpty()
                    where !document.IsDeleted && !employee.IsDeleted
                    select new
                    {
                        Document = document,
                        TrainerName = user.FullName,
                        EmployeeCode = employee.EmployeeCode,
                        TrainerAvatarUrl = user.AvatarUrl,
                        VerifiedByName = reviewerUser != null ? reviewerUser.FullName : null
                    };

        if (trainerId.HasValue)
        {
            query = query.Where(item => item.Document.TrainerId == trainerId.Value);
        }

        var statusCounts = await query
            .GroupBy(item => item.Document.VerificationStatus)
            .Select(group => new { Status = group.Key, Count = group.Count() })
            .ToListAsync(cancellationToken);

        var pendingCount = statusCounts.FirstOrDefault(entry => entry.Status == VerificationStatus.Pending)?.Count ?? 0;
        var verifiedCount = statusCounts.FirstOrDefault(entry => entry.Status == VerificationStatus.Verified)?.Count ?? 0;
        var rejectedCount = statusCounts.FirstOrDefault(entry => entry.Status == VerificationStatus.Rejected)?.Count ?? 0;

        if (!string.IsNullOrWhiteSpace(documentType) && !string.Equals(documentType.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedType = documentType.Trim().ToUpperInvariant();
            query = query.Where(item => item.Document.DocumentType == normalizedType);
        }

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status.Trim(), "ALL", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.Trim().ToUpperInvariant();
            query = query.Where(item => item.Document.VerificationStatus == normalizedStatus);
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var keyword = search.Trim().ToLower();
            query = query.Where(item =>
                item.Document.DocumentName.ToLower().Contains(keyword)
                || (item.Document.IssuingOrganization != null && item.Document.IssuingOrganization.ToLower().Contains(keyword))
                || (item.Document.DocumentNumber != null && item.Document.DocumentNumber.ToLower().Contains(keyword))
                || item.TrainerName.ToLower().Contains(keyword)
                || item.EmployeeCode.ToLower().Contains(keyword));
        }

        var totalCount = await query.CountAsync(cancellationToken);
        var normalizedPageIndex = Math.Max(1, pageIndex);
        var normalizedPageSize = Math.Clamp(pageSize, 1, 100);

        var rows = await query
            .OrderByDescending(item => item.Document.VerificationStatus == VerificationStatus.Pending)
            .ThenByDescending(item => item.Document.CreatedDate)
            .Skip((normalizedPageIndex - 1) * normalizedPageSize)
            .Take(normalizedPageSize)
            .ToListAsync(cancellationToken);

        var items = rows.Select(row => MapDocumentDto(
            row.Document,
            row.TrainerName,
            row.EmployeeCode,
            row.TrainerAvatarUrl,
            row.VerifiedByName)).ToList();

        var paged = new PagedResult<TrainerDocumentListItemDto>(items, totalCount, normalizedPageIndex, normalizedPageSize);
        return new TrainerDocumentsPageDto(paged, pendingCount, verifiedCount, rejectedCount);
    }

    public async Task<TrainerDocumentListItemDto?> GetTrainerDocumentDetailAsync(
        Guid documentId,
        CancellationToken cancellationToken = default)
    {
        var row = await (from document in Context.TrainerDocuments.AsNoTracking()
                         join trainer in Context.Trainers.AsNoTracking() on document.TrainerId equals trainer.Id
                         join employee in Context.Employees.AsNoTracking() on trainer.EmployeeId equals employee.Id
                         join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
                         join reviewer in Context.Users.AsNoTracking() on document.VerifiedBy equals reviewer.Id into reviewers
                         from reviewerUser in reviewers.DefaultIfEmpty()
                         where document.Id == documentId && !document.IsDeleted && !employee.IsDeleted
                         select new
                         {
                             Document = document,
                             TrainerName = user.FullName,
                             EmployeeCode = employee.EmployeeCode,
                             TrainerAvatarUrl = user.AvatarUrl,
                             VerifiedByName = reviewerUser != null ? reviewerUser.FullName : null
                         })
            .FirstOrDefaultAsync(cancellationToken);

        return row is null
            ? null
            : MapDocumentDto(
                row.Document,
                row.TrainerName,
                row.EmployeeCode,
                row.TrainerAvatarUrl,
                row.VerifiedByName);
    }

    public Task<TrainerDocument?> GetTrackedDocumentByIdAsync(Guid documentId, CancellationToken cancellationToken = default)
        => Context.TrainerDocuments.FirstOrDefaultAsync(document => document.Id == documentId && !document.IsDeleted, cancellationToken);

    public Task AddTrainerDocumentAsync(TrainerDocument document, CancellationToken cancellationToken = default)
        => Context.TrainerDocuments.AddAsync(document, cancellationToken).AsTask();

    private static TrainerDocumentListItemDto MapDocumentDto(
        TrainerDocument document,
        string trainerName,
        string employeeCode,
        string? trainerAvatarUrl,
        string? verifiedByName)
    {
        return new TrainerDocumentListItemDto(
            document.Id,
            document.TrainerId,
            trainerName,
            employeeCode,
            trainerAvatarUrl,
            document.DocumentType,
            TrainerDocumentTypes.GetDisplayLabel(document.DocumentType),
            document.DocumentName,
            document.IssuingOrganization,
            document.DocumentNumber,
            document.IssuedDate,
            document.ExpiryDate,
            document.FileUrl,
            document.VerificationStatus,
            document.VerifiedBy,
            verifiedByName,
            document.VerifiedAt,
            document.RejectionReason,
            document.CreatedDate);
    }

    private async Task<List<TrainerListItemDto>> QueryActiveTrainersAsync(CancellationToken cancellationToken)
    {
        return await (from trainer in Context.Trainers.AsNoTracking()
                      join employee in Context.Employees.AsNoTracking() on trainer.EmployeeId equals employee.Id
                      join user in Context.Users.AsNoTracking() on employee.UserId equals user.Id
                      join spec in Context.Specializations.AsNoTracking() on trainer.SpecializationId equals spec.Id into specs
                      from specialization in specs.DefaultIfEmpty()
                      where !employee.IsDeleted && employee.EmploymentStatus == EmployeeStatus.Active
                      select new TrainerListItemDto
                      {
                          Id = trainer.Id,
                          EmployeeId = trainer.EmployeeId,
                          FullName = user.FullName,
                          PhoneNumber = user.PhoneNumber,
                          Email = user.Email,
                          AvatarUrl = user.AvatarUrl,
                          SpecializationName = specialization != null ? specialization.Name : "Thể hình & Sức mạnh",
                          ExperienceYears = trainer.ExperienceYears,
                          RatingAvg = trainer.RatingAvg,
                          RatingCount = trainer.RatingCount,
                          PricePerSession = trainer.PricePerSession,
                          Description = trainer.Description
                      })
            .ToListAsync(cancellationToken);
    }

    private async Task<(Trainer Trainer, Employee Employee)?> ResolveTrainerContextAsync(
        Guid userId,
        CancellationToken cancellationToken)
    {
        var employee = await Context.Employees
            .AsNoTracking()
            .FirstOrDefaultAsync(emp => !emp.IsDeleted && emp.UserId == userId, cancellationToken);

        if (employee is null)
        {
            return null;
        }

        var trainer = await DbSet.FirstOrDefaultAsync(item => item.EmployeeId == employee.Id, cancellationToken);
        if (trainer is null && string.Equals(employee.Position, RoleCode.Trainer, StringComparison.OrdinalIgnoreCase))
        {
            var specId = await EnsureDefaultSpecializationIdAsync(cancellationToken);
            trainer = Trainer.Create(employee.Id, specId, 1, 0m, "Huấn luyện viên cá nhân.");
            await DbSet.AddAsync(trainer, cancellationToken);
            await Context.SaveChangesAsync(cancellationToken);
        }

        return trainer is null ? null : (trainer, employee);
    }

    private async Task<Guid> EnsureDefaultSpecializationIdAsync(CancellationToken cancellationToken)
    {
        var defaultSpec = await Context.Specializations.FirstOrDefaultAsync(cancellationToken);
        if (defaultSpec is not null)
        {
            return defaultSpec.Id;
        }

        defaultSpec = Specialization.Create("Fitness & Bodybuilding", "Thể hình & Giảm mỡ chuyên sâu");
        await Context.Specializations.AddAsync(defaultSpec, cancellationToken);
        await Context.SaveChangesAsync(cancellationToken);
        return defaultSpec.Id;
    }

    private async Task<List<TrainerClientSummaryDto>> QueryAssignedContractsAsync(
        Guid trainerId,
        DateOnly todayVn,
        CancellationToken cancellationToken)
    {
        var assistantPackageIds = await Context.MemberPackageTrainers
            .AsNoTracking()
            .Where(assistant => assistant.TrainerId == trainerId)
            .Select(assistant => assistant.MemberPackageId)
            .Distinct()
            .ToListAsync(cancellationToken);

        var rawRows = await (from memberPkg in Context.MemberPackages.AsNoTracking()
                             where memberPkg.TrainerId == trainerId || assistantPackageIds.Contains(memberPkg.Id)
                             join member in Context.Members.AsNoTracking() on memberPkg.MemberId equals member.Id
                             join memberUser in Context.Users.AsNoTracking() on member.UserId equals memberUser.Id
                             join package in Context.Packages.AsNoTracking() on memberPkg.PackageId equals package.Id
                             where !member.IsDeleted && !memberUser.IsDeleted
                             select new
                             {
                                 MemberPackage = memberPkg,
                                 Member = member,
                                 MemberUser = memberUser,
                                 Package = package
                             })
            .ToListAsync(cancellationToken);

        return rawRows.Select(row => MapClientSummary(
            row.MemberPackage,
            row.Member,
            row.MemberUser,
            row.Package,
            row.MemberPackage.TrainerId == trainerId,
            todayVn)).ToList();
    }

    private Task<int> CountCompletedSessionsInMonthAsync(
        Guid trainerId,
        DateOnly todayVn,
        CancellationToken cancellationToken)
    {
        var periodStartUtc = new DateTime(todayVn.Year, todayVn.Month, 1, 0, 0, 0, DateTimeKind.Utc);
        var periodEndUtc = periodStartUtc.AddMonths(1).AddTicks(-1);

        return Context.TrainingSessions
            .AsNoTracking()
            .CountAsync(
                session => session.TrainerId == trainerId
                    && session.StartAt >= periodStartUtc
                    && session.StartAt <= periodEndUtc
                    && session.Status == TrainingSessionStatus.Completed,
                cancellationToken);
    }

    private static TrainerClientSummaryDto MapClientSummary(
        MemberPackage memberPkg,
        Member member,
        GymX.Domain.Entities.Identity.User memberUser,
        GymX.Domain.Entities.Packages.Package package,
        bool isPrimaryTrainer,
        DateOnly todayVn)
    {
        var totalSessions = memberPkg.TotalSessions ?? package.TotalSessions ?? 0;
        var usedSessions = memberPkg.UsedSessions ?? 0;
        var remainingSessions = memberPkg.GetRemainingPtSessions();
        if (totalSessions == 0 && (usedSessions > 0 || remainingSessions > 0))
        {
            totalSessions = usedSessions + remainingSessions;
        }

        var contractNumber = string.IsNullOrWhiteSpace(memberPkg.ContractNumber)
            ? $"HD-{memberPkg.Id.ToString("N")[..8].ToUpperInvariant()}"
            : memberPkg.ContractNumber;

        return new TrainerClientSummaryDto(
            memberPkg.Id,
            contractNumber,
            member.Id,
            member.MemberCode,
            memberUser.FullName,
            memberUser.PhoneNumber,
            memberUser.AvatarUrl,
            package.Id,
            package.PackageCode,
            package.Name,
            memberPkg.Status,
            memberPkg.StartDate,
            memberPkg.EndDate,
            memberPkg.SuspendedUntil,
            totalSessions,
            usedSessions,
            remainingSessions,
            ComputeDaysRemaining(memberPkg.Status, memberPkg.StartDate, memberPkg.EndDate, memberPkg.SuspendedUntil, todayVn),
            isPrimaryTrainer,
            memberPkg.NoteForAdmin);
    }

    private static int ComputeDaysRemaining(
        string status,
        DateOnly startDate,
        DateOnly endDate,
        DateOnly? suspendedUntil,
        DateOnly todayVn)
    {
        if (string.Equals(status, MemberPackageStatus.Cancelled, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, MemberPackageStatus.TransferredOut, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(status, MemberPackageStatus.Locked, StringComparison.OrdinalIgnoreCase))
        {
            return 0;
        }

        if (string.Equals(status, MemberPackageStatus.Suspended, StringComparison.OrdinalIgnoreCase) && suspendedUntil.HasValue)
        {
            return Math.Max(0, endDate.DayNumber - suspendedUntil.Value.DayNumber);
        }

        if (startDate > todayVn)
        {
            return Math.Max(0, endDate.DayNumber - startDate.DayNumber);
        }

        return Math.Max(0, endDate.DayNumber - todayVn.DayNumber);
    }
}
