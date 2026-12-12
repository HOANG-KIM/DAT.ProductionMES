using FluentValidation;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.Validators.Testers;

/// <summary>Validator cho <see cref="SaveTesterGoldenRequest"/> (US-34 AC3).</summary>
public class SaveTesterGoldenRequestValidator : AbstractValidator<SaveTesterGoldenRequest>
{
    public SaveTesterGoldenRequestValidator()
    {
        RuleFor(x => x.GoldenCrc)
            .NotEmpty().WithMessage("Thiếu GM (golden matrix CRC).")
            .MaximumLength(4).WithMessage("GM tối đa 4 ký tự.");
        RuleFor(x => x.Pins).GreaterThanOrEqualTo(0).WithMessage("Số pin không hợp lệ.");
        RuleFor(x => x.Nets).NotNull().WithMessage("Thiếu NETS (rỗng nếu không pin nào thông nhau).")
            .MaximumLength(400).WithMessage("NETS tối đa 400 ký tự.");
        RuleFor(x => x.FirmwareVersion).MaximumLength(16);
        RuleFor(x => x.BootId).MaximumLength(8);
    }
}

/// <summary>Validator cho <see cref="RecordTesterTestLogRequest"/> (US-34 AC1/AC2).</summary>
public class RecordTesterTestLogRequestValidator : AbstractValidator<RecordTesterTestLogRequest>
{
    public RecordTesterTestLogRequestValidator()
    {
        RuleFor(x => x.Result)
            .Must(r => r is TesterTestResult.Ng or TesterTestResult.Rejected)
            .WithMessage("Chỉ ghi qua endpoint này kết quả NG hoặc REJECTED (dòng OK do server tự ghi khi lưu Scan).");
        RuleFor(x => x.TesterBootId)
            .NotEmpty().WithMessage("Thiếu BOOT id của máy thông điện.")
            .MaximumLength(8).WithMessage("BOOT id tối đa 8 ký tự.");
        RuleFor(x => x.TesterSeq).GreaterThan(0).WithMessage("SEQ kết quả của máy phải lớn hơn 0.");
        RuleFor(x => x.GoldenCrc)
            .NotEmpty().WithMessage("Thiếu GM (golden matrix CRC).")
            .MaximumLength(4).WithMessage("GM tối đa 4 ký tự.");
        RuleFor(x => x.Nets).MaximumLength(400).WithMessage("NETS tối đa 400 ký tự.");
        RuleFor(x => x.FirmwareVersion).MaximumLength(16);
        RuleFor(x => x.TagCode).MaximumLength(150);
        RuleFor(x => x.RejectReason).MaximumLength(500);
        RuleFor(x => x.RejectReason)
            .NotEmpty().WithMessage("Dòng REJECTED phải có lý do.")
            .When(x => x.Result == TesterTestResult.Rejected);
    }
}
