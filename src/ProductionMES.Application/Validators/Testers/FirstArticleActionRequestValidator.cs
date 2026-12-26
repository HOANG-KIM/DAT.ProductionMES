using FluentValidation;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Validators.Testers;

/// <summary>Validator cho <see cref="FirstArticleActionRequest"/> (US-46).</summary>
public class FirstArticleActionRequestValidator : AbstractValidator<FirstArticleActionRequest>
{
    public FirstArticleActionRequestValidator()
    {
        RuleFor(x => x.WorkStationId).GreaterThan(0).WithMessage("Thiếu trạm làm việc.");
        RuleFor(x => x.TagCode)
            .NotEmpty().WithMessage("Thiếu mã tem hàng mẫu.")
            .MaximumLength(150).WithMessage("Mã tem tối đa 150 ký tự.");
    }
}
