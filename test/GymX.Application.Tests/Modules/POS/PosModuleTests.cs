using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Invoices.DTOs.Response;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.POS.Commands.CheckoutPos;
using GymX.Application.Modules.POS.Commands.MarkDayTicketUsed;
using GymX.Application.Modules.POS.DTOs;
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
            unitOfWork);

        var command = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "DRK-01", ItemName = "Lavie", Category = "DRINKS", Quantity = 1, UnitPrice = 10000m }],
            "GUEST",
            null,
            "Nguyen Van A",
            "0901234567",
            "CASH",
            null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Auth.Unauthorized", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldFail_WhenItemsEmpty()
    {
        var staffId = Guid.NewGuid();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            unitOfWork);

        var command = new CheckoutPosCommand(
            [],
            "GUEST",
            null,
            "Nguyen Van A",
            "0901234567",
            "CASH",
            null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("POS.EmptyItems", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldFail_WhenTotalAmountIsZero()
    {
        var staffId = Guid.NewGuid();
        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            unitOfWork);

        var command = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "FREE-01", ItemName = "Sample", Category = "SUPPLEMENTS", Quantity = 1, UnitPrice = 0m }],
            "GUEST",
            null,
            "Nguyen Van A",
            "0901234567",
            "CASH",
            null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("POS.InvalidAmount", result.Error.Code);
    }

    [Fact]
    public async Task CheckoutPos_ShouldSucceed_WithDayTickets_WhenCategoryIsDayPass()
    {
        var staffId = Guid.NewGuid();
        var staff = User.CreateWithPassword("staff@gymx.com", "Receptionist Linh", "hash");
        typeof(User).GetProperty("Id")?.SetValue(staff, staffId);

        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        userRepo.Users[staffId] = staff;

        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            unitOfWork);

        var command = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Vé ngày tiêu chuẩn", Category = "DAY_PASS", Quantity = 2, UnitPrice = 80000m }],
            "GUEST",
            null,
            "Tran Van Khach",
            "0987654321",
            "CASH",
            "Khách mua 2 vé ngày");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(160000m, result.Value.TotalAmount);
        Assert.Equal(PaymentMethodType.Cash, result.Value.PaymentMethod);
        Assert.Equal(2, result.Value.DayTicketsCreated.Count);
        Assert.Equal(2, dayTicketRepo.SavedTickets.Count);

        foreach (var ticket in dayTicketRepo.SavedTickets)
        {
            Assert.Equal(TicketStatus.Active, ticket.Status);
            Assert.Equal(80000m, ticket.PriceAtPurchase);
            Assert.Equal(staffId, ticket.SoldBy);
            Assert.Equal("Tran Van Khach", ticket.GuestName);
            Assert.Equal("0987654321", ticket.GuestPhone);
        }

        Assert.Single(invoiceRepo.SavedInvoices);
        var invoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceReferenceType.DayTicket, invoice.ReferenceType);
        Assert.Equal(160000m, invoice.TotalAmount);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(staffId, invoice.CreatorId);

        Assert.Single(invoiceRepo.SavedPayments);
        var payment = invoiceRepo.SavedPayments[0];
        Assert.Equal(160000m, payment.Amount);
        Assert.Equal(PaymentTransactionStatus.Success, payment.Status);
        Assert.Equal(PaymentMethodType.Cash, payment.Method);
        Assert.Equal(staffId, payment.ReceivedBy);
    }

    [Fact]
    public async Task CheckoutPos_ShouldSucceed_WithRetailItems_WhenCategoryIsDrinksOrSupplements()
    {
        var staffId = Guid.NewGuid();
        var staff = User.CreateWithPassword("staff2@gymx.com", "Staff Quan", "hash");
        typeof(User).GetProperty("Id")?.SetValue(staff, staffId);

        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        var userRepo = new FakeUserRepo();
        userRepo.Users[staffId] = staff;

        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            unitOfWork);

        var command = new CheckoutPosCommand(
            [
                new PosCheckoutItemRequest { ItemCode = "DRK-LAVIE", ItemName = "Lavie 500ml", Category = "DRINKS", Quantity = 2, UnitPrice = 10000m },
                new PosCheckoutItemRequest { ItemCode = "SUP-BAR", ItemName = "Protein Bar", Category = "SUPPLEMENTS", Quantity = 1, UnitPrice = 40000m }
            ],
            "GUEST",
            null,
            "Khach Le",
            "0911222333",
            PaymentMethodType.Cash,
            "Thanh toan nuoc va bar bang tien mat");

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(60000m, result.Value.TotalAmount);
        Assert.Equal(PaymentMethodType.Cash, result.Value.PaymentMethod);
        Assert.Empty(result.Value.DayTicketsCreated);
        Assert.Empty(dayTicketRepo.SavedTickets);

        Assert.Single(invoiceRepo.SavedInvoices);
        var invoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceReferenceType.General, invoice.ReferenceType);
        Assert.Equal(60000m, invoice.TotalAmount);
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);

        Assert.Single(invoiceRepo.SavedPayments);
        var payment = invoiceRepo.SavedPayments[0];
        Assert.Equal(60000m, payment.Amount);
        Assert.Equal(PaymentMethodType.Cash, payment.Method);
    }

    [Fact]
    public async Task CheckoutPos_ShouldSucceed_ForMember_WhenMemberIdProvided()
    {
        var staffId = Guid.NewGuid();
        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV9999", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);

        var invoiceRepo = new FakeInvoiceRepo();
        var dayTicketRepo = new FakeDayTicketRepo();
        var memberRepo = new FakeMemberRepo();
        memberRepo.Members[memberId] = member;
        var userRepo = new FakeUserRepo();

        var currentUserService = new FakeCurrentUser { UserId = staffId.ToString() };
        var unitOfWork = new FakeUow();

        var handler = new CheckoutPosCommandHandler(
            invoiceRepo,
            dayTicketRepo,
            memberRepo,
            userRepo,
            new FakePaymentService(),
            currentUserService,
            unitOfWork);

        var command = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "ACC-SHAKER", ItemName = "Binh lac", Category = "ACCESSORIES", Quantity = 1, UnitPrice = 85000m }],
            "MEMBER",
            memberId,
            null,
            null,
            "CASH",
            null);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(85000m, result.Value.TotalAmount);
        Assert.Equal("Hoi Vien Test", result.Value.CustomerName);
        Assert.Equal("0901234567", result.Value.CustomerPhone);
    }

    [Fact]
    public void CheckoutPosValidator_ShouldValidateCorrectly()
    {
        var validator = new CheckoutPosCommandValidator();

        var invalidCommand = new CheckoutPosCommand(
            [],
            "INVALID_TYPE",
            null,
            null,
            null,
            "INVALID_METHOD",
            null);

        var validationResult = validator.Validate(invalidCommand);
        Assert.False(validationResult.IsValid);
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.Items));
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.CustomerType));
        Assert.Contains(validationResult.Errors, e => e.PropertyName == nameof(invalidCommand.PaymentMethod));

        var validCommand = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Ve ngay", Category = "DAY_PASS", Quantity = 1, UnitPrice = 80000m }],
            "GUEST",
            null,
            "Khach",
            "0909090909",
            "CASH",
            null);

        var validResult = validator.Validate(validCommand);
        Assert.True(validResult.IsValid);

        var bankTransferCommand = new CheckoutPosCommand(
            [new PosCheckoutItemRequest { ItemCode = "DP-STD", ItemName = "Ve ngay", Category = "DAY_PASS", Quantity = 1, UnitPrice = 80000m }],
            "GUEST",
            null,
            "Khach",
            "0909090909",
            "BANK_TRANSFER",
            null);

        Assert.False(validator.Validate(bankTransferCommand).IsValid);
    }

    [Fact]
    public async Task GetPosCatalog_ShouldReturnAllFourCategories()
    {
        var handler = new GetPosCatalogQueryHandler();
        var result = await handler.Handle(new GetPosCatalogQuery(), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.Value);
        Assert.Equal(4, result.Value.Categories.Count);
        Assert.NotEmpty(result.Value.Items);

        var categories = result.Value.Categories.Select(c => c.Category).ToList();
        Assert.Contains("DAY_PASS", categories);
        Assert.Contains("DRINKS", categories);
        Assert.Contains("SUPPLEMENTS", categories);
        Assert.Contains("ACCESSORIES", categories);
    }

    [Fact]
    public async Task GetDayTickets_ShouldReturnTicketsForDate()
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
        var result = await handler.Handle(new GetDayTicketsQuery(today), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Single(result.Value);
        Assert.Equal("DT-TEST001", result.Value[0].TicketCode);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldFail_WhenTicketNotFound()
    {
        var dayTicketRepo = new FakeDayTicketRepo();
        var userRepo = new FakeUserRepo();
        var unitOfWork = new FakeUow();

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, userRepo, unitOfWork);
        var result = await handler.Handle(new MarkDayTicketUsedCommand(Guid.NewGuid()), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("DayTicket.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldFail_WhenAlreadyUsed()
    {
        var ticketId = Guid.NewGuid();
        var ticket = DayTicket.Create(Guid.NewGuid(), 80000m, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);
        ticket.MarkAsUsed();

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;
        var userRepo = new FakeUserRepo();
        var unitOfWork = new FakeUow();

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, userRepo, unitOfWork);
        var result = await handler.Handle(new MarkDayTicketUsedCommand(ticketId), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("DayTicket.AlreadyUsed", result.Error.Code);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldFail_WhenCancelled()
    {
        var ticketId = Guid.NewGuid();
        var ticket = DayTicket.Create(Guid.NewGuid(), 80000m, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);
        ticket.Cancel();

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;
        var userRepo = new FakeUserRepo();
        var unitOfWork = new FakeUow();

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, userRepo, unitOfWork);
        var result = await handler.Handle(new MarkDayTicketUsedCommand(ticketId), CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("DayTicket.Cancelled", result.Error.Code);
    }

    [Fact]
    public async Task MarkDayTicketUsed_ShouldSucceed_WhenActiveTicket()
    {
        var ticketId = Guid.NewGuid();
        var staffId = Guid.NewGuid();
        var staff = User.CreateWithPassword("staff3@gymx.com", "Staff Hoa", "hash");
        typeof(User).GetProperty("Id")?.SetValue(staff, staffId);

        var ticket = DayTicket.Create(staffId, 80000m, DateOnly.FromDateTime(DateTime.UtcNow), null, "Khach B", "0909999888");
        typeof(DayTicket).GetProperty("Id")?.SetValue(ticket, ticketId);

        var dayTicketRepo = new FakeDayTicketRepo();
        dayTicketRepo.Entities[ticketId] = ticket;
        var userRepo = new FakeUserRepo();
        userRepo.Users[staffId] = staff;
        var unitOfWork = new FakeUow();

        var handler = new MarkDayTicketUsedCommandHandler(dayTicketRepo, userRepo, unitOfWork);
        var result = await handler.Handle(new MarkDayTicketUsedCommand(ticketId), CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(TicketStatus.Used, result.Value.Status);
        Assert.NotNull(result.Value.UsedAt);
        Assert.Equal("Staff Hoa", result.Value.SoldByName);
        Assert.Equal(TicketStatus.Used, ticket.Status);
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

    public Task<IReadOnlyList<DayTicket>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<DayTicket>>(Entities.Values.ToList());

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

    public void Update(DayTicket entity)
    {
        Entities[entity.Id] = entity;
    }

    public void Delete(DayTicket entity)
    {
        Entities.Remove(entity.Id);
    }

    public Task<List<DayTicketDto>> GetTodayTicketsAsync(DateOnly date, string? search, string? status, CancellationToken cancellationToken = default)
    {
        var result = SampleTickets.Where(t => t.TicketDate == date).ToList();
        return Task.FromResult(result);
    }

    public Task<List<DayTicket>> GetByIdsAsync(IEnumerable<Guid> ticketIds, CancellationToken cancellationToken = default)
    {
        var ids = ticketIds.ToHashSet();
        return Task.FromResult(Entities.Values.Where(ticket => ids.Contains(ticket.Id)).ToList());
    }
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
}
