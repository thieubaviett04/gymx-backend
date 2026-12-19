using System.Linq.Expressions;
using GymX.Application.Common.Interfaces;
using GymX.Application.Common.Interfaces.Authencation;
using GymX.Application.Common.Interfaces.Repositories;
using GymX.Application.Modules.Members.Commands.CreateMember;
using GymX.Application.Modules.Members.DTOs.Request;
using GymX.Application.Modules.Members.DTOs.Response;
using GymX.Application.Modules.Users.DTOs.Response;
using GymX.Domain.Common.Models;
using GymX.Domain.Constants;
using GymX.Domain.Entities.Identity;
using GymX.Domain.Entities.Members;

namespace GymX.Application.Tests.Modules.Members;

public class CreateMemberTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Validator_ShouldPass_WhenEmailIsOmittedOrWhitespace(string? email)
    {
        var validator = new CreateMemberCommandValidator();
        var command = CreateMemberCommand.FromRequest(new CreateMemberRequest
        {
            FullName = "Nguyen Van A",
            PhoneNumber = "0912345678",
            Email = email
        });

        var result = validator.Validate(command);

        Assert.True(result.IsValid);
        Assert.Null(command.Email);
    }

    [Fact]
    public void Validator_ShouldFail_WhenEmailIsProvidedWithInvalidFormat()
    {
        var validator = new CreateMemberCommandValidator();
        var command = CreateMemberCommand.FromRequest(new CreateMemberRequest
        {
            FullName = "Nguyen Van A",
            PhoneNumber = "0912345678",
            Email = "not-an-email"
        });

        var result = validator.Validate(command);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.PropertyName == nameof(command.Email));
    }

    [Fact]
    public void Validator_ShouldPass_WhenEmailIsValid()
    {
        var validator = new CreateMemberCommandValidator();
        var command = CreateMemberCommand.FromRequest(new CreateMemberRequest
        {
            FullName = "Nguyen Van A",
            PhoneNumber = "0912345678",
            Email = "  Member@GymX.VN  "
        });

        var result = validator.Validate(command);

        Assert.True(result.IsValid);
        Assert.Equal("member@gymx.vn", command.Email);
    }

    [Fact]
    public async Task Handler_ShouldCreateMemberWithoutEmail_AndSkipEmailDuplicateCheck()
    {
        var userRepo = new InMemoryUserRepo();
        var memberRepo = new InMemoryMemberRepo(userRepo);
        var roleRepo = new InMemoryRoleRepo();
        var handler = new CreateMemberCommandHandler(
            memberRepo,
            userRepo,
            roleRepo,
            new StubPasswordHasher(),
            new FakeNotificationService(),
            new StubUnitOfWork());

        var command = CreateMemberCommand.FromRequest(new CreateMemberRequest
        {
            FullName = "Tran Thi B",
            PhoneNumber = "0988777666",
            Email = null
        });

        var result = await handler.Handle(command, CancellationToken.None);

        Assert.True(result.IsSuccess);
        Assert.Equal(0, userRepo.GetByEmailCallCount);
        Assert.Null(result.Value.Email);
        Assert.Equal("Tran Thi B", result.Value.FullName);
        Assert.Equal("0988777666", result.Value.PhoneNumber);
        Assert.Single(userRepo.Users);
        Assert.Null(userRepo.Users[0].Email);
    }

    [Fact]
    public async Task Handler_ShouldAllowMultipleMembersWithoutEmail()
    {
        var userRepo = new InMemoryUserRepo();
        var memberRepo = new InMemoryMemberRepo(userRepo);
        var roleRepo = new InMemoryRoleRepo();
        var handler = new CreateMemberCommandHandler(
            memberRepo,
            userRepo,
            roleRepo,
            new StubPasswordHasher(),
            new FakeNotificationService(),
            new StubUnitOfWork());

        var first = await handler.Handle(
            CreateMemberCommand.FromRequest(new CreateMemberRequest
            {
                FullName = "Member One",
                PhoneNumber = "0900000001",
                Email = ""
            }),
            CancellationToken.None);

        var second = await handler.Handle(
            CreateMemberCommand.FromRequest(new CreateMemberRequest
            {
                FullName = "Member Two",
                PhoneNumber = "0900000002",
                Email = "   "
            }),
            CancellationToken.None);

        Assert.True(first.IsSuccess);
        Assert.True(second.IsSuccess);
        Assert.Equal(2, userRepo.Users.Count);
        Assert.All(userRepo.Users, u => Assert.Null(u.Email));
    }

    [Fact]
    public async Task Handler_ShouldReturnConflict_WhenProvidedEmailAlreadyExists()
    {
        var userRepo = new InMemoryUserRepo();
        var existingUser = User.CreateWithPassword("taken@gymx.vn", "Existing", "hash");
        await userRepo.AddAsync(existingUser);

        var memberRepo = new InMemoryMemberRepo(userRepo);
        var roleRepo = new InMemoryRoleRepo();
        var handler = new CreateMemberCommandHandler(
            memberRepo,
            userRepo,
            roleRepo,
            new StubPasswordHasher(),
            new FakeNotificationService(),
            new StubUnitOfWork());

        var result = await handler.Handle(
            CreateMemberCommand.FromRequest(new CreateMemberRequest
            {
                FullName = "New Member",
                PhoneNumber = "0900000003",
                Email = "TAKEN@gymx.vn"
            }),
            CancellationToken.None);

        Assert.False(result.IsSuccess);
        Assert.Equal("User.EmailExists", result.Error.Code);
    }

    private sealed class InMemoryUserRepo : IUserRepository
    {
        public List<User> Users { get; } = [];
        public int GetByEmailCallCount { get; private set; }

        public Task<User?> GetByEmailAsync(string email, CancellationToken cancellationToken = default)
        {
            GetByEmailCallCount++;
            return Task.FromResult(Users.FirstOrDefault(u => u.Email == email && !u.IsDeleted));
        }

        public Task<User?> GetByPhoneNumberAsync(string phoneNumber, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(u => u.PhoneNumber == phoneNumber && !u.IsDeleted));

        public Task<User?> GetByGoogleIdAsync(string googleId, CancellationToken cancellationToken = default)
            => Task.FromResult<User?>(null);

        public Task<List<string>> GetUserRolesAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<List<string>>([RoleCode.Member]);

        public Task<UserProfileDto?> GetFullProfileAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<UserProfileDto?>(null);

        public Task<User?> GetUserWithRolesByIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(u => u.Id == userId));

        public Task<IReadOnlyList<Guid>> GetActiveUserIdsByRoleAsync(string roleCode, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<IReadOnlyList<Guid>> GetActiveDeskReceptionistUserIdsAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Guid>>([]);

        public Task<Dictionary<Guid, (List<string> Roles, bool HasEmployeeProfile)>> GetNotificationAudiencesByUserIdsAsync(
            IEnumerable<Guid> userIds,
            CancellationToken cancellationToken = default)
            => Task.FromResult(new Dictionary<Guid, (List<string> Roles, bool HasEmployeeProfile)>());

        public Task<(string FullName, List<string> Roles)?> GetActorSummaryAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<(string FullName, List<string> Roles)?>(null);

        public Task<bool> HasEmployeeProfileAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<User?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(u => u.Id == id));

        public Task<IReadOnlyList<User>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<User>>(Users);

        public Task AddAsync(User entity, CancellationToken cancellationToken = default)
        {
            Users.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<User> entities, CancellationToken cancellationToken = default)
        {
            Users.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(User entity) { }
        public void Delete(User entity) => Users.Remove(entity);
        public Task<IReadOnlyList<User>> FindAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<User>>(Users.Where(predicate.Compile()).ToList());
        public Task<User?> FirstOrDefaultAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.FirstOrDefault(predicate.Compile()));
        public Task<int> CountAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Count(predicate.Compile()));
        public Task<bool> AnyAsync(Expression<Func<User, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(Users.Any(predicate.Compile()));
    }

    private sealed class InMemoryMemberRepo(InMemoryUserRepo userRepo) : IMemberRepository
    {
        private readonly List<Member> _members = [];

        public Task<Member?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.FirstOrDefault(m => m.Id == id));

        public Task<IReadOnlyList<Member>> GetAllAsync(CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(_members);

        public Task AddAsync(Member entity, CancellationToken cancellationToken = default)
        {
            _members.Add(entity);
            return Task.CompletedTask;
        }

        public Task AddRangeAsync(IEnumerable<Member> entities, CancellationToken cancellationToken = default)
        {
            _members.AddRange(entities);
            return Task.CompletedTask;
        }

        public void Update(Member entity) { }
        public void Delete(Member entity) => _members.Remove(entity);
        public Task<IReadOnlyList<Member>> FindAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Member>>(_members.Where(predicate.Compile()).ToList());
        public Task<Member?> FirstOrDefaultAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.FirstOrDefault(predicate.Compile()));
        public Task<int> CountAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.Count(predicate.Compile()));
        public Task<bool> AnyAsync(Expression<Func<Member, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.Any(predicate.Compile()));
        public Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(string? search, string? status, int pageIndex, int pageSize, string? customerSource = null, string? attendanceLevel = null, string? debtStatus = null, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<MemberSummaryDto>([], 0, pageIndex, pageSize));
        public Task<MemberFaceDetailDto?> GetMemberFaceDetailAsync(Guid memberId, CancellationToken cancellationToken = default)
            => Task.FromResult<MemberFaceDetailDto?>(null);

        public Task<Member?> GetByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.FirstOrDefault(m => m.UserId == userId));

        public Task<MemberProfileDto?> GetProfileByUserIdAsync(Guid userId, CancellationToken cancellationToken = default)
            => Task.FromResult<MemberProfileDto?>(null);

        public Task<string> GenerateNextMemberCodeAsync(CancellationToken cancellationToken = default)
            => Task.FromResult($"HV{_members.Count + 1:D4}");

        public Task<bool> HasActiveMemberPackageAsync(Guid memberId, CancellationToken cancellationToken = default)
            => Task.FromResult(false);

        public Task<Member?> GetByMemberCodeAsync(string memberCode, CancellationToken cancellationToken = default)
            => Task.FromResult(_members.FirstOrDefault(m => m.MemberCode == memberCode));

        public Task<List<Member>> GetViolationSuspendedMembersAsync(CancellationToken cancellationToken = default)
            => Task.FromResult(_members.Where(m => m.MemberStatus == GymX.Domain.Constants.MemberStatus.Suspended).ToList());

        public Task<PagedResult<MemberSummaryDto>> GetMembersPagedAsync(string? search, string? status, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<MemberSummaryDto>([], 0, pageIndex, pageSize));

        public Task<MemberDetailDto?> GetMemberDetailByIdAsync(Guid memberId, CancellationToken cancellationToken = default)
        {
            var member = _members.FirstOrDefault(m => m.Id == memberId);
            if (member is null) return Task.FromResult<MemberDetailDto?>(null);
            var user = userRepo.Users.First(u => u.Id == member.UserId);
            return Task.FromResult<MemberDetailDto?>(new MemberDetailDto
            {
                Id = member.Id,
                UserId = user.Id,
                MemberCode = member.MemberCode,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNumber = user.PhoneNumber,
                Status = member.MemberStatus,
                JoinedAt = member.JoinDate.ToString("yyyy-MM-dd"),
                CreatedDate = member.CreatedDate
            });
        }

        public Task<PagedResult<MemberCheckinDto>> GetCheckinHistoryPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<MemberCheckinDto>([], 0, pageIndex, pageSize));

        public Task<PagedResult<MemberTransactionDto>> GetTransactionsPagedAsync(Guid memberId, int pageIndex, int pageSize, CancellationToken cancellationToken = default)
            => Task.FromResult(new PagedResult<MemberTransactionDto>([], 0, pageIndex, pageSize));
    }

    private sealed class InMemoryRoleRepo : IRoleRepository
    {
        private readonly Role _memberRole = Role.Create(RoleCode.Member, "Hội viên");

        public Task<Role?> GetByCodeAsync(string code, CancellationToken cancellationToken = default)
            => Task.FromResult<Role?>(code == RoleCode.Member ? _memberRole : null);

        public Task<Role?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default) => Task.FromResult<Role?>(null);
        public Task<IReadOnlyList<Role>> GetAllAsync(CancellationToken cancellationToken = default) => Task.FromResult<IReadOnlyList<Role>>([_memberRole]);
        public Task AddAsync(Role entity, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task AddRangeAsync(IEnumerable<Role> entities, CancellationToken cancellationToken = default) => Task.CompletedTask;
        public void Update(Role entity) { }
        public void Delete(Role entity) { }
        public Task<IReadOnlyList<Role>> FindAsync(Expression<Func<Role, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<IReadOnlyList<Role>>([.. new[] { _memberRole }.Where(predicate.Compile())]);
        public Task<Role?> FirstOrDefaultAsync(Expression<Func<Role, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult<Role?>(predicate.Compile()(_memberRole) ? _memberRole : null);
        public Task<int> CountAsync(Expression<Func<Role, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(predicate.Compile()(_memberRole) ? 1 : 0);
        public Task<bool> AnyAsync(Expression<Func<Role, bool>> predicate, CancellationToken cancellationToken = default)
            => Task.FromResult(predicate.Compile()(_memberRole));
    }

    private sealed class StubPasswordHasher : IPasswordHasher
    {
        public string Hash(string password) => $"hashed:{password}";
        public bool Verify(string password, string passwordHash) => passwordHash == $"hashed:{password}";
    }

    private sealed class StubUnitOfWork : IUnitOfWork
    {
        public Task<int> SaveChangesAsync(CancellationToken cancellationToken = default) => Task.FromResult(1);
        public Task BeginTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task CommitTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task RollbackTransactionAsync(CancellationToken cancellationToken = default) => Task.CompletedTask;
        public Task ExecuteInTransactionAsync(Func<Task> action, CancellationToken cancellationToken = default) => action();
    }
}

