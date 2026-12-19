using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Application.Modules.Trainers.Commands.CreateTrainerDocument;
using GymX.Application.Modules.Trainers.Commands.DeleteTrainerDocument;
using GymX.Application.Modules.Trainers.Commands.ReviewTrainerDocument;
using GymX.Application.Modules.Trainers.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Employees;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Training;
using GymX.Domain.Errors;

namespace GymX.Application.Tests.Modules.Trainers;

public class TrainerDocumentTests
{
    [Fact]
    public async Task CreateMyDocument_ShouldCreatePendingAndNotifyAdmins()
    {
        var trainerUserId = Guid.NewGuid();
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 4, 300000m);
        var repo = new InMemoryTrainerDocumentRepository(trainer, trainerUserId);
        var notifications = new RecordingNotificationService();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new CreateTrainerDocumentCommandHandler(
            new FakeCurrentUserService(trainerUserId.ToString()),
            repo,
            notifications,
            unitOfWork);

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var command = new CreateTrainerDocumentCommand(
            null,
            false,
            TrainerDocumentTypes.PtCertificate,
            "NASM Certified Personal Trainer",
            "National Academy of Sports Medicine",
            "NASM-2026-01",
            today.AddMonths(-6),
            today.AddYears(2),
            "/uploads/trainer-documents/sample-nasm-cpt.png");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VerificationStatus.Pending, result.Value.VerificationStatus);
        Assert.Equal(TrainerDocumentTypes.PtCertificate, result.Value.DocumentType);
        Assert.Single(repo.Documents);
        Assert.Equal(1, unitOfWork.SaveCount);
        Assert.Equal(1, notifications.AdminCalls);
        Assert.Equal(NotificationType.Document, notifications.LastNotificationType);
    }

    [Fact]
    public async Task CreateAdminDocument_ShouldAutoVerifyAndNotifyTrainer()
    {
        var adminUserId = Guid.NewGuid();
        var trainerUserId = Guid.NewGuid();
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 5, 350000m);
        var repo = new InMemoryTrainerDocumentRepository(trainer, trainerUserId);
        var notifications = new RecordingNotificationService();
        var unitOfWork = new FakeUnitOfWork();

        var handler = new CreateTrainerDocumentCommandHandler(
            new FakeCurrentUserService(adminUserId.ToString()),
            repo,
            notifications,
            unitOfWork);

        var command = new CreateTrainerDocumentCommand(
            trainer.Id,
            true,
            TrainerDocumentTypes.Nutrition,
            "ISSN Sports Nutrition Specialist",
            "ISSN",
            null,
            null,
            null,
            "/uploads/trainer-documents/sample-issn-sns.png");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(VerificationStatus.Verified, result.Value.VerificationStatus);
        Assert.Equal(adminUserId, result.Value.VerifiedBy);
        Assert.Equal(1, notifications.DirectCalls);
        Assert.Equal(trainerUserId, notifications.LastDirectUserId);
        Assert.Equal(NotificationType.Document, notifications.LastNotificationType);
    }

    [Fact]
    public async Task CreateDocument_ShouldFail_WhenExpiryBeforeIssuedDate()
    {
        var trainerUserId = Guid.NewGuid();
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 3, 250000m);
        var repo = new InMemoryTrainerDocumentRepository(trainer, trainerUserId);

        var handler = new CreateTrainerDocumentCommandHandler(
            new FakeCurrentUserService(trainerUserId.ToString()),
            repo,
            new RecordingNotificationService(),
            new FakeUnitOfWork());

        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var command = new CreateTrainerDocumentCommand(
            null,
            false,
            TrainerDocumentTypes.FirstAid,
            "CPR & First Aid",
            "Red Cross",
            null,
            today,
            today.AddDays(-1),
            "/uploads/trainer-documents/sample.pdf");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal(TrainerErrors.InvalidDocumentDates.Code, result.Error.Code);
        Assert.Empty(repo.Documents);
    }

    [Fact]
    public async Task ReviewDocument_ShouldFailRejectWithoutReason_AndSucceedWithReason()
    {
        var adminUserId = Guid.NewGuid();
        var trainerUserId = Guid.NewGuid();
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 3, 250000m);
        var repo = new InMemoryTrainerDocumentRepository(trainer, trainerUserId);
        var document = TrainerDocument.Create(
            trainer.Id,
            TrainerDocumentTypes.PtCertificate,
            "ACE CPT",
            "/uploads/trainer-documents/ace.png",
            "ACE");
        repo.Documents.Add(document);

        var notifications = new RecordingNotificationService();
        var handler = new ReviewTrainerDocumentCommandHandler(
            new FakeCurrentUserService(adminUserId.ToString()),
            repo,
            notifications,
            new FakeUnitOfWork());

        var emptyReasonResult = await handler.Handle(
            new ReviewTrainerDocumentCommand(document.Id, false, "   "),
            CancellationToken.None);

        Assert.False(emptyReasonResult.IsSuccess);
        Assert.Equal(TrainerErrors.RejectionReasonRequired.Code, emptyReasonResult.Error.Code);

        var rejectResult = await handler.Handle(
            new ReviewTrainerDocumentCommand(document.Id, false, "Ảnh chứng chỉ bị mờ số hiệu"),
            CancellationToken.None);

        Assert.True(rejectResult.IsSuccess);
        Assert.Equal(VerificationStatus.Rejected, rejectResult.Value.VerificationStatus);
        Assert.Equal("Ảnh chứng chỉ bị mờ số hiệu", rejectResult.Value.RejectionReason);
        Assert.Equal(1, notifications.DirectCalls);
    }

    [Fact]
    public async Task DeleteDocument_ShouldBlockTrainerOnVerified_AndAllowPending()
    {
        var trainerUserId = Guid.NewGuid();
        var trainer = Trainer.Create(Guid.NewGuid(), Guid.NewGuid(), 3, 250000m);
        var repo = new InMemoryTrainerDocumentRepository(trainer, trainerUserId);

        var verifiedDoc = TrainerDocument.Create(
            trainer.Id,
            TrainerDocumentTypes.PtCertificate,
            "NASM CPT",
            "/uploads/trainer-documents/nasm.png",
            "NASM");
        verifiedDoc.Verify(Guid.NewGuid());

        var pendingDoc = TrainerDocument.Create(
            trainer.Id,
            TrainerDocumentTypes.Nutrition,
            "Sports Nutrition",
            "/uploads/trainer-documents/nutr.png",
            "ISSN");

        repo.Documents.AddRange([verifiedDoc, pendingDoc]);

        var handler = new DeleteTrainerDocumentCommandHandler(
            new FakeCurrentUserService(trainerUserId.ToString()),
            repo,
            new FakeUnitOfWork());

        var blockedResult = await handler.Handle(
            new DeleteTrainerDocumentCommand(verifiedDoc.Id, IsAdminScope: false),
            CancellationToken.None);

        Assert.False(blockedResult.IsSuccess);
        Assert.Equal(TrainerErrors.DocumentCannotDeleteReviewed.Code, blockedResult.Error.Code);
        Assert.False(verifiedDoc.IsDeleted);

        var allowedResult = await handler.Handle(
            new DeleteTrainerDocumentCommand(pendingDoc.Id, IsAdminScope: false),
            CancellationToken.None);

        Assert.True(allowedResult.IsSuccess);
        Assert.True(pendingDoc.IsDeleted);
    }

    private sealed class FakeCurrentUserService(string? userId) : ICurrentUserService
    {
        public string? UserId => userId;
        public string? Email => "test@gymx.vn";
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

    private sealed class RecordingNotificationService : INotificationService
    {
        public int AdminCalls { get; private set; }
        public int DirectCalls { get; private set; }
        public Guid? LastDirectUserId { get; private set; }
        public string? LastNotificationType { get; private set; }

        public Task<NotificationDto> SendNotificationAsync(Guid userId, string title, string content, string notificationType, CancellationToken cancellationToken = default)
        {
            DirectCalls++;
            LastDirectUserId = userId;
            LastNotificationType = notificationType;
            return Task.FromResult(new NotificationDto
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Title = title,
                Content = content,
                NotificationType = notificationType,
                IsRead = false,
                CreatedDate = DateTime.UtcNow
            });
        }

        public Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(IEnumerable<Guid> userIds, string title, string content, string notificationType, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

        public Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(string roleCode, string title, string content, string notificationType, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

        public Task<IReadOnlyList<NotificationDto>> SendToDeskReceptionistsAsync(string title, string content, string notificationType, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

        public Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(string title, string content, string notificationType, CancellationToken cancellationToken = default)
        {
            AdminCalls++;
            LastNotificationType = notificationType;
            return Task.FromResult<IReadOnlyList<NotificationDto>>([]);
        }

        public Task NotifyActivityAsync(string title, string actionDescription, string notificationType = NotificationType.System, IEnumerable<Guid>? additionalRecipientUserIds = null, CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class InMemoryTrainerDocumentRepository(Trainer trainer, Guid trainerOwnerUserId) : ITrainerRepository
    {
        public List<TrainerDocument> Documents { get; } = [];

        public Task<Trainer?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Trainer?>(null);
        public Task<IReadOnlyList<Trainer>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Trainer>>([]);
        public Task<IReadOnlyList<Trainer>> FindAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Trainer>>([]);
        public Task<Trainer?> FirstOrDefaultAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult<Trainer?>(null);
        public Task<int> CountAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(0);
        public Task<bool> AnyAsync(System.Linq.Expressions.Expression<Func<Trainer, bool>> predicate, CancellationToken cancellationToken = default) => Task.FromResult(false);
        public Task AddAsync(Trainer entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRangeAsync(IEnumerable<Trainer> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Trainer entity) { }
        public void Delete(Trainer entity) { }
        public Task<Trainer?> GetByEmployeeIdAsync(Guid employeeId, CancellationToken cancellationToken = default) => Task.FromResult<Trainer?>(trainer);
        public Task<List<TrainerListItemDto>> GetActiveTrainersAsync(string? search, CancellationToken cancellationToken = default) => Task.FromResult<List<TrainerListItemDto>>([]);
        public Task<TrainerOverviewDto?> GetMyOverviewAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<TrainerOverviewDto?>(null);
        public Task<TrainerClientsPageDto?> GetMyClientsPagedAsync(Guid userId, string? search, string? status, int pageIndex, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult<TrainerClientsPageDto?>(null);
        public Task<TrainerClientDetailDto?> GetMyClientDetailAsync(Guid userId, Guid memberPackageId, CancellationToken cancellationToken = default) => Task.FromResult<TrainerClientDetailDto?>(null);
        public Task<(Trainer? Trainer, MemberPackage? Contract, bool IsAssigned)> GetContractForCompletionAsync(Guid userId, Guid memberPackageId, CancellationToken cancellationToken = default) => Task.FromResult((default(Trainer?), default(MemberPackage?), false));
        public Task AddTrainingSessionAsync(TrainingSession session, CancellationToken cancellationToken = default) => Task.CompletedTask;

        public Task<Trainer?> ResolveTrainerByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<Trainer?>(userId == trainerOwnerUserId ? trainer : null);

        public Task<Trainer?> GetByIdTrackingAsync(Guid trainerId, CancellationToken cancellationToken = default)
            => Task.FromResult<Trainer?>(trainerId == trainer.Id ? trainer : null);

        public Task<Guid?> GetTrainerOwnerUserIdAsync(Guid trainerId, CancellationToken cancellationToken = default)
            => Task.FromResult<Guid?>(trainerId == trainer.Id ? trainerOwnerUserId : null);

        public Task<TrainerDocumentsPageDto> GetTrainerDocumentsPagedAsync(Guid? trainerId, string? search, string? documentType, string? status, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new TrainerDocumentsPageDto(new PagedResult<TrainerDocumentListItemDto>([], 0, 1, 10), 0, 0, 0));

        public Task<TrainerDocumentListItemDto?> GetTrainerDocumentDetailAsync(Guid documentId, CancellationToken cancellationToken = default)
        {
            var document = Documents.FirstOrDefault(item => item.Id == documentId && !item.IsDeleted);
            if (document is null)
            {
                return Task.FromResult<TrainerDocumentListItemDto?>(null);
            }

            return Task.FromResult<TrainerDocumentListItemDto?>(new TrainerDocumentListItemDto(
                document.Id,
                document.TrainerId,
                "HLV Demo",
                "NVPT01",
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
                null,
                document.VerifiedAt,
                document.RejectionReason,
                document.CreatedDate));
        }

        public Task<TrainerDocument?> GetTrackedDocumentByIdAsync(Guid documentId, CancellationToken cancellationToken = default)
            => Task.FromResult(Documents.FirstOrDefault(item => item.Id == documentId && !item.IsDeleted));

        public Task AddTrainerDocumentAsync(TrainerDocument document, CancellationToken cancellationToken = default)
        {
            Documents.Add(document);
            return Task.CompletedTask;
        }
    }
}
