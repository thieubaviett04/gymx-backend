using System.Linq.Expressions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Contracts.Commands.RegisterMemberPackage;
using GymX.Application.Modules.Contracts.DTOs.Response;
using GymX.Application.Modules.ContractRenewals.Commands.RenewMemberPackage;
using GymX.Application.Modules.ContractTransfers.DTOs.Response;
using GymX.Application.Modules.Invoices.DTOs.Response;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Packages.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Constants.Contracts;
using GymX.Domain.Constants.Finance;
using GymX.Domain.Entities.Finance;
using GymX.Domain.Entities.Members;
using GymX.Domain.Entities.Packages;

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

        var handler = new RenewMemberPackageCommandHandler(
            memberRepo,
            memberPackageRepo,
            packageRepo,
            invoiceRepo,
            new FakeRenewalHistoryRepo(),
            new FakePaymentService(),
            currentUserService,
            new FakeNotificationService(),
            unitOfWork);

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
        Assert.Equal(1100000, result.Value.Price);
        Assert.Equal(MemberPackageStatus.Active, result.Value.Status);

        Assert.Single(invoiceRepo.SavedInvoices);
        var invoice = invoiceRepo.SavedInvoices[0];
        Assert.Equal(InvoiceStatus.Paid, invoice.Status);
        Assert.Equal(600000, invoice.TotalAmount);
        Assert.Equal(staffUserId, invoice.CreatorId);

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
