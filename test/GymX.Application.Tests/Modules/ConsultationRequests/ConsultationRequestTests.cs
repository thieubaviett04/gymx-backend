using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ConsultationRequests.Commands.CreateConsultationRequest;
using GymX.Application.Modules.ConsultationRequests.Commands.DeleteConsultationRequest;
using GymX.Application.Modules.ConsultationRequests.Commands.UpdateConsultationStatus;
using GymX.Application.Modules.ConsultationRequests.DTOs.Response;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Members;
using GymX.Domain.Errors;

namespace GymX.Application.Tests.Modules.ConsultationRequests;

public class ConsultationRequestTests
{
    [Fact]
    public async Task CreateConsultation_ShouldSucceed_AndNotifyReceptionistOnlyWhenPresent()
    {
        var packageId = Guid.NewGuid();
        var trainerId = Guid.NewGuid();
        var repository = new FakeConsultationRequestRepository
        {
            PackageName = "Gói PT 12 Buổi",
            TrainerName = "Nguyễn Hoàng Nam"
        };
        var notificationService = new FakeNotificationService
        {
            ReturnCount = 1
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateConsultationRequestCommandHandler(repository, notificationService, unitOfWork);

        var result = await handler.Handle(
            new CreateConsultationRequestCommand(
                "Trần Minh Anh",
                "+84 912 345 678",
                "minhanh@example.com",
                packageId,
                trainerId,
                "EVENING",
                "Muốn giảm 5kg trong 2 tháng"),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal("0912345678", result.Value.PhoneNumber);
        Assert.Equal("Gói PT 12 Buổi", result.Value.InterestedPackageName);
        Assert.Equal("Nguyễn Hoàng Nam", result.Value.InterestedTrainerName);
        Assert.Equal(ConsultationStatus.Pending, result.Value.Status);
        Assert.Equal(ConsultationSource.Website, result.Value.Source);
        Assert.Equal(ConsultationTimeSlot.Evening, result.Value.PreferredTimeSlot);
        Assert.Equal(1, unitOfWork.SaveCount);
        Assert.Contains(RoleCode.Receptionist, notificationService.SentRoles);
        Assert.DoesNotContain(RoleCode.Admin, notificationService.SentRoles);
    }

    [Fact]
    public async Task CreateConsultation_ShouldFallbackToAdmin_WhenNoActiveReceptionistExists()
    {
        var repository = new FakeConsultationRequestRepository();
        var notificationService = new FakeNotificationService
        {
            ReturnCount = 0
        };
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateConsultationRequestCommandHandler(repository, notificationService, unitOfWork);

        var result = await handler.Handle(
            new CreateConsultationRequestCommand(
                "Phạm Gia Bảo",
                "0912345678",
                null,
                null,
                null,
                "FLEXIBLE",
                "Quan tâm gói 3 tháng",
                null,
                ConsultationSource.AiAssistant),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ConsultationSource.AiAssistant, result.Value.Source);
        Assert.Contains(RoleCode.Receptionist, notificationService.SentRoles);
        Assert.Contains(RoleCode.Admin, notificationService.SentRoles);
    }

    [Fact]
    public async Task CreateConsultation_ShouldFail_WhenPhoneDuplicateWithinFiveMinutes()
    {
        var repository = new FakeConsultationRequestRepository
        {
            HasRecentDuplicate = true
        };
        var notificationService = new FakeNotificationService();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateConsultationRequestCommandHandler(repository, notificationService, unitOfWork);

        var result = await handler.Handle(
            new CreateConsultationRequestCommand(
                "Trần Minh Anh",
                "0912345678",
                null,
                null,
                null,
                "FLEXIBLE",
                null),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ConsultationErrors.DuplicateRecentRequest.Code, result.Error.Code);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateConsultation_ShouldFail_WhenAppointmentOutsideOpeningHours()
    {
        var repository = new FakeConsultationRequestRepository();
        var notificationService = new FakeNotificationService();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateConsultationRequestCommandHandler(repository, notificationService, unitOfWork);

        var tomorrowVn = DateTime.UtcNow.AddHours(7).Date.AddDays(1);
        var tooLateUtc = DateTime.SpecifyKind(tomorrowVn.AddHours(23).AddHours(-7), DateTimeKind.Utc);

        var result = await handler.Handle(
            new CreateConsultationRequestCommand(
                "Trần Minh Anh",
                "0912345678",
                null,
                null,
                null,
                null,
                null,
                tooLateUtc),
            CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ConsultationErrors.AppointmentOutsideWorkingHours.Code, result.Error.Code);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task CreateConsultation_ShouldDeriveTimeSlot_WhenValidAppointmentAtProvided()
    {
        var repository = new FakeConsultationRequestRepository();
        var notificationService = new FakeNotificationService();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new CreateConsultationRequestCommandHandler(repository, notificationService, unitOfWork);

        var tomorrowVn = DateTime.UtcNow.AddHours(7).Date.AddDays(1);
        var eveningAppointmentUtc = DateTime.SpecifyKind(tomorrowVn.AddHours(18).AddHours(-7), DateTimeKind.Utc);

        var result = await handler.Handle(
            new CreateConsultationRequestCommand(
                "Trần Minh Anh",
                "0912345678",
                null,
                null,
                null,
                null,
                null,
                eveningAppointmentUtc),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(eveningAppointmentUtc, result.Value.AppointmentAt);
        Assert.Equal(ConsultationTimeSlot.Evening, result.Value.PreferredTimeSlot);
    }

    [Fact]
    public async Task UpdateConsultationStatus_ShouldUpdateHandlerAndNote()
    {
        var existing = ConsultationRequest.Create(
            "TV-20261212-0001",
            "Lê Thanh Tú",
            "0987654321",
            null,
            null,
            null,
            null,
            null,
            ConsultationTimeSlot.Morning,
            DateTime.UtcNow.AddDays(1),
            "Tư vấn gói tập gym cơ bản");

        var repository = new FakeConsultationRequestRepository();
        repository.Stored[existing.Id] = existing;
        var emailService = new FakeConsultationEmailNotificationService();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateConsultationStatusCommandHandler(repository, emailService, unitOfWork);

        var result = await handler.Handle(
            new UpdateConsultationStatusCommand(
                existing.Id,
                ConsultationStatus.Confirmed,
                "Đã gọi hẹn 18h ghé quầy",
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(ConsultationStatus.Confirmed, result.Value.Status);
        Assert.Equal("Lễ tân Demo", result.Value.HandledByName);
        Assert.Equal("Đã gọi hẹn 18h ghé quầy", result.Value.StaffNote);
        Assert.False(result.Value.EmailNotificationSent);
        Assert.Equal(0, emailService.SentCount);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task UpdateConsultationStatus_ShouldSendEmail_WhenCustomerProvidedEmail()
    {
        var existing = ConsultationRequest.Create(
            "TV-20261212-0002",
            "Nguyễn Minh Khôi",
            "0987654321",
            "khoi@example.com",
            null,
            null,
            null,
            null,
            ConsultationTimeSlot.Evening,
            DateTime.UtcNow.AddDays(1),
            "Muốn tư vấn gói PT");

        var repository = new FakeConsultationRequestRepository();
        repository.Stored[existing.Id] = existing;
        var emailService = new FakeConsultationEmailNotificationService();
        var unitOfWork = new FakeUnitOfWork();
        var handler = new UpdateConsultationStatusCommandHandler(repository, emailService, unitOfWork);

        var result = await handler.Handle(
            new UpdateConsultationStatusCommand(
                existing.Id,
                ConsultationStatus.Confirmed,
                null,
                Guid.NewGuid()),
            CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(result.Value.EmailNotificationSent);
        Assert.Equal(1, emailService.SentCount);
        Assert.Equal("khoi@example.com", emailService.LastRecipientEmail);
    }

    [Fact]
    public async Task DeleteConsultation_ShouldSucceed_WhenRejected()
    {
        var existing = ConsultationRequest.Create(
            "TV-20261212-0003",
            "Trần Quốc Huy",
            "0987654321",
            null,
            null,
            null,
            null,
            null,
            ConsultationTimeSlot.Morning,
            DateTime.UtcNow.AddDays(1),
            null);
        existing.UpdateConsultation(ConsultationStatus.Rejected, Guid.NewGuid(), "Lễ tân Demo", null);

        var repository = new FakeConsultationRequestRepository();
        repository.Stored[existing.Id] = existing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteConsultationRequestCommandHandler(repository, unitOfWork);

        var result = await handler.Handle(new DeleteConsultationRequestCommand(existing.Id), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.True(existing.IsDeleted);
        Assert.NotNull(existing.DeletedDate);
        Assert.Equal(1, unitOfWork.SaveCount);
    }

    [Fact]
    public async Task DeleteConsultation_ShouldFail_WhenPending()
    {
        var existing = ConsultationRequest.Create(
            "TV-20261212-0004",
            "Trần Quốc Huy",
            "0987654321",
            null,
            null,
            null,
            null,
            null,
            ConsultationTimeSlot.Morning,
            DateTime.UtcNow.AddDays(1),
            null);

        var repository = new FakeConsultationRequestRepository();
        repository.Stored[existing.Id] = existing;
        var unitOfWork = new FakeUnitOfWork();
        var handler = new DeleteConsultationRequestCommandHandler(repository, unitOfWork);

        var result = await handler.Handle(new DeleteConsultationRequestCommand(existing.Id), CancellationToken.None);

        Assert.True(result.IsFailure);
        Assert.Equal(ConsultationErrors.CannotDeleteNonRejected.Code, result.Error.Code);
        Assert.False(existing.IsDeleted);
        Assert.Equal(0, unitOfWork.SaveCount);
    }

    private sealed class FakeConsultationEmailNotificationService : IConsultationEmailNotificationService
    {
        public int SentCount { get; private set; }
        public string? LastRecipientEmail { get; private set; }

        public Task<bool> SendStatusNotificationAsync(
            ConsultationRequestDto consultation,
            CancellationToken cancellationToken = default)
        {
            SentCount++;
            LastRecipientEmail = consultation.Email;
            return Task.FromResult(true);
        }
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

    private sealed class FakeNotificationService : INotificationService
    {
        public List<string> SentRoles { get; } = [];
        public int ReturnCount { get; set; } = 1;

        public Task<NotificationDto> SendNotificationAsync(
            Guid userId,
            string title,
            string content,
            string notificationType,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new NotificationDto());

        public Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(
            IEnumerable<Guid> userIds,
            string title,
            string content,
            string notificationType,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

        public Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(
            string roleCode,
            string title,
            string content,
            string notificationType,
            CancellationToken cancellationToken = default)
        {
            SentRoles.Add(roleCode);
            if (ReturnCount <= 0)
            {
                return Task.FromResult<IReadOnlyList<NotificationDto>>([]);
            }

            var list = Enumerable.Range(0, ReturnCount)
                .Select(_ => new NotificationDto())
                .ToList();
            return Task.FromResult<IReadOnlyList<NotificationDto>>(list);
        }

        public Task<IReadOnlyList<NotificationDto>> SendToDeskReceptionistsAsync(
            string title,
            string content,
            string notificationType,
            CancellationToken cancellationToken = default)
            => SendToRoleAsync(RoleCode.Receptionist, title, content, notificationType, cancellationToken);

        public Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(
            string title,
            string content,
            string notificationType,
            CancellationToken cancellationToken = default)
        {
            SentRoles.Add(RoleCode.Admin);
            return Task.FromResult<IReadOnlyList<NotificationDto>>([]);
        }

        public Task NotifyActivityAsync(
            string title,
            string actionDescription,
            string notificationType = NotificationType.System,
            IEnumerable<Guid>? additionalRecipientUserIds = null,
            CancellationToken cancellationToken = default)
            => Task.CompletedTask;
    }

    private sealed class FakeConsultationRequestRepository : IConsultationRequestRepository
    {
        public Dictionary<Guid, ConsultationRequest> Stored { get; } = [];
        public bool HasRecentDuplicate { get; set; }
        public string? PackageName { get; set; }
        public string? TrainerName { get; set; }

        public Task<string> GenerateNextCodeAsync(DateTime dateVn, CancellationToken cancellationToken = default)
            => Task.FromResult($"TV-{dateVn:yyyyMMdd}-0001");

        public Task<bool> HasRecentByPhoneAsync(string phoneNumber, DateTime thresholdUtc, CancellationToken cancellationToken = default)
            => Task.FromResult(HasRecentDuplicate);

        public Task<string?> GetActivePackageNameAsync(Guid packageId, CancellationToken cancellationToken = default)
            => Task.FromResult(PackageName);

        public Task<string?> GetActiveTrainerNameAsync(Guid trainerId, CancellationToken cancellationToken = default)
            => Task.FromResult(TrainerName);

        public Task<(Guid? EmployeeId, string? FullName)> ResolveActorEmployeeAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(Guid?, string?)>((Guid.NewGuid(), "Lễ tân Demo"));

        public Task<ConsultationRequestDto?> GetDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
        {
            if (!Stored.TryGetValue(id, out var request))
            {
                return Task.FromResult<ConsultationRequestDto?>(null);
            }

            return Task.FromResult<ConsultationRequestDto?>(new ConsultationRequestDto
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
                AppointmentAt = request.AppointmentAt,
                Source = request.Source,
                Note = request.Note,
                Status = request.Status,
                HandledByEmployeeId = request.HandledByEmployeeId,
                HandledByName = request.HandledByName,
                HandledAt = request.HandledAt,
                StaffNote = request.StaffNote,
                CreatedDate = request.CreatedDate
            });
        }

        public Task<ConsultationPagedResponseDto> GetPagedAsync(
            string? search,
            string? status,
            int pageIndex,
            int pageSize,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new ConsultationPagedResponseDto());

        public Task<ConsultationRequest?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Stored.TryGetValue(id, out var request) ? request : null);

        public Task<IReadOnlyList<ConsultationRequest>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ConsultationRequest>>([.. Stored.Values]);

        public Task<IReadOnlyList<ConsultationRequest>> FindAsync(
            System.Linq.Expressions.Expression<Func<ConsultationRequest, bool>> predicate,
            CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<ConsultationRequest>>([.. Stored.Values.Where(predicate.Compile())]);

        public Task<ConsultationRequest?> FirstOrDefaultAsync(
            System.Linq.Expressions.Expression<Func<ConsultationRequest, bool>> predicate,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Stored.Values.FirstOrDefault(predicate.Compile()));

        public Task<int> CountAsync(
            System.Linq.Expressions.Expression<Func<ConsultationRequest, bool>> predicate,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Stored.Values.Count(predicate.Compile()));

        public Task<bool> AnyAsync(
            System.Linq.Expressions.Expression<Func<ConsultationRequest, bool>> predicate,
            CancellationToken cancellationToken = default)
            => Task.FromResult(Stored.Values.Any(predicate.Compile()));

        public Task AddAsync(ConsultationRequest entity, CancellationToken cancellationToken = default)
        {
            Stored[entity.Id] = entity;
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<ConsultationRequest> entities, CancellationToken cancellationToken = default)
        {
            foreach (var entity in entities)
            {
                Stored[entity.Id] = entity;
            }
            return Task.CompletedTask;
        }

        public void Update(ConsultationRequest entity) => Stored[entity.Id] = entity;
        public void Delete(ConsultationRequest entity) => Stored.Remove(entity.Id);
    }
}
