using FluentValidation;

namespace GymX.Application.Modules.Packages.Commands.CreatePackage;

public class CreatePackageCommandValidator : AbstractValidator<CreatePackageCommand>
{
    public CreatePackageCommandValidator()
    {
        RuleFor(x => x.Name)
            .NotEmpty().WithMessage("Tên gói tập không được để trống.")
            .MaximumLength(100).WithMessage("Tên gói tập tối đa 100 ký tự.");

        When(x => x.Price.HasValue, () =>
        {
            RuleFor(x => x.Price!.Value)
                .GreaterThanOrEqualTo(0).WithMessage("Giá gói tập phải là số thực không âm.");
        });

        When(x => x.TotalSessions.HasValue, () =>
        {
            RuleFor(x => x.TotalSessions!.Value)
                .GreaterThan(0).WithMessage("Số buổi tập phải là số nguyên dương lớn hơn 0.");
        });

        RuleFor(x => x.DurationMonths)
            .GreaterThan(0).WithMessage("Thời hạn gói tập phải là số nguyên dương.");

        RuleFor(x => x.EffectiveStartDate)
            .GreaterThanOrEqualTo(DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7).AddDays(-1)))
            .WithMessage("Ngày bắt đầu áp dụng không được chọn ngày ở quá khứ.");

        RuleFor(x => x.EffectiveStartDate)
            .Must((command, effectiveStartDate) =>
            {
                if (command.Status == GymX.Domain.Constants.PackageStatus.Pending)
                {
                    return effectiveStartDate > DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
                }
                return true;
            })
            .WithName("effectiveStartDate")
            .WithMessage("Trạng thái chưa áp dụng không thể chọn ngày hiện tại, quá khứ.");

        RuleFor(x => x.EffectiveStartDate)
            .Must((command, effectiveStartDate) =>
            {
                if (command.Status == GymX.Domain.Constants.PackageStatus.Active)
                {
                    return effectiveStartDate <= DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));
                }
                return true;
            })
            .WithName("effectiveStartDate")
            .WithMessage("Trạng thái đang áp dụng không thể chọn ngày tương lai.");

        When(x => x.CategoryId.HasValue, () =>
        {
            RuleFor(x => x.CategoryId!.Value)
                .NotEmpty()
                .WithMessage("Mã loại hình gói tập không hợp lệ.");
        });

        When(x => !string.IsNullOrWhiteSpace(x.Status), () =>
        {
            RuleFor(x => x.Status!)
                .Must(GymX.Domain.Constants.PackageStatus.IsValid)
                .WithMessage("Trạng thái gói tập không hợp lệ (ACTIVE, PENDING, INACTIVE, DISCONTINUED).");
        });
    }
}
