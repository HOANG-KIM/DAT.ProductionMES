using FluentValidation;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Validators.Testers;

/// <summary>Validator cho <see cref="IssueTesterLabelRequest"/> (US-29/AC10).</summary>
public class IssueTesterLabelRequestValidator : AbstractValidator<IssueTesterLabelRequest>
{
    public IssueTesterLabelRequestValidator()
    {
        RuleFor(x => x.TesterBootId).NotEmpty().MaximumLength(32).WithMessage("BOOT của máy là bắt buộc (tối đa 32 ký tự).");
        RuleFor(x => x.TesterSeq).GreaterThan(0).WithMessage("SEQ của kết quả máy phải lớn hơn 0.");
        RuleFor(x => x.TestEndedAt).NotEmpty().WithMessage("Thời điểm kết thúc kiểm tra là bắt buộc.");
        RuleFor(x => x.GoldenCrc).MaximumLength(4).WithMessage("GM tối đa 4 ký tự.");
        RuleFor(x => x.Nets).MaximumLength(400).WithMessage("NETS tối đa 400 ký tự.");
        RuleFor(x => x.FirmwareVersion).MaximumLength(16).WithMessage("Phiên bản firmware tối đa 16 ký tự.");
    }
}
