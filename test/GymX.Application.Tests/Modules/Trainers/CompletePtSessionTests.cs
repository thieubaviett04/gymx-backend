using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Trainers.Commands.CompletePtSession;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Training;
using GymX.Domain.Errors;

namespace GymX.Application.Tests.Modules.Trainers;

public class CompletePtSessionTests
{
    [Fact]
    public async Task CompletePtSession_ShouldSucceed_AndDeductRemainingSession()
    {
        var userId = Guid.NewGuid();
        var employeeId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var packageId = Guid.NewGuid();
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var trainer = Trainer.Create(employeeId, Guid.NewGuid(), 3, 250000m, "PT GymX");
        var contract = MemberPackage.Create(
            memberId,
            packageId,
            6000000m,
            todayVn.AddDays(-10),
            todayVn.AddDays(50),
            12,
            userId,
            totalSessions: 12,
            trainerId: trainer.Id);
        contract.Activate();

        var repo = new FakeTrainerRepository(trainer, contract, isAssigned: true);
        var uow = new FakeUnitOfWork();
        var currentUser = new FakeCurrentUserService(userId.ToString());
        var handler = new CompletePtSessionCommandHandler(currentUser, repo, uow);

        var result = await handler.Handle(
            new CompletePtSessionCommand(contract.Id, todayVn, "Tập ngực + tay sau"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(1, result.Value.UsedSessions);
        Assert.Equal(11, result.Value.RemainingSessions);
        Assert.Equal(12, result.Value.TotalSessions);
        Assert.Equal(todayVn, result.Value.SessionDate);
        Assert.Single(repo.AddedSessions);
        Assert.Equal(contract.Id, repo.AddedSessions[0].MemberPackageId);
        Assert.Equal(TrainingSessionStatus.Completed, repo.AddedSessions[0].Status);
        Assert.Equal("Tập ngực + tay sau", repo.AddedSessions[0].Notes);
        Assert.Equal(1, uow.SaveCount);
    }

    [Fact]
    public async Task CompletePtSession_ShouldFail_WhenSessionDateIsInFuture()
    {
        var userId = Guid.NewGuid();
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 2, 200000m);
        var contract = MemberPackage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            4000000m,
            todayVn.AddDays(-5),
            todayVn.AddDays(25),
            10,
            userId,
            totalSessions: 10,
            trainerId: trainer.Id);
        contract.Activate();

        var repo = new FakeTrainerRepository(trainer, contract, isAssigned: true);
        var handler = new CompletePtSessionCommandHandler(
            new FakeCurrentUserService(userId.ToString()),
            repo,
            new FakeUnitOfWork());

        var result = await handler.Handle(
            new CompletePtSessionCommand(contract.Id, todayVn.AddDays(1), null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(TrainerErrors.InvalidSessionDate.Code, result.Error.Code);
        Assert.Empty(repo.AddedSessions);
    }

    [Fact]
    public async Task CompletePtSession_ShouldFail_WhenNoRemainingSessions()
    {
        var userId = Guid.NewGuid();
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 2, 200000m);
        var contract = MemberPackage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            4000000m,
            todayVn.AddDays(-20),
            todayVn.AddDays(10),
            1,
            userId,
            totalSessions: 1,
            trainerId: trainer.Id);
        contract.Activate();
        contract.CompletePtSession();

        var repo = new FakeTrainerRepository(trainer, contract, isAssigned: true);
        var handler = new CompletePtSessionCommandHandler(
            new FakeCurrentUserService(userId.ToString()),
            repo,
            new FakeUnitOfWork());

        var result = await handler.Handle(
            new CompletePtSessionCommand(contract.Id, todayVn, null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(TrainerErrors.NoRemainingSessions.Code, result.Error.Code);
        Assert.Empty(repo.AddedSessions);
    }

    [Fact]
    public async Task CompletePtSession_ShouldFail_WhenNotAssignedToTrainer()
    {
        var userId = Guid.NewGuid();
        var todayVn = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 2, 200000m);
        var contract = MemberPackage.Create(
            Guid.NewGuid(),
            Guid.NewGuid(),
            4000000m,
            todayVn.AddDays(-5),
            todayVn.AddDays(25),
            10,
            userId,
            totalSessions: 10,
            trainerId: Guid.NewGuid());
        contract.Activate();

        var repo = new FakeTrainerRepository(trainer, contract, isAssigned: false);
        var handler = new CompletePtSessionCommandHandler(
            new FakeCurrentUserService(userId.ToString()),
            repo,
            new FakeUnitOfWork());

        var result = await handler.Handle(
            new CompletePtSessionCommand(contract.Id, todayVn, null),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(TrainerErrors.ContractNotAssignedToTrainer.Code, result.Error.Code);
    }

    private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? Email => "trainer@gymx.vn";
        public bool IsAuthenticated => !string.IsNullOrEmpty(userId);
    }

    private sealed class FakeUnitOfWork : IUnitOfWork
    {
        public int SaveCount { get; private set; }
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default)
        {
            SaveCount++;
            return Task.FromResult(1);
        }
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default) => action();
    }

    private sealed class FakeTrainerRepository(Trainer? trainer, MemberPackage? contract, bool isAssigned) : ITrainerRepository
    {
        public List<TrainingSession> AddedSessions { get; } = [];

        public Task<Trainer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult<Trainer?>(null);
        public Task<IReadOnlyList<Trainer>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Trainer>>([]);
        public Task<IReadOnlyList<Trainer>> FindAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Trainer>>([]);
        public Task<Trainer?> FirstOrDefaultAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<Trainer?>(null);
        public Task<int> CountAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(0);
        public Task<bool> AnyAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(false);
        public Task AddAsync(Trainer entity, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public Task AddRangeAsync(IEnumerable<Trainer> entities, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
        public void Update(Trainer entity) { }
        public void Delete(Trainer entity) { }
        public Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default)
            => Task.FromResult(trainer);
        public Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default)
            => Task.FromResult(new List<TrainerListItemDto>());
        public Task<TrainerOverviewDto?> GetMyOverviewAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<TrainerOverviewDto?>(null);
        public Task<TrainerClientsPageDto?> GetMyClientsPagedAsync(Guid userId, string? search, string? status, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult<TrainerClientsPageDto?>(null);
        public Task<TrainerClientDetailDto?> GetMyClientDetailAsync(Guid userId, Guid memberPackageId, CancellationToken cancellationToken = default)
            => Task.FromResult<TrainerClientDetailDto?>(null);
        public Task<(Trainer? Trainer, MemberPackage? Contract, bool IsAssigned)> GetContractForCompletionAsync(Guid userId, Guid memberPackageId, CancellationToken cancellationToken = default)
            => Task.FromResult((trainer, contract, isAssigned));
        public Task AddTrainingSessionAsync(TrainingSession session, CancellationToken cancellationToken = default)
        {
            AddedSessions.Add(session);
            return Task.CompletedTask;
        }
        public Task<Trainer?> ResolveTrainerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(trainer);
        public Task<Trainer?> GetByIdTrackingAsync(Guid trainerId, CancellationToken cancellationToken = default)
            => Task.FromResult(trainer);
        public Task<Guid?> GetTrainerOwnerUserIdAsync(Guid trainerId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(null);
        public Task<TrainerDocumentsPageDto> GetTrainerDocumentsPagedAsync(Guid? trainerId, string? search, string? documentType, string? status, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new TrainerDocumentsPageDto(new GymX.Domain.Common.Models.PagedResult<TrainerDocumentListItemDto>([], 0, 1, 10), 0, 0, 0));
        public Task<TrainerDocumentListItemDto?> GetTrainerDocumentDetailAsync(Guid documentId, CancellationToken cancellationToken = default)
            => Task.FromResult<TrainerDocumentListItemDto?>(null);
        public Task<TrainerDocument?> GetTrackedDocumentByIdAsync(Guid documentId, CancellationToken cancellationToken = default)
            => Task.FromResult<TrainerDocument?>(null);
        public Task AddTrainerDocumentAsync(TrainerDocument document, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }
}
