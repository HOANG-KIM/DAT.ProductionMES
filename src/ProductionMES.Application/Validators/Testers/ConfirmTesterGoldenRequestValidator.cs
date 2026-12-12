using FluentValidation;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Validators.Testers;

/// <summary>Validator cho <see cref="ConfirmTesterGoldenRequest"/> (US-35 AC1).</summary>
public class ConfirmTesterGoldenRequestValidator : AbstractValidator<ConfirmTesterGoldenRequest>
{
    public ConfirmTesterGoldenRequestValidator()
    {
        RuleFor(x => x.WorkStationId).GreaterThan(0).WithMessage("Thiếu trạm làm việc.");
        RuleFor(x => x.GoldenCrc)
            .NotEmpty().WithMessage("Thiếu GM (golden matrix CRC) của máy thông điện.")
            .MaximumLength(4).WithMessage("GM tối đa 4 ký tự.");
    }
}
