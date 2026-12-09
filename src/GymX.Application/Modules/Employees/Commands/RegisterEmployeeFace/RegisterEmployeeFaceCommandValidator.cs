using FluentValidation;
using GymX.Domain.Constants.Common;

namespace GymX.Application.Modules.Employees.Commands.RegisterEmployeeFace;

public class RegisterEmployeeFaceCommandValidator : AbstractValidator<RegisterEmployeeFaceCommand>
{
    public RegisterEmployeeFaceCommandValidator()
    {
        RuleFor(x => x.EmployeeId)
            .NotEmpty().WithMessage("Mã định danh nhân viên không được để trống.");

        RuleFor(x => x.FileSize)
            .GreaterThan(0).WithMessage("File ảnh không được rỗng.")
            .LessThanOrEqualTo(FileUploadLimits.MaxImageFileSizeBytes).WithMessage("Dung lượng ảnh khuôn mặt không được vượt quá 5MB.");

        RuleFor(x => x.ImageBytes)
            .NotNull().WithMessage("Dữ liệu ảnh không được để trống.")
            .Must(bytes => bytes != null && bytes.Length > 0).WithMessage("Dữ liệu ảnh không được rỗng.");

        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("Tên file không hợp lệ.")
            .Must(fileName =>
            {
                var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
                return !string.IsNullOrEmpty(ext) && FileUploadLimits.AllowedImageExtensions.Contains(ext);
            }).WithMessage("Định dạng file không được hỗ trợ. Chỉ chấp nhận các định dạng: .jpg, .jpeg, .png, .webp.");

        RuleFor(x => x.ContentType)
            .Must(mime => !string.IsNullOrEmpty(mime) && FileUploadLimits.AllowedImageContentTypes.Contains(mime.ToLowerInvariant()))
            .WithMessage("Loại tệp không hợp lệ. Phải là file hình ảnh (JPG, PNG, WEBP).");
    }
}
