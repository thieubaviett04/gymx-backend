using System.Linq.Expressions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Invoices.DTOs.Response;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.POS.Commands.CancelDayTicket;
using GymX.Application.Modules.POS.Commands.CheckoutPos;
using GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;
using GymX.Application.Modules.POS.Commands.PayDayTicket;
using GymX.Application.Modules.POS.DTOs;
using GymX.Application.Modules.POS.Queries.GetDayTicketDetail;
using GymX.Application.Modules.POS.Queries.GetDayTickets;
using GymX.Application.Modules.POS.Queries.GetPosCatalog;
using GymX.Application.Modules.Users.DTOs.Response;
using GymX.Application.Tests.Modules.Members;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Members;
using Xunit;

namespace GymX.Application.Tests.Modules.POS;

public class PosModuleTests
{
    private static CheckoutPosCommand BuildDayTicketCommand(
        string? ticketTypeCode = "DP-STD",
        DateOnly? ticketDate = null,
        int quantity = 1,
        bool isGrouped = false,
        bool applyVat = false,
        decimal vatPercent = 0m,
        bool priceIncludesVat = false,
        string customerType = "GUEST",
        Guid? memberId = null,
        string? guestName = "Nguyen Van A",
        string? guestPhone = "0901234567",
        string paymentMethod = "CASH",
        string? note = null,
        List<PosCheckoutItemRequest>? items = null)
        => new(
            items,
            customerType,
            memberId,
            guestName,
            guestPhone,
            ticketTypeCode,
            ticketDate,
            quantity,
            isGrouped,
            applyVat,
            vatPercent,
            priceIncludesVat,
            paymentMethod,
            note);

    [Fact]
    public async Task CheckoutPos_ShouldFail_WhenUserUnauthorized()
    {
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        var currentUserService = new FakeCurrentUser { UserId = null };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var command = BuildDayTicketCommand();

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Auth.Unauthorized", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldFail_WhenTicketTypeInvalid()
    {
        var staffId = Guid.NewGuid();
        var handler = new CheckoutPosCommandHandler(
            new FakeInvoiceRepo(),
            new FakeDayTicketRepo(),
            new FakeMemberRepo(),
            new FakeUserRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var command = BuildDayTicketCommand(ticketTypeCode: "DRK-LAVIE");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("POS.InvalidTicketType", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldFail_WhenTicketDateInPast()
    {
        var staffId = Guid.NewGuid();
        var yesterday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(-1));
        var handler = new CheckoutPosCommandHandler(
            new FakeInvoiceRepo(),
            new FakeDayTicketRepo(),
            new FakeMemberRepo(),
            new FakeUserRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var command = BuildDayTicketCommand(ticketDate: yesterday);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("POS.InvalidTicketDate", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldCreateSeparateTickets_WithVatExcluded()
    {
        var staffId = Guid.NewGuid();
        var staff = User.CreateWithPassword("staff@gymx.com", "Receptionist Linh", "hash");
        typeof(User).GetProperty("Id")?.SetValue(staff, staffId);

        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        userRepo.Users[staffId] = staff;

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var command = BuildDayTicketCommand(
            ticketTypeCode: "DP-STD",
            quantity: 2,
            isGrouped: false,
            applyVat: true,
            vatPercent: 10m,
            priceIncludesVat: false,
            guestName: "Tran Van Khach",
            guestPhone: "0987654321",
            note: "Khach mua 2 ve ngay");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(80000m, result.Value.Subtotal);
        Assert.Equal(8000m, result.Value.VatAmount);
        Assert.Equal(88000m, result.Value.TotalAmount);
        Assert.Equal(PaymentMethodType.Cash, result.Value.PaymentMethod);
        Assert.Equal(2, result.Value.DayTicketsCreated.Count);
        Assert.Equal(2, dayTicketRepo.SavedTickets.Count);

        foreach (var ticket in dayTicketRepo.SavedTickets)
        {
            Assert.Equal(TicketStatus.Active, ticket.Status);
            Assert.Equal(44000m, ticket.PriceAtPurchase);
            Assert.Equal(1, ticket.Quantity);
            Assert.False(ticket.IsGrouped);
            Assert.Equal(staffId, ticket.SoldBy);
            Assert.Equal("Tran Van Khach", ticket.GuestName);
            Assert.Equal("0987654321", ticket.GuestPhone);
        }

        Assert.Single(invoiceRepo.SavedInvoices);
        var invoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceReferenceType.DayTicket, invoice.ReferenceType);
        Assert.Equal(80000m, invoice.Subtotal);
        Assert.Equal(88000m, invoice.TotalAmount);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
    }

    [Fact]
    public async Task CheckoutPos_ShouldCreateSingleGroupedTicket_WhenIsGroupedTrue()
    {
        var staffId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV9999", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);

        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        memberRepo.Members[memberId] = member;

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            new FakeUserRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var command = BuildDayTicketCommand(
            ticketTypeCode: "DP-STD",
            quantity: 3,
            isGrouped: true,
            applyVat: true,
            vatPercent: 8m,
            priceIncludesVat: true,
            customerType: "MEMBER",
            memberId: memberId,
            guestName: null,
            guestPhone: null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.DayTicketsCreated);
        var created = result.Value.DayTicketsCreated[0];
        Assert.True(created.IsGrouped);
        Assert.Equal(3, created.Quantity);
        Assert.Equal(120000m, result.Value.TotalAmount);
        Assert.Equal("Hoi Vien Test", result.Value.CustomerName);
        Assert.Equal("0901234567", result.Value.CustomerPhone);
    }

    [Fact]
    public async Task CheckoutPos_ShouldAllowFreeTrialTicket()
    {
        var staffId = Guid.NewGuid();
        var handler = new CheckoutPosCommandHandler(
            new FakeInvoiceRepo(),
            new FakeDayTicketRepo(),
            new FakeMemberRepo(),
            new FakeUserRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var command = BuildDayTicketCommand(
            ticketTypeCode: "DP-TRIAL",
            quantity: 1,
            paymentMethod: "VIETQR");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0m, result.Value.TotalAmount);
        Assert.Equal(PaymentMethodType.Cash, result.Value.PaymentMethod);
        Assert.Null(result.Value.PaymentInfo);
        Assert.Single(result.Value.DayTicketsCreated);
        Assert.Equal(TicketStatus.Active, result.Value.DayTicketsCreated[0].Status);
    }

    [Fact]
    public void CheckoutPosValidator_ShouldValidateCorrectly()
    {
        var validator = new CheckoutPosCommandValidator();

        var invalidCommand = BuildDayTicketCommand(
            customerType: "INVALID_TYPE",
            quantity: 0,
            paymentMethod: "INVALID_METHOD",
            guestPhone: "abc");

        var validationResult = validator.Validate(invalidCommand);
        Assert.False(validationResult.IsValid);
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.CustomerType));
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.PaymentMethod));
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.Quantity));

        var validCommand = BuildDayTicketCommand();
        Assert.True(validator.Validate(validCommand).IsValid);

        var bankTransferCommand = BuildDayTicketCommand(paymentMethod: "BANK_TRANSFER");
        Assert.False(validator.Validate(bankTransferCommand).IsValid);
    }

    [Fact]
    public async Task GetPosCatalog_ShouldReturnOnlyDayPassCategory()
    {
        var handler = new GetPosCatalogQueryHandler();
        var result = await handler.Handle(new GetPosCatalogQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Single(result.Value.Categories);
        Assert.Equal("DAY_PASS", result.Value.Categories[0].Category);
        Assert.Equal(2, result.Value.Items.Count);
    }

    [Fact]
    public async Task GetDayTickets_ShouldReturnPagedTickets()
    {
        var dayTicketRepo = new FakeDayTicketRepo();
        var today = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        dayTicketRepo.SampleTickets.Add(new DayTicketDto
        {
            Id = Guid.NewGuid(),
            TicketCode = "DT-TEST001",
            GuestName = "Khach A",
            GuestPhone = "0900000001",
            TicketDate = today,
            PriceAtPurchase = 80000m,
            Status = TicketStatus.Active,
            SoldByName = "Staff 1"
        });

        var handler = new GetDayTicketsQueryHandler(dayTicketRepo);
        var result = await handler.Handle(new GetDayTicketsQuery(Date: today), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value.Items);
        Assert.Equal("DT-TEST001", result.Value.Items.First().TicketCode);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldFail_WhenFutureEffectiveDate()
    {
        var ticketId = Guid.NewGuid();
        var tomorrow = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(1));
        var ticket = DayTicket.Create(Guid.NewGuid(), 80000m, tomorrow, guestName: "Khach Tuong Lai");
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, new FakeNotificationService(), new FakeUow());
        var result = await handler.Handle(new MarkDayTicketUsedCommand(ticketId), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("DayTicket.NotEffectiveYet", result.Error.Code);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldSucceed_WhenActiveTicketToday()
    {
        var ticketId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

        var ticket = DayTicket.Create(
            staffId,
            80000m,
            vnToday,
            guestName: "Khach B",
            guestPhone: "0909999888",
            soldByName: "Staff Hoa");
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, new FakeNotificationService(), new FakeUow());
        var result = await handler.Handle(new MarkDayTicketUsedCommand(ticketId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TicketStatus.Used, result.Value.Status);
        Assert.NotNull(result.Value.UsedAt);
        Assert.Equal("Staff Hoa", result.Value.SoldByName);
    }

    [Fact]
    public async Task CancelAndPayPendingTicket_ShouldWork()
    {
        var ticketId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var vnToday = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
        var invoice = Invoice.Create("INV-01", InvoiceReferenceType.DayTicket, ticketId, 80000m, 80000m);
        var ticket = DayTicket.CreatePendingPayment(staffId, 80000m, vnToday, invoiceId: invoice.Id, guestName: "Khach Cho");
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;
        var invoiceRepo = new FakeInvoiceRepo();
        invoiceRepo.SavedInvoices.Add(invoice);

        var payHandler = new PayDayTicketCommandHandler(
            dayTicketRepo,
            invoiceRepo,
            new FakeMemberRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow(),
            new NoopSender());

        var payResult = await payHandler.Handle(new PayDayTicketCommand(ticketId, "CASH"), CancellationToken.None);
        Assert.True(payResult.IsSuccess);
        Assert.Equal(TicketStatus.Active, ticket.Status);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);

        var cancelHandler = new CancelDayTicketCommandHandler(
            dayTicketRepo,
            invoiceRepo,
            new FakeUserRepo(),
            new FakePaymentService(),
            new FakeCurrentUser { UserId = staffId.ToString() },
            new FakeNotificationService(),
            new FakeUow());

        var cancelResult = await cancelHandler.Handle(new CancelDayTicketCommand(ticketId, "Khach doi lich"), CancellationToken.None);
        Assert.True(cancelResult.IsSuccess);
        Assert.Equal(TicketStatus.Cancelled, cancelResult.Value.Status);
        Assert.Equal("Khach doi lich", cancelResult.Value.CancelReason);
    }
}

public class FakeDayTicketRepo : IDayTicketRepository
{
    public Dictionary<Guid, DayTicket> Entities { get; } = new();
    public List<DayTicket> SavedTickets { get; } = [];
    public List<DayTicketDto> SampleTickets { get; } = [];

    public Task<DayTicket?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Entities.TryGetValue(id, out var t);
        return Task.FromResult(t);
    }

    public Task<IReadOnlyList<DayTicket>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<DayTicket>>(Entities.Values.ToList());

    public Task AddAsync(DayTicket entity, CancellationToken cancellationToken = default)
    {
        Entities[entity.Id] = entity;
        SavedTickets.Add(entity);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<DayTicket> entities, CancellationToken cancellationToken = default)
    {
        foreach (var e in entities)
        {
            Entities[e.Id] = e;
            SavedTickets.Add(e);
        }
        return Task.CompletedTask;
    }

    public void Update(DayTicket entity) => Entities[entity.Id] = entity;

    public void Delete(DayTicket entity) => Entities.Remove(entity.Id);

    public Task<PagedResult<DayTicketDto>> GetTicketsPagedAsync(
        DateOnly? date,
        DateOnly? fromDate,
        DateOnly? toDate,
        string? search,
        string? status,
        string? customerType,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
    {
        var items = SampleTickets
            .Where(t => !date.HasValue || t.TicketDate == date.Value)
            .ToList();
        return Task.FromResult(new PagedResult<DayTicketDto>(items, items.Count, page, pageSize, items.Sum(x => x.PriceAtPurchase)));
    }

    public Task<DayTicketDto?> GetTicketDetailByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        if (!Entities.TryGetValue(id, out var t))
        {
            return Task.FromResult<DayTicketDto?>(null);
        }

        return Task.FromResult<DayTicketDto?>(new DayTicketDto
        {
            Id = t.Id,
            TicketCode = t.TicketCode,
            CustomerType = t.CustomerType,
            MemberId = t.MemberId,
            CustomerName = t.GuestName,
            CustomerPhone = t.GuestPhone,
            GuestName = t.GuestName,
            GuestPhone = t.GuestPhone,
            TicketTypeCode = t.TicketTypeCode,
            TicketTypeName = t.TicketTypeName,
            Quantity = t.Quantity,
            IsGrouped = t.IsGrouped,
            UnitPrice = t.UnitPrice,
            ApplyVat = t.ApplyVat,
            VatPercent = t.VatPercent,
            VatAmount = t.VatAmount,
            PriceIncludesVat = t.PriceIncludesVat,
            PriceAtPurchase = t.PriceAtPurchase,
            PaymentMethod = t.PaymentMethod,
            InvoiceId = t.InvoiceId,
            TicketDate = t.TicketDate,
            Status = t.Status,
            UsedAt = t.UsedAt,
            SoldBy = t.SoldBy,
            SoldByName = t.SoldByName,
            CreatedDate = t.CreatedDate,
            CancelledAt = t.CancelledAt,
            CancelReason = t.CancelReason,
            CancelledByName = t.CancelledByName,
            Note = t.Note
        });
    }

    public Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default)
    {
        var ids = ticketIds.ToHashSet();
        return Task.FromResult(Entities.Values.Where(ticket => ids.Contains(ticket.Id)).ToList());
    }

    public Task<List<DayTicket>> GetByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Entities.Values.Where(ticket => ticket.InvoiceId == invoiceId).ToList());
    }

    public async Task<List<DayTicketDto>> GetTicketDetailsByIdsAsync(IEnumerable<Guid> ids, CancellationToken cancellationToken = default)
    {
        var result = new List<DayTicketDto>();
        foreach (var id in ids)
        {
            var detail = await GetTicketDetailByIdAsync(id, cancellationToken);
            if (detail is not null)
            {
                result.Add(detail);
            }
        }
        return result;
    }

    public Task<string> GenerateNextTicketCodeAsync(DateOnly date, CancellationToken cancellationToken = default)
        => Task.FromResult($"DT-{date:yyyyMMdd}-{Entities.Count + 1:D4}");

    public Task<IReadOnlyList<DayTicket>> FindAsync(Expression<Func<DayTicket, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<DayTicket>>(Entities.Values.Where(predicate.Compile()).ToList());
    public Task<DayTicket?> FirstOrDefaultAsync(Expression<Func<DayTicket, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Entities.Values.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<DayTicket, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Entities.Values.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<DayTicket, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Entities.Values.Any(predicate.Compile()));
}

public class FakeUserRepo : IUserRepository
{
    public Dictionary<Guid, User> Users { get; } = new();

    public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Users.TryGetValue(id, out var u);
        return Task.FromResult(u);
    }

    public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<User>>(Users.Values.ToList());
    public Task AddAsync(User entity, CancellationToken cancellationToken = default) { Users[entity.Id] = entity; return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<User> entities, CancellationToken cancellationToken = default) { foreach (var e in entities) Users[e.Id] = e; return Task.CompletedTask; }
    public void Update(User entity) => Users[entity.Id] = entity;
    public void Delete(User entity) => Users.Remove(entity.Id);
    public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
    public Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
    public Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
    public Task<List<string>> GetUserRolesAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(new List<string>());
    public Task<UserProfileDto?> GetFullProfileAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<UserProfileDto?>(null);
    public Task<User?> GetUserWithRolesByIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<User?>(null);
    public Task<IReadOnlyList<Guid>> GetActiveUserIdsByRoleAsync(string roleCode, CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
    public Task<IReadOnlyList<Guid>> GetActiveDeskReceptionistUserIdsAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Guid>>([]);
    public Task<Dictionary<Guid, (List<string> Roles, bool HasEmployeeProfile)>> GetNotificationAudiencesByUserIdsAsync(IEnumerable<Guid> userIds, CancellationToken cancellationToken = default) => Task.FromResult(new Dictionary<Guid, (List<string> Roles, bool HasEmployeeProfile)>());
    public Task<(string FullName, List<string> Roles)?> GetActorSummaryAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<(string FullName, List<string> Roles)?>(null);
    public Task<bool> HasEmployeeProfileAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<IReadOnlyList<User>> FindAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<User>>(Users.Values.Where(predicate.Compile()).ToList());
    public Task<User?> FirstOrDefaultAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Users.Values.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Users.Values.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Users.Values.Any(predicate.Compile()));
}

file sealed class NoopSender : MediatR.ISender
{
    public Task<TResponse> Send<TResponse>(MediatR.IRequest<TResponse> request, CancellationToken cancellationToken = default) => Task.FromResult(default(TResponse)!);
    public Task Send<TRequest>(TRequest request, CancellationToken cancellationToken = default) where TRequest : MediatR.IRequest => Task.CompletedTask;
    public Task<object?> Send(object request, CancellationToken cancellationToken = default) => Task.FromResult<object?>(null);
    public IAsyncEnumerable<TResponse> CreateStream<TResponse>(MediatR.IStreamRequest<TResponse> request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
    public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default) => throw new NotSupportedException();
}
