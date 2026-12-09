using FluentValidation;

namespace GymX.Application.Modules.Employees.Commands.AttendanceCheck;

public sealed class FaceCheckAttendanceCommandValidator : AbstractValidator<FaceCheckAttendanceCommand>
{
    public FaceCheckAttendanceCommandValidator()
    {
        RuleFor(x => x.ImageBytes)
            .NotNull().WithMessage("Dữ liệu ảnh khuôn mặt không được để trống.")
            .Must(bytes => bytes != null && bytes.Length > 0).WithMessage("Dữ liệu ảnh khuôn mặt không được rỗng.");
    }
}
