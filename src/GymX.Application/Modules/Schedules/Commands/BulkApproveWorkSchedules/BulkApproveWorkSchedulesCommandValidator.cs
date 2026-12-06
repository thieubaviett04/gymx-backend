using FluentValidation;

namespace GymX.Application.Modules.Schedules.Commands.BulkApproveWorkSchedules;

public class BulkApproveWorkSchedulesCommandValidator : AbstractValidator<BulkApproveWorkSchedulesCommand>
{
    public BulkApproveWorkSchedulesCommandValidator()
    {
        RuleFor(x => x.Ids)
            .NotEmpty().WithMessage("Danh sách ID ca cần duyệt không được để trống.")
            .Must(x => x.Count <= 500).WithMessage("Số lượng ca duyệt tối đa mỗi lần là 500.");
    }
}
