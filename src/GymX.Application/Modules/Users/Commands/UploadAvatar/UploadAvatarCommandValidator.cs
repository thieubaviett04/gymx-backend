using FluentValidation;
using GymX.Domain.Constants.Common;

namespace GymX.Application.Modules.Users.Commands.UploadAvatar;

public class UploadAvatarCommandValidator : AbstractValidator<UploadAvatarCommand>
{
    public UploadAvatarCommandValidator()
    {
        RuleFor(x => x.Length)
            .GreaterThan(0).WithMessage("File ảnh không được rỗng.")
            .LessThanOrEqualTo(FileUploadLimits.MaxImageFileSizeBytes).WithMessage("Dung lượng ảnh đại diện không được vượt quá 5MB.");

        RuleFor(x => x.FileName)
            .NotEmpty().WithMessage("Tên file không hợp lệ.")
            .Must(fileName =>
            {
                var ext = Path.GetExtension(fileName)?.ToLowerInvariant();
                return !string.IsNullOrEmpty(ext) && FileUploadLimits.AllowedImageExtensions.Contains(ext);
            }).WithMessage("Định dạng file không được hỗ trợ. Chỉ chấp nhận các định dạng: .jpg, .jpeg, .png, .webp.");

        RuleFor(x => x.ContentType)
            .Must(mime => !string.IsNullOrEmpty(mime) && FileUploadLimits.AllowedImageContentTypes.Contains(mime.ToLowerInvariant()))
            .WithMessage("Loại file không hợp lệ. Phải là file hình ảnh.");
    }
}
