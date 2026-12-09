using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class PackageErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Package.NotFound", "Không tìm thấy thông tin gói tập.");

    public static readonly Error InvalidTotalSessions =
        Error.Validation("Package.InvalidTotalSessions", "Gói tập PT phải có số buổi tập lớn hơn 0.");

    public static readonly Error InvalidPrice =
        Error.Validation("Package.InvalidPrice", "Vui lòng nhập giá của gói tập.");

    public static readonly Error CodeCollision =
        Error.Conflict("Package.CodeCollision", "Không thể sinh mã gói tập duy nhất. Vui lòng thử lại.");

    public static readonly Error CannotDeleteInUse =
        Error.Conflict("Package.CannotDeleteInUse", "Gói tập này hiện đang có hội viên sử dụng, không thể xóa.");
}
