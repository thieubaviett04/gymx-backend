using System.Linq.Expressions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.ElectronicContracts;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.Commands.PayContractTicket;
using GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractRenewals.Commands.PayRenewalTicket;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.ElectronicContracts.DTOs.Response;
using GymX.Application.Modules.Payments.DTOs;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Application.Modules.Invoices.DTOs.Response;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Packages.DTOs.Response;
using GymX.Application.Tests.Modules.ElectronicContracts;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Contracts;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;
using Microsoft.Extensions.Logging.Abstractions;

namespace GymX.Application.Tests.Modules.Members;

public class RegisterAndRenewMemberPackageTests
{
    [Fact]
    public async Task RegisterMemberPackage_ShouldFail_WhenMemberNotFound()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var currentUserService = new FakeCurrentUser();
        var unitOfWork = new FakeUow();

        var handler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var command = new RegisterMemberPackageCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow));

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Member.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task RegisterMemberPackage_ShouldFail_WhenPackageNotFound()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var currentUserService = new FakeCurrentUser();
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV0001", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var handler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var command = new RegisterMemberPackageCommand(
            memberId,
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow));

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("Package.NotFound", result.Error.Code);
    }

    [Fact]
    public async Task RegisterMemberPackage_ShouldFail_WhenStartDateInPast()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var currentUserService = new FakeCurrentUser();
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV0001", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Gold 3M", 1500000, 3, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var handler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var pastDate = DateOnly.FromDateTime(DateTime.UtcNow.AddDays(-10));
        var command = new RegisterMemberPackageCommand(
            memberId,
            packageId,
            pastDate);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("MemberPackage.InvalidStartDate", result.Error.Code);
    }

    [Fact]
    public async Task RegisterMemberPackage_ShouldSucceed_WithActiveStatus_Invoice_And_Payment()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV0001", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Gold 3M", 1500000, 3, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var handler = new RegisterMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

        var startDate = DateOnly.FromDateTime(DateTime.UtcNow);
        var command = new RegisterMemberPackageCommand(
            memberId,
            packageId,
            startDate,
            1500000,
            PaymentMethodType.Cash);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(MemberPackageStatus.Active, result.Value.Status);
        Assert.Equal(packageId, result.Value.PackageId);
        Assert.Equal(startDate.AddDays(package.DurationDays).ToString("yyyy-MM-dd"), result.Value.EndDate);

        Assert.Single(memberPackageRepo.SavedMemberPackages);
        var savedPackage = memberPackageRepo.SavedMemberPackages[0];
        Assert.Equal(MemberPackageStatus.Active, savedPackage.Status);
        Assert.Equal(memberId, savedPackage.MemberId);
        Assert.Equal(staffUserId, savedPackage.RegisteredBy);

        Assert.Single(invoiceRepo.SavedInvoices);
        var savedInvoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceStatus.Paid, savedInvoice.Status);
        Assert.Equal(memberId, savedInvoice.MemberId);
        Assert.Equal(staffUserId, savedInvoice.CreatorId);
        Assert.Equal(1500000, savedInvoice.TotalAmount);
        Assert.Equal(InvoiceReferenceType.Package, savedInvoice.ReferenceType);
        Assert.Equal(savedPackage.Id, savedInvoice.ReferenceId);

        Assert.Single(invoiceRepo.SavedPayments);
        var savedPayment = invoiceRepo.SavedPayments[0];
        Assert.Equal(PaymentTransactionStatus.Success, savedPayment.Status);
        Assert.Equal(PaymentMethodType.Cash, savedPayment.Method);
        Assert.Equal(1500000, savedPayment.Amount);
        Assert.Equal(staffUserId, savedPayment.ReceivedBy);
        Assert.Equal(savedInvoice.Id, savedPayment.InvoiceId);
    }

    [Fact]
    public async Task RenewMemberPackage_ShouldSucceed_AndCreateInvoiceAndPayment()
    {
        var memberRepo = new FakeMemberRepo();
        var memberPackageRepo = new FakeMemberPackageRepo();
        var packageRepo = new FakePackageRepo();
        var invoiceRepo = new FakeInvoiceRepo();
        var staffUserId = Guid.NewGuid();
        var currentUserService = new FakeCurrentUser { UserId = staffUserId.ToString() };
        var unitOfWork = new FakeUow();

        var memberId = Guid.NewGuid();
        var member = Member.Create(Guid.NewGuid(), "HV0002", DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Member).GetProperty("Id")?.SetValue(member, memberId);
        memberRepo.Members[memberId] = member;

        var packageId = Guid.NewGuid();
        var package = Package.Create("Silver 1M", 500000, 1, DateOnly.FromDateTime(DateTime.UtcNow));
        typeof(Package).GetProperty("Id")?.SetValue(package, packageId);
        packageRepo.Packages[packageId] = package;

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var existingPackage = MemberPackage.Create(memberId, packageId, 500000, today, today.AddDays(30), null, staffUserId);
        existingPackage.Activate();
        var packageInstanceId = Guid.NewGuid();
        typeof(MemberPackage).GetProperty("Id")?.SetValue(existingPackage, packageInstanceId);
        memberPackageRepo.SavedMemberPackages.Add(existingPackage);

        var renewalRepo = new FakeRenewalHistoryRepo();
        var electronicContractRepo = new FakeElectronicContractRepo();
        var eContractFakes = new FakeElectronicContractDependencies();
        var employeeRepo = FakeEmployeeRepoFactory.Create();
        var dateTimeProvider = new FakeDateTimeProvider();
        var handler = new RenewMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            renewalRepo,
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            employeeRepo,
            electronicContractRepo,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            eContractFakes,
            dateTimeProvider);

        var command = new RenewMemberPackageCommand(
            memberId,
            30,
            null,
            600000,
            PaymentMethodType.Cash,
            "Gia hạn thêm 30 ngày",
            packageInstanceId);

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(500000, result.Value.Price);
        Assert.Equal(MemberPackageStatus.Active, result.Value.Status);
        Assert.Single(renewalRepo.Items);
        var ticket = renewalRepo.Items[0];
        Assert.Equal(RenewalTicketStatus.PendingSignature, ticket.Status);
        Assert.Null(ticket.InvoiceId);
        Assert.Single(electronicContractRepo.SavedContracts);
        Assert.Empty(invoiceRepo.SavedInvoices);
        Assert.Empty(invoiceRepo.SavedPayments);

        var savedContract = electronicContractRepo.SavedContracts[0];
        savedContract.MarkSigned(
            DateTime.UtcNow,
            DateTime.UtcNow,
            "sig.png",
            "signed.pdf",
            "hash",
            "CN=GymX",
            "CN=GymX",
            "thumb",
            "serial",
            ElectronicContractDefaults.SignatureAlgorithm,
            "127.0.0.1",
            "test");
        ticket.MarkSignedAwaitingPayment();
        var lifecycle = new FakeSimpleTicketLifecycleService(memberPackageRepo);
        var payHandler = new PayRenewalTicketCommandHandler(
            memberRepo,
            memberPackageRepo,
            renewalRepo,
            invoiceRepo,
            lifecycle,
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork,
            electronicContractRepo,
            dateTimeProvider,
            sender: null!,
            NullLogger<PayRenewalTicketCommandHandler>.Instance);

        var payResult = await payHandler.Handle(
            new PayRenewalTicketCommand(ticket.Id, PaymentMethodType.Cash, 600000m),
            CancellationToken.None);

        Assert.True(payResult.IsSuccess);
        Assert.Equal(RenewalTicketStatus.Active, ticket.Status);
        Assert.Equal(1100000m, existingPackage.PriceAtPurchase);
        Assert.Single(invoiceRepo.SavedInvoices);
        var invoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(600000, invoice.TotalAmount);
        Assert.Equal(staffUserId, invoice.CreatorId);
        Assert.Equal(invoice.Id, ticket.InvoiceId);
        Assert.Single(invoiceRepo.SavedPayments);
        var payment = invoiceRepo.SavedPayments[0];
        Assert.Equal(PaymentTransactionStatus.Success, payment.Status);
        Assert.Equal(PaymentMethodType.Cash, payment.Method);
        Assert.Equal(600000, payment.Amount);
        Assert.Equal(staffUserId, payment.ReceivedBy);
    }

    [Fact]
    public void RegisterValidator_ShouldFail_WhenMemberIdOrPackageIdEmpty()
    {
        var validator = new RegisterMemberPackageCommandValidator();
        var command = new RegisterMemberPackageCommand(
            Guid.Empty,
            Guid.Empty,
            DateOnly.FromDateTime(DateTime.UtcNow));

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.MemberId));
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.PackageId));
    }

    [Fact]
    public void RegisterValidator_ShouldFail_WhenPriceIsNegative()
    {
        var validator = new RegisterMemberPackageCommandValidator();
        var command = new RegisterMemberPackageCommand(
            Guid.NewGuid(),
            Guid.NewGuid(),
            DateOnly.FromDateTime(DateTime.UtcNow),
            -100);

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.Price));
    }
}

public class FakeMemberRepo : IMemberRepository
{
    public Dictionary<Guid, Member> Members { get; } = new();

    public Task<Member?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Members.TryGetValue(id, out var member);
        return Task.FromResult(member);
    }

    public Task<MemberDetailDto?> GetMemberDetailByIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        if (Members.TryGetValue(memberId, out var m))
        {
            return Task.FromResult<MemberDetailDto?>(new MemberDetailDto
            {
                Id = m.Id,
                MemberCode = m.MemberCode,
                FullName = "Hoi Vien Test",
                Email = "hoivien@example.com",
                PhoneNumber = "0901234567"
            });
        }
        return Task.FromResult<MemberDetailDto?>(null);
    }

    public Task<Member?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<Member?>(null);
    public Task<MemberProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default) => Task.FromResult<MemberProfileDto?>(null);
    public Task<string> GenerateNextMemberCodeAsync(CancellationToken cancellationToken = default) => Task.FromResult("HV0001");
    public Task<bool> HasActiveMemberPackageAsync(Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<Member?> GetByMemberCodeAsync(string memberCode, CancellationToken cancellationToken = default) => Task.FromResult<Member?>(null);
    public Task<List<Member>> GetViolationSuspendedMembersAsync(CancellationToken cancellationToken = default) => Task.FromResult(Members.Values.Where(m => m.MemberStatus == MemberStatus.Suspended).ToList());
    public Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(string? search, string? status, int pageIndex, int pageSize, string? customerSource = null, string? attendanceLevel = null, string? debtStatus = null, CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<MemberSummaryDto>([], 0, 1, 10));
    public Task<MemberFaceDetailDto?> GetMemberFaceDetailAsync(Guid memberId, CancellationToken cancellationToken = default) => Task.FromResult<MemberFaceDetailDto?>(null);
    public Task<PagedResult<MemberCheckinDto>> GetCheckinHistoryPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<MemberCheckinDto>([], 0, 1, 10));
    public Task<PagedResult<MemberTransactionDto>> GetTransactionsPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<MemberTransactionDto>([], 0, 1, 10));
    public Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Member>>(Members.Values.ToList());
    public Task AddAsync(Member entity, CancellationToken cancellationToken = default) { Members[entity.Id] = entity; return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<Member> entities, CancellationToken cancellationToken = default) { foreach (var e in entities) Members[e.Id] = e; return Task.CompletedTask; }
    public void Update(Member entity) => Members[entity.Id] = entity;
    public void Delete(Member entity) => Members.Remove(entity.Id);
    public Task<IReadOnlyList<Member>> FindAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Member>>(Members.Values.Where(predicate.Compile()).ToList());
    public Task<Member?> FirstOrDefaultAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Members.Values.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Members.Values.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Members.Values.Any(predicate.Compile()));
}

public class FakeMemberPackageRepo : IMemberPackageRepository
{
    public List<MemberPackage> SavedMemberPackages { get; } = [];

    public Task<MemberPackage?> GetActiveByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var pkg = SavedMemberPackages.FirstOrDefault(p => p.MemberId == memberId && p.Status == MemberPackageStatus.Active);
        return Task.FromResult(pkg);
    }

    public Task<List<MemberPackage>> GetActiveEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var list = SavedMemberPackages
            .Where(memberPackage => memberPackage.MemberId == memberId && memberPackage.Status == MemberPackageStatus.Active)
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<MemberPackage>> GetViolationSuspendedEntitiesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var list = SavedMemberPackages
            .Where(memberPackage => memberPackage.MemberId == memberId && memberPackage.IsSuspendedForViolation())
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<MemberPackage>> GetAllNonTerminalByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        var list = SavedMemberPackages
            .Where(memberPackage => memberPackage.MemberId == memberId &&
                (memberPackage.Status == MemberPackageStatus.Active ||
                 memberPackage.Status == MemberPackageStatus.Pending ||
                 memberPackage.Status == MemberPackageStatus.PendingPayment ||
                 memberPackage.Status == MemberPackageStatus.Suspended))
            .ToList();
        return Task.FromResult(list);
    }

    public Task<List<MemberPackageDetailDto>> GetPackagesByMemberIdAsync(Guid memberId, CancellationToken cancellationToken = default)
    {
        return Task.FromResult(SavedMemberPackages.Where(p => p.MemberId == memberId).Select(p => new MemberPackageDetailDto
        {
            Id = p.Id,
            PackageId = p.PackageId,
            Status = p.Status,
            StartDate = p.StartDate.ToString("yyyy-MM-dd"),
            EndDate = p.EndDate.ToString("yyyy-MM-dd"),
            Price = p.PriceAtPurchase
        }).ToList());
    }

    public Task<MemberPackage?> GetByIdAndMemberIdAsync(Guid id, Guid memberId, CancellationToken cancellationToken = default)
    {
        var pkg = SavedMemberPackages.FirstOrDefault(p => p.Id == id && p.MemberId == memberId);
        return Task.FromResult(pkg);
    }

    public async Task<MemberPackage?> ResolveRenewalTargetAsync(Guid memberId, Guid? requestedPackageId, CancellationToken cancellationToken = default)
    {
        if (requestedPackageId.HasValue)
        {
            var requested = await GetByIdAndMemberIdAsync(requestedPackageId.Value, memberId, cancellationToken);
            if (requested is not null)
                return requested;
        }

        return await GetActiveByMemberIdAsync(memberId, cancellationToken)
            ?? SavedMemberPackages.Where(p => p.MemberId == memberId).OrderByDescending(p => p.CreatedDate).FirstOrDefault();
    }

    public Task<PagedResult<AdminMemberPackageSummaryDto>> GetMemberPackagesPagedAsync(
        string? search,
        string? status,
        int? expiringInDays,
        int page,
        int pageSize,
        CancellationToken cancellationToken = default)
        => Task.FromResult(new PagedResult<AdminMemberPackageSummaryDto>([], 0, page, pageSize));

    public Task<AdminMemberPackageDetailDto?> GetAdminMemberPackageDetailAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult<AdminMemberPackageDetailDto?>(null);

    public Task<MemberPackageDetailDto?> GetMemberPackageDetailDtoAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var pkg = SavedMemberPackages.FirstOrDefault(p => p.Id == id);
        if (pkg is null) return Task.FromResult<MemberPackageDetailDto?>(null);
        return Task.FromResult<MemberPackageDetailDto?>(new MemberPackageDetailDto
        {
            Id = pkg.Id,
            PackageId = pkg.PackageId,
            Status = pkg.Status,
            StartDate = pkg.StartDate.ToString("yyyy-MM-dd"),
            EndDate = pkg.EndDate.ToString("yyyy-MM-dd"),
            TotalSessions = pkg.TotalSessions,
            UsedSessions = pkg.UsedSessions,
            RemainingSessions = pkg.RemainingCheckins,
            Price = pkg.PriceAtPurchase,
            CreatedDate = pkg.CreatedDate
        });
    }

    public Task<List<SequentialPackageOptionDto>> GetSequentialPackageOptionsAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly todayVn,
        Guid? effectiveTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default)
        => Task.FromResult<List<SequentialPackageOptionDto>>([]);

    public Task<string> GenerateNextContractNumberAsync(DateOnly date, CancellationToken cancellationToken = default)
        => Task.FromResult($"HD-{date:yyyyMMdd}-{SavedMemberPackages.Count + 1:D4}");

    public Task<MemberPackage?> FindOverlappingTargetPackageAsync(
        Guid targetMemberId,
        Guid packageId,
        DateOnly startDate,
        Guid? targetTrainerId,
        bool isPtPackage,
        CancellationToken cancellationToken = default)
        => Task.FromResult<MemberPackage?>(null);

    public Task<MemberPackage?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        var pkg = SavedMemberPackages.FirstOrDefault(p => p.Id == id);
        return Task.FromResult(pkg);
    }

    public Task AddAsync(MemberPackage entity, CancellationToken cancellationToken = default)
    {
        SavedMemberPackages.Add(entity);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<MemberPackage>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<MemberPackage>>(SavedMemberPackages);
    public Task AddRangeAsync(IEnumerable<MemberPackage> entities, CancellationToken cancellationToken = default) { SavedMemberPackages.AddRange(entities); return Task.CompletedTask; }
    public void Update(MemberPackage entity) { }
    public void Delete(MemberPackage entity) => SavedMemberPackages.Remove(entity);
    public Task<IReadOnlyList<MemberPackage>> FindAsync(Expression<Func<MemberPackage, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<MemberPackage>>(SavedMemberPackages.Where(predicate.Compile()).ToList());
    public Task<MemberPackage?> FirstOrDefaultAsync(Expression<Func<MemberPackage, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedMemberPackages.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<MemberPackage, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedMemberPackages.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<MemberPackage, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedMemberPackages.Any(predicate.Compile()));
}

public class FakePackageRepo : IPackageRepository
{
    public Dictionary<Guid, Package> Packages { get; } = new();
    public Dictionary<Guid, (string Code, string Name)> CategoryMetadata { get; } = new();

    public Task<Package?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
    {
        Packages.TryGetValue(id, out var pkg);
        return Task.FromResult(pkg);
    }

    public Task<Package?> GetByCodeAsync(string packageCode, CancellationToken cancellationToken = default) => Task.FromResult<Package?>(null);
    public Task<bool> ExistsCodeAsync(string packageCode, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> IsPackageInUseAsync(Guid packageId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<bool> HasEverBeenPurchasedAsync(Guid packageId, CancellationToken cancellationToken = default) => Task.FromResult(false);
    public Task<int> CountActiveMembersAsync(Guid packageId, CancellationToken cancellationToken = default) => Task.FromResult(0);
    public Task<PagedResult<PackageSummaryDto>> GetPackagesPagedAsync(
        string? search,
        string? durationFilter,
        string? status,
        string? sortBy,
        Guid? categoryId,
        int pageIndex,
        int pageSize,
        bool enforceEffectiveDates = false,
        CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<PackageSummaryDto>([], 0, 1, 10));
    public Task<PackageDetailDto?> GetPackageDetailByIdAsync(Guid packageId, CancellationToken cancellationToken = default)
    {
        if (!Packages.TryGetValue(packageId, out var package))
        {
            return Task.FromResult<PackageDetailDto?>(null);
        }

        string? categoryCode = null;
        string? categoryName = null;
        if (package.CategoryId.HasValue && CategoryMetadata.TryGetValue(package.CategoryId.Value, out var category))
        {
            categoryCode = category.Code;
            categoryName = category.Name;
        }

        return Task.FromResult<PackageDetailDto?>(new PackageDetailDto
        {
            Id = package.Id,
            PackageCode = package.PackageCode,
            Name = package.Name,
            Price = package.Price,
            DurationMonths = package.DurationMonths,
            DurationDays = package.DurationDays,
            Status = package.Status,
            EffectiveStartDate = package.EffectiveStartDate,
            CategoryId = package.CategoryId,
            CategoryCode = categoryCode,
            CategoryName = categoryName,
            CreatedDate = package.CreatedDate
        });
    }
    public async Task<string> ResolveInvoiceReferenceTypeAsync(Package? package, CancellationToken cancellationToken = default)
    {
        if (package is null) return InvoiceReferenceType.Package;
        var detail = await GetPackageDetailByIdAsync(package.Id, cancellationToken);
        return Package.IsPersonalTrainingPackage(detail?.CategoryCode, detail?.CategoryName, package.PackageCode, package.Name)
            ? InvoiceReferenceType.PtSession
            : InvoiceReferenceType.Package;
    }
    public Task<PagedResult<PackageActiveMemberDto>> GetPackageActiveMembersPagedAsync(
        Guid packageId,
        int pageIndex,
        int pageSize,
        CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<PackageActiveMemberDto>([], 0, 1, 10));
    public Task<IReadOnlyList<Package>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Package>>(Packages.Values.ToList());
    public Task AddAsync(Package entity, CancellationToken cancellationToken = default) { Packages[entity.Id] = entity; return Task.CompletedTask; }
    public Task AddRangeAsync(IEnumerable<Package> entities, CancellationToken cancellationToken = default) { foreach (var e in entities) Packages[e.Id] = e; return Task.CompletedTask; }
    public void Update(Package entity) => Packages[entity.Id] = entity;
    public void Delete(Package entity) => Packages.Remove(entity.Id);
    public Task<IReadOnlyList<Package>> FindAsync(Expression<Func<Package, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Package>>(Packages.Values.Where(predicate.Compile()).ToList());
    public Task<Package?> FirstOrDefaultAsync(Expression<Func<Package, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Packages.Values.FirstOrDefault(predicate.Compile()));
    public Task<int> CountAsync(Expression<Func<Package, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Packages.Values.Count(predicate.Compile()));
    public Task<bool> AnyAsync(Expression<Func<Package, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(Packages.Values.Any(predicate.Compile()));
}

public class FakeInvoiceRepo : IInvoiceRepository
{
    public List<Invoice> SavedInvoices { get; } = [];
    public List<Payment> SavedPayments { get; } = [];

    public Task AddAsync(Invoice invoice, CancellationToken cancellationToken = default)
    {
        SavedInvoices.Add(invoice);
        return Task.CompletedTask;
    }

    public Task AddPaymentAsync(Payment payment, CancellationToken cancellationToken = default)
    {
        SavedPayments.Add(payment);
        return Task.CompletedTask;
    }

    public Task<Payment?> GetPaymentByGatewayRefAsync(string gatewayTransactionRef, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedPayments.FirstOrDefault(p => p.GatewayTransactionRef == gatewayTransactionRef));

    public Task<Payment?> GetPaymentByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedPayments.FirstOrDefault(p => p.InvoiceId == invoiceId));

    public Task<IReadOnlyList<Payment>> GetPaymentsByInvoiceIdAsync(Guid invoiceId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Payment>>(SavedPayments.Where(p => p.InvoiceId == invoiceId).ToList());

    public Task<IReadOnlyList<Payment>> GetExpiredPendingPaymentsAsync(DateTime utcNow, CancellationToken cancellationToken = default)
    {
        IReadOnlyList<Payment> expired = SavedPayments
            .Where(p => p.Status == PaymentTransactionStatus.Pending
                && p.ExpiresAt.HasValue
                && p.ExpiresAt.Value <= utcNow)
            .ToList();
        return Task.FromResult(expired);
    }

    public Task<string> GenerateNextInvoiceNumberAsync(DateOnly date, CancellationToken cancellationToken = default)
    {
        return Task.FromResult($"INV-{date:yyyyMMdd}-{SavedInvoices.Count + 1:D4}");
    }

    public Task<Invoice?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult(SavedInvoices.FirstOrDefault(x => x.Id == id));
    public Task<IReadOnlyList<Invoice>> GetByReferenceIdAsync(Guid referenceId, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<Invoice>>(SavedInvoices.Where(x => x.ReferenceId == referenceId).ToList());

    public Task<decimal> GetPaidCoreAmountByPackageIdAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedInvoices
            .Where(x => x.ReferenceId == memberPackageId &&
                        x.Status == InvoiceStatus.Paid &&
                        x.ReferenceType != InvoiceReferenceType.PackageFreeze &&
                        x.ReferenceType != InvoiceReferenceType.PackageTransfer &&
                        x.ReferenceType != InvoiceReferenceType.PackageCancellation)
            .Sum(x => x.TotalAmount));
    public Task<Invoice?> GetByInvoiceNumberAsync(string invoiceNumber, CancellationToken cancellationToken = default) => Task.FromResult(SavedInvoices.FirstOrDefault(x => x.InvoiceNumber == invoiceNumber));
    public Task UpdateAsync(Invoice invoice, CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task<InvoiceSummaryDto?> GetInvoiceSummaryByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<InvoiceSummaryDto?>(null);
    public Task<Guid?> GetMemberIdByCodeAsync(string memberCode, CancellationToken cancellationToken = default) => Task.FromResult<Guid?>(null);
    public Task<Guid?> GetMemberIdByPhoneAsync(string phone, CancellationToken cancellationToken = default) => Task.FromResult<Guid?>(null);
    public Task<PagedResult<InvoiceSummaryDto>> GetInvoicesPagedAsync(string? search, string? status, DateOnly? fromDate, DateOnly? toDate, string? sortBy, int pageIndex, int pageSize, CancellationToken cancellationToken = default) => Task.FromResult(new PagedResult<InvoiceSummaryDto>([], 0, 1, 10));
}

public class FakeCurrentUser : ICurrentUserService
{
    public string? UserId { get; set; }
    public string? Email { get; set; }
}

public sealed class FakeDateTimeProvider : IDateTimeProvider
{
    public DateTime UtcNow { get; set; } = DateTime.UtcNow;
}

public class FakeUow : IUnitOfWork
{
    public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
    public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
    public async Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default) => await action();
}

public class FakePaymentService : IPaymentService
{
    public Task<Result<CreatePaymentResponse>> CreatePaymentLinkAsync(
        CreatePaymentRequest request,
        CancellationToken cancellationToken = default)
    {
        return Task.FromResult(Result<CreatePaymentResponse>.Success(new CreatePaymentResponse(
            CheckoutUrl: $"http://localhost:5113/api/v1/payments/sandbox/checkout?orderCode={request.OrderCode}",
            QrCode: $"SANDBOX-VIETQR|{request.OrderCode}|{(long)request.Amount}|{request.Description}",
            PaymentLinkId: $"SANDBOX-{request.OrderCode}",
            OrderCode: request.OrderCode)));
    }

    public Task<Result<string>> GetPaymentStatusAsync(long orderCode, CancellationToken cancellationToken = default)
        => Task.FromResult(Result<string>.Success("PENDING"));

    public Task<Result<bool>> CancelPaymentAsync(long orderCode, CancellationToken cancellationToken = default)
        => Task.FromResult(Result<bool>.Success(true));

    public Task<Result<PaymentWebhookVerificationResult>> VerifyWebhookAsync(string rawPayload, CancellationToken cancellationToken = default)
        => Task.FromResult(Result<PaymentWebhookVerificationResult>.Success(new PaymentWebhookVerificationResult(0, true, "PAID")));
}

public class FakeSimpleTicketLifecycleService(IMemberPackageRepository memberPackageRepository) : IContractTicketLifecycleService
{
    public void ActivateFreezeTicket(MemberPackageFreezeHistory freezeTicket, MemberPackage memberPackage, decimal paidAmount, bool activateImmediately) { }

    public void ActivateRenewalTicket(MemberPackageRenewalHistory renewalTicket, MemberPackage memberPackage, decimal paidAmount, PackageRenewalPaymentPayload? payload)
    {
        var newEndDate = payload?.NewEndDate ?? renewalTicket.NewEndDate;
        var additionalSessions = payload?.AdditionalSessions ?? (renewalTicket.AddedSessions > 0 ? renewalTicket.AddedSessions : (int?)null);
        var preVat = Math.Max(0m, renewalTicket.TotalAmount - renewalTicket.VatAmount);
        memberPackage.Renew(newEndDate, additionalSessions, preVat, renewalTicket.VatAmount);
        memberPackageRepository.Update(memberPackage);
        renewalTicket.MarkActive(paidAmount);
    }

    public void RevertRenewalOnCancel(MemberPackageRenewalHistory renewalTicket, MemberPackage? memberPackage, string? reason, string? cancelledByName)
    {
        if (memberPackage is not null && renewalTicket.Status == RenewalTicketStatus.Active)
        {
            var preVat = renewalTicket.GetPreVatAmount();
            var targetStatus = !string.IsNullOrWhiteSpace(renewalTicket.PreviousPackageStatus)
                ? renewalTicket.PreviousPackageStatus
                : MemberPackageStatus.Active;
            memberPackage.Renew(
                renewalTicket.PreviousEndDate,
                renewalTicket.AddedSessions > 0 ? -renewalTicket.AddedSessions : null,
                -preVat,
                -renewalTicket.VatAmount,
                targetStatus);
            memberPackageRepository.Update(memberPackage);
        }

        renewalTicket.Cancel(reason, cancelledByName);
    }

    public Task<bool> MaterializeOrActivateTransferTicketAsync(MemberPackageTransferHistory transferTicket, MemberPackage sourcePackage, decimal paidAmount, Guid? actingUserId, string? actorName, CancellationToken cancellationToken)
        => Task.FromResult(true);

    public Task RevertTransferOnCancelAsync(MemberPackageTransferHistory transferTicket, string? reason, string? cancelledByName, CancellationToken cancellationToken)
    {
        transferTicket.Cancel(reason, cancelledByName);
        return Task.CompletedTask;
    }

    public Task ActivateCancellationTicketAsync(MemberPackageCancellationHistory cancellationTicket, MemberPackage memberPackage, decimal paidAmount, string? paymentMethod, string? actorName, CancellationToken cancellationToken)
    {
        cancellationTicket.MarkActive(paidAmount, paymentMethod);
        return ExecutePackageCancellationAsync(memberPackage, cancellationTicket.Reason, actorName, cancellationTicket.InvoiceId, cancellationToken);
    }

    public Task ExecutePackageCancellationAsync(MemberPackage memberPackage, string? reason, string? actorName, Guid? excludedInvoiceId, CancellationToken cancellationToken)
    {
        memberPackage.Cancel(reason, actorName);
        memberPackageRepository.Update(memberPackage);
        return Task.CompletedTask;
    }
}

public static class FakeEmployeeRepoFactory
{
    public static IEmployeeRepository Create()
    {
        return ElectronicContractHandlerTests.MethodStubProxy<IEmployeeRepository>.Create((method, args) =>
        {
            if (method.Name == nameof(IEmployeeRepository.ResolvePerformerAsync))
                return Task.FromResult<(Guid UserId, string FullName)?>(null);
            if (method.Name == nameof(IEmployeeRepository.ResolveActorAsync))
            {
                var currentUserId = args?[1] as string;
                var fallbackName = args?[2] as string ?? "System";
                var parsedId = Guid.TryParse(currentUserId, out var userId) ? userId : (Guid?)null;
                return Task.FromResult<(Guid? UserId, string Name)?>((parsedId, fallbackName));
            }
            throw new NotImplementedException(method.Name);
        });
    }
}

public class FakeElectronicContractRepo : IElectronicContractRepository
{
    public List<ElectronicContract> SavedContracts { get; } = [];

    public Task<ElectronicContract?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(contract => contract.Id == id));

    public Task<IReadOnlyList<ElectronicContract>> GetAllAsync(CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ElectronicContract>>(SavedContracts);

    public Task<IReadOnlyList<ElectronicContract>> FindAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult<IReadOnlyList<ElectronicContract>>(SavedContracts.Where(predicate.Compile()).ToList());

    public Task<ElectronicContract?> FirstOrDefaultAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(predicate.Compile()));

    public Task<int> CountAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.Count(predicate.Compile()));

    public Task<bool> AnyAsync(Expression<Func<ElectronicContract, bool>> predicate, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.Any(predicate.Compile()));

    public Task AddAsync(ElectronicContract entity, CancellationToken cancellationToken = default)
    {
        SavedContracts.Add(entity);
        return Task.CompletedTask;
    }

    public Task AddRangeAsync(IEnumerable<ElectronicContract> entities, CancellationToken cancellationToken = default)
    {
        SavedContracts.AddRange(entities);
        return Task.CompletedTask;
    }

    public void Update(ElectronicContract entity) { }

    public void Delete(ElectronicContract entity) => SavedContracts.Remove(entity);

    public Task<ElectronicContract?> GetBySigningTokenHashAsync(string signingTokenHash, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(contract =>
            contract.SigningTokenHash == signingTokenHash ||
            contract.SecondarySigningTokenHash == signingTokenHash));

    public Task<ElectronicContract?> GetByReferenceAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(contract =>
            contract.DocumentType == documentType && contract.ReferenceId == referenceId));

    public Task<ElectronicContract?> GetByContractNumberAsync(string contractNumber, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(contract => contract.ContractNumber == contractNumber));

    public Task<ElectronicContract?> GetByDocumentHashAsync(string documentHashSha256, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.FirstOrDefault(contract => contract.DocumentHashSha256 == documentHashSha256));

    public Task<bool> HasUnsignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => HasUnsignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);

    public Task<bool> HasSignedRegistrationContractAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => HasSignedContractAsync(ElectronicContractDocumentType.Registration, memberPackageId, cancellationToken);

    public Task<bool> HasUnsignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.Any(contract =>
            contract.DocumentType == documentType &&
            contract.ReferenceId == referenceId &&
            !contract.IsSigned() &&
            !contract.IsCancelled()));

    public Task<bool> HasSignedContractAsync(string documentType, Guid referenceId, CancellationToken cancellationToken = default)
        => Task.FromResult(SavedContracts.Any(contract =>
            contract.DocumentType == documentType &&
            contract.ReferenceId == referenceId &&
            contract.IsSigned()));

    public Task ReloadAsync(ElectronicContract contract, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}

public sealed class FakeElectronicContractDependencies :
    IElectronicContractSnapshotRepository,
    IElectronicContractTemplateBuilder,
    IElectronicContractTokenService,
    IContractResendCooldownStore,
    IContractNotificationDispatcher
{
    public int DispatchedInvitations { get; private set; }

    public Task<Result<LoadedContractRegistrationContext>> LoadForMemberPackageAsync(Guid memberPackageId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<Result<LoadedContractRenewalContext>> LoadForRenewalTicketAsync(Guid renewalTicketId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<Result<LoadedContractRenewalContext>> LoadForRenewalEntityAsync(MemberPackageRenewalHistory renewalTicket, CancellationToken cancellationToken = default)
    {
        var snapshot = new ElectronicContractSnapshot(
            TemplateVersion: ElectronicContractDefaults.CurrentTemplateVersion,
            DocumentType: ElectronicContractDocumentType.Renewal,
            ContractNumber: renewalTicket.TicketCode,
            ContractDate: renewalTicket.ExtensionDate.ToString("dd/MM/yyyy"),
            OrganizationName: "GymX",
            OrganizationAddress: "Ha Noi",
            OrganizationHotline: "0900000000",
            OrganizationEmail: "support@gymx.vn",
            RepresentativeName: "Admin",
            RepresentativeTitle: "Giam doc",
            MemberCode: "HV0002",
            MemberFullName: "Hoi Vien Test",
            MemberEmail: "hoivien@example.com",
            MemberPhone: "0901234567",
            MemberNationalId: null,
            MemberAddress: null,
            MemberHealthNote: null,
            PackageName: "Silver 1M",
            PackageCode: "SLV-1M",
            IsPtPackage: false,
            TrainerName: null,
            StartDate: renewalTicket.NewStartDate.ToString("dd/MM/yyyy"),
            EndDate: renewalTicket.NewEndDate.ToString("dd/MM/yyyy"),
            TotalSessions: renewalTicket.AddedSessions > 0 ? renewalTicket.AddedSessions : null,
            BonusMonths: 0,
            BonusDays: 0,
            BonusSessions: 0,
            BasePrice: renewalTicket.BasePrice,
            DiscountPercent: renewalTicket.DiscountPercent,
            DiscountAmount: renewalTicket.DiscountAmount,
            EffectivePrice: renewalTicket.GetPreVatAmount(),
            ApplyVat: renewalTicket.ApplyVat,
            VatPercent: renewalTicket.VatPercent,
            VatAmount: renewalTicket.VatAmount,
            FinalTotalAmount: renewalTicket.TotalAmount,
            PromotionName: null,
            CouponCode: null,
            AdditionalTerms: renewalTicket.Note,
            Clauses: []);

        return Task.FromResult(Result.Success(new LoadedContractRenewalContext(
            renewalTicket, null!, snapshot, "hoivien@example.com", "Hoi Vien Test", "HV0002", "Silver 1M")));
    }

    public Task<Result<LoadedContractTransferContext>> LoadForTransferTicketAsync(Guid transferTicketId, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public Task<Result<LoadedContractTransferContext>> LoadForTransferEntityAsync(MemberPackageTransferHistory transferTicket, CancellationToken cancellationToken = default)
        => throw new NotImplementedException();

    public ElectronicContractSnapshot BuildRegistrationSnapshot(string contractNumber, DateOnly contractDate, string memberCode, string memberFullName, string memberEmail, string? memberPhoneNumber, string? memberNationalId, string? memberAddress, string? memberHealthNote, string? memberDateOfBirth, string? memberGender, string packageName, string packageCode, bool isPtPackage, string? trainerName, DateOnly startDate, DateOnly endDate, int? totalSessions, int bonusMonths, int bonusDays, int bonusSessions, decimal basePrice, decimal discountPercent, decimal discountAmount, decimal effectivePrice, bool applyVat, decimal vatPercent, decimal vatAmount, decimal finalTotalAmount, string? promotionName, string? couponCode, string? customTerms)
        => throw new NotImplementedException();

    public ElectronicContractSnapshot BuildRenewalSnapshot(string ticketCode, string originalContractNumber, int renewalNumber, DateOnly extensionDate, string memberCode, string memberFullName, string memberEmail, string? memberPhoneNumber, string? memberNationalId, string? memberAddress, string? memberHealthNote, string? memberDateOfBirth, string? memberGender, string packageName, string packageCode, bool isPtPackage, string? trainerName, DateOnly previousStartDate, DateOnly previousEndDate, DateOnly newStartDate, DateOnly newEndDate, int addedMonths, int addedDays, int addedSessions, decimal basePrice, decimal discountPercent, decimal discountAmount, decimal effectivePrice, bool applyVat, decimal vatPercent, decimal vatAmount, decimal finalTotalAmount, string? note)
        => throw new NotImplementedException();

    public ElectronicContractSnapshot BuildTransferSnapshot(string ticketCode, string sourceContractNumber, string newContractNumber, DateOnly transferDate, string sourceMemberCode, string sourceMemberFullName, string sourceMemberEmail, string? sourceMemberPhoneNumber, string? sourceMemberNationalId, string? sourceMemberAddress, string? sourceMemberHealthNote, string targetMemberCode, string targetMemberFullName, string targetMemberEmail, string? targetMemberPhoneNumber, string? targetMemberNationalId, string? targetMemberAddress, string? targetMemberHealthNote, string packageName, string packageCode, bool isPtPackage, string? sourceTrainerName, string? targetTrainerName, DateOnly newStartDate, DateOnly newEndDate, int remainingDays, int? remainingSessions, decimal transferFee, decimal trainerUpgradeFee, decimal transferredDebtAmount, string feePayer, bool applyVat, decimal vatPercent, decimal vatAmount, decimal finalTotalAmount, string? note)
        => throw new NotImplementedException();

    public string SerializeSnapshot(ElectronicContractSnapshot snapshot) => "{}";
    public ElectronicContractSnapshot? DeserializeSnapshot(string snapshotJson) => null;

    public GeneratedSigningToken GenerateToken(DateTime utcNow)
    {
        var raw = $"token-{Guid.NewGuid():N}";
        return new GeneratedSigningToken(raw, $"hash-{raw}", utcNow.AddHours(48), $"http://localhost:3000/vi/sign-contract/{raw}");
    }

    public string HashToken(string rawToken) => $"hash-{rawToken}";
    public string BuildSigningUrl(string rawToken) => $"http://localhost:3000/vi/sign-contract/{rawToken}";
    public string BuildVerifyUrl(string contractNumber) => $"http://localhost:3000/vi/verify-contract?code={contractNumber}";

    public Task<bool> IsActiveAsync(string documentType, Guid referenceId, string signerRole, CancellationToken cancellationToken = default)
        => Task.FromResult(false);

    public Task SetAsync(string documentType, Guid referenceId, string signerRole, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task DispatchSingleInvitationAndDisplayAsync(ElectronicContract contract, string memberEmail, string memberFullName, string memberCode, string packageName, decimal finalTotalAmount, string signingUrl, CancellationToken cancellationToken = default)
    {
        DispatchedInvitations++;
        return Task.CompletedTask;
    }

    public Task DispatchTransferInvitationAndDisplayAsync(ElectronicContract contract, string sourceMemberEmail, string sourceMemberFullName, string sourceMemberCode, string targetMemberEmail, string targetMemberFullName, string targetMemberCode, string packageName, decimal finalTotalAmount, string? primarySigningUrl, string? secondarySigningUrl, bool sendPrimaryEmail, bool sendSecondaryEmail, CancellationToken cancellationToken = default)
    {
        DispatchedInvitations++;
        return Task.CompletedTask;
    }

    public Task NotifyPartialSigningAsync(ElectronicContract contract, ElectronicContractSnapshot snapshot, string signerRole, string signerFullName, DateTime signedAtUtc, CancellationToken cancellationToken = default)
        => Task.CompletedTask;

    public Task NotifyFullSigningAndDispatchEmailsAsync(ElectronicContract contract, ElectronicContractSnapshot snapshot, string signerRole, DateTime signedAtUtc, string documentHashSha256, string verifyUrl, byte[] signedPdfBytes, CancellationToken cancellationToken = default)
        => Task.CompletedTask;
}
