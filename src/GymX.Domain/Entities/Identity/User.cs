using GymX.Domain.Common.Models;
using GymX.Domain.Contracts;
using GymX.Domain.Constants;


namespace GymX.Domain.Entities.Identity
{
    // Entity trung tâm — hỗ trợ đăng nhập Email/Password + Google, có soft delete
    public class User : EntityAuditBase, ISoftDelete
    {
        public string? Email { get; private set; }

        // PasswordHash là null khi user chỉ dùng Google OAuth
        public string? PasswordHash { get; private set; }
        public string? GoogleId { get; private set; }
        public string FullName { get; private set; } = string.Empty;
        public DateOnly? DateOfBirth { get; private set; }
        public string? Gender { get; private set; }
        public string? PhoneNumber { get; private set; }
        public string? Address { get; private set; }
        public string? AvatarUrl { get; private set; }
        public string Status { get; private set; } = AccountStatus.PendingVerification;
        public DateTime? EmailVerifiedAt { get; private set; }

        // ISoftDelete — SoftDeleteInterceptor tự set IsDeleted=true thay vì xóa khỏi DB
        public bool IsDeleted { get; set; }
        public DateTime? DeletedDate { get; set; }

        // Navigations: 1 User có nhiều role, nhiều token
        public ICollection<UserRole> UserRoles { get; private set; } = [];
        public ICollection<RefreshToken> RefreshTokens { get; private set; } = [];
        public ICollection<PasswordResetToken> PasswordResetTokens { get; private set; } = [];
        protected User() { }

        // Tạo user đăng ký bằng Email (hoặc hội viên tạo nhanh không cần Email) — status mặc định là PENDING_VERIFICATION
        public static User CreateWithPassword(string? email, string fullName, string passwordHash) =>
            new() { Email = email, FullName = fullName, PasswordHash = passwordHash };

        // Tạo user qua Google — email Google đã xác thực nên set ACTIVE ngay
        public static User CreateWithGoogle(string email, string fullName, string googleId, string? avatarUrl) =>
            new()
            {
                Email = email,
                FullName = fullName,
                GoogleId = googleId,
                AvatarUrl = avatarUrl,
                Status = AccountStatus.Active,
                EmailVerifiedAt = DateTime.UtcNow
            };

        // Gọi khi user click link xác thực email — chuyển trạng thái sang ACTIVE
        public void VerifyEmail()
        {
            EmailVerifiedAt = DateTime.UtcNow;
            Status = AccountStatus.Active;
        }

        // Cập nhật mật khẩu mới sau khi reset — chỉ thay hash, không lưu plaintext
        public void UpdatePassword(string newPasswordHash) =>
            PasswordHash = newPasswordHash;

        // Cập nhật thông tin cá nhân cơ bản
        public void UpdateProfile(string? phoneNumber, string? gender, DateOnly? dateOfBirth, string? address = null)
        {
            PhoneNumber = phoneNumber;
            Gender = gender;
            DateOfBirth = dateOfBirth;
            Address = address;
        }

        public void UpdateProfileInfo(string fullName, string? phoneNumber, string? gender, DateOnly? dateOfBirth, string? address)
        {
            FullName = fullName;
            PhoneNumber = phoneNumber;
            Gender = gender;
            DateOfBirth = dateOfBirth;
            Address = address;
        }

        public void UpdatePartialProfileInfo(string? fullName, string? phoneNumber, string? gender, DateOnly? dateOfBirth, string? address)
        {
            if (!string.IsNullOrWhiteSpace(fullName))
            {
                FullName = fullName.Trim();
            }

            if (!string.IsNullOrWhiteSpace(phoneNumber))
            {
                PhoneNumber = phoneNumber.Trim();
            }

            if (!string.IsNullOrWhiteSpace(gender))
            {
                Gender = gender.ToUpperInvariant();
            }

            if (dateOfBirth.HasValue)
            {
                DateOfBirth = dateOfBirth.Value;
            }

            if (address is not null)
            {
                Address = address.Trim();
            }
        }

        public void UpdateAvatar(string? avatarUrl)
        {
            AvatarUrl = avatarUrl;
        }

        public void UpdateEmail(string email)
        {
            Email = email;
        }

        public void Deactivate()
        {
            Status = AccountStatus.Inactive;
            IsDeleted = true;
            DeletedDate = DateTime.UtcNow;
        }

        public void Activate()
        {
            Status = AccountStatus.Active;
            IsDeleted = false;
            DeletedDate = null;
        }

        public void SetAccountStatus(string status)
        {
            Status = status;
        }

        public void AssignRole(Guid roleId)
        {
            if (UserRoles.Any(ur => ur.RoleId == roleId)) return;
            UserRoles.Add(UserRole.Create(Id, roleId));
        }

        public void RemoveRole(Guid roleId)
        {
            var userRole = UserRoles.FirstOrDefault(ur => ur.RoleId == roleId);
            if (userRole is not null)
            {
                UserRoles.Remove(userRole);
            }
        }

        public Result CanLogin()
        {
            return Status switch
            {
                AccountStatus.Active => Result.Success(),
                AccountStatus.PendingVerification => Result.Failure(Error.Forbidden("Auth.UnverifiedEmail", "Tài khoản chưa được xác thực. Vui lòng xác thực mã OTP gửi về email.")),
                AccountStatus.Locked => Result.Failure(Error.Forbidden("Auth.AccountLocked", "Tài khoản đã bị khóa. Vui lòng liên hệ quản trị viên.")),
                AccountStatus.Inactive => Result.Failure(Error.Forbidden("Auth.AccountInactive", "Tài khoản đã bị vô hiệu hóa. Vui lòng liên hệ quản trị viên.")),
                
                _=> Result.Failure(Error.Forbidden("Auth.InvalidStatus", "Trạng thái tài khoản không hợp lệ.")),
            };
        }
    }
}
