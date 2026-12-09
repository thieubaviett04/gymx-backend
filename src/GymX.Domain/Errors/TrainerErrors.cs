using GymX.Domain.Common.Models;

namespace GymX.Domain.Errors;

public static class TrainerErrors
{
    public static readonly Error NotFound =
        Error.NotFound("Trainer.NotFound", "Không tìm thấy thông tin huấn luyện viên (PT).");
}
