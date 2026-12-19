using System.Linq.Expressions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.ContractRenewals.DTOs.Response;
using GymX.Application.Modules.Notifications.DTOs;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Tests.Modules.Members;

public class FakeNotificationService : INotificationService
{
    public Task<NotificationDto> SendNotificationAsync(Guid userId, string title, string content, string notificationType, CancellationToken cancellationToken = default)
        => Task.FromResult(new NotificationDto { Title = title, Content = content, NotificationType = notificationType });

    public Task<IReadOnlyList<NotificationDto>> SendBatchNotificationsAsync(IEnumerable<Guid> userIds, string title, string content, string notificationType, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

    public Task<IReadOnlyList<NotificationDto>> SendToRoleAsync(string roleCode, string title, string content, string notificationType, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

    public Task<IReadOnlyList<NotificationDto>> SendToDeskReceptionistsAsync(string title, string content, string notificationType, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

    public Task<IReadOnlyList<NotificationDto>> SendToAdminsAsync(string title, string content, string notificationType, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<NotificationDto>>([]);

    public Task NotifyActivityAsync(string title, string actionDescription, string notificationType = NotificationType.System, IEnumerable<Guid>? additionalRecipientUserIds = null, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public class FakeRenewalHistoryRepo : IContractRenewalRepository
{
    public List<MemberPackageRenewalHistory> Items { get; } = [];
    public Task<MemberPackageRenewalHistory?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(Items.FirstOrDefault(x => x.Id == id));
    public Task<IReadOnlyList<MemberPackageRenewalHistory>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MemberPackageRenewalHistory>>(Items);
    public Task AddAsync(MemberPackageRenewalHistory entity, CancellationToken cancellationToken = default) { Items.Add(entity); return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<MemberPackageRenewalHistory> entities, CancellationToken cancellationToken = default) { Items.AddRange(entities); return Task.CompletedTask; }
    public void Update(MemberPackageRenewalHistory entity) { }
    public void Delete(MemberPackageRenewalHistory entity) => Items.Remove(entity);
    public Task<IReadOnlyList<MemberPackageRenewalHistory>> FindAsync(Expression<Func<MemberPackageRenewalHistory, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<MemberPackageRenewalHistory>>(Items.Where(predicate.Compile()).ToList());
    public Task<MemberPackageRenewalHistory?> FirstOrDefaultAsync(Expression<Func<MemberPackageRenewalHistory, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<MemberPackageRenewalHistory, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<MemberPackageRenewalHistory, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Any(predicate.Compile()));
    public Task<PagedResult<RenewalTicketSummaryDto>> GetRenewalTicketsPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, int page, int pageSize, CancellationToken cancellationToken = default)
        => Task.FromResult(new PagedResult<RenewalTicketSummaryDto>([], 0, page, pageSize));
    public Task<RenewalTicketDetailDto?> GetRenewalTicketDetailAsync(Guid ticketId, CancellationToken cancellationToken = default)
        => Task.FromResult<RenewalTicketDetailDto?>(null);
    public Task<string> GenerateNextRenewalTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
        => Task.FromResult($"GH-{date:yyyyMMdd}-{Items.Count + 1:D4}");
    public Task<List<MemberPackageRenewalHistory>> GetPendingByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Where(r => r.MemberPackageId == memberPackageId && (r.Status == RenewalTicketStatus.PendingSignature || r.Status == RenewalTicketStatus.PendingPayment)).ToList());
    public Task<List<MemberPackageRenewalHistory>> GetPendingByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Where(r => r.InvoiceId == invoiceId && r.Status == RenewalTicketStatus.PendingPayment).ToList());
    public Task<int> CountByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => Task.FromResult(Items.Count(r => r.MemberPackageId == memberPackageId));
}
