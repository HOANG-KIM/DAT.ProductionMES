using FluentValidation;
using ProductionMES.Application.DTOs.QrLabels;

namespace ProductionMES.Application.Validators.QrLabels;

/// <summary>Validator cho <see cref="UpdateQrLabelConfigRequest"/> (US-29/AC7) — mã chỉ gồm chữ/số (không có ký tự phân cách <c>/</c>, <c>-</c>) để chuỗi QR luôn giải mã được.</summary>
public class UpdateQrLabelConfigRequestValidator : AbstractValidator<UpdateQrLabelConfigRequest>
{
    private const string CodePattern = "^[A-Za-z0-9]+$";

    public UpdateQrLabelConfigRequestValidator()
    {
        RuleFor(x => x.Settings).NotNull().SetValidator(new QrLabelSettingsDtoValidator());

        RuleForEach(x => x.LineCodes).ChildRules(entry => entry.RuleFor(e => e.Code)
            .Matches(CodePattern).MaximumLength(20).When(e => !string.IsNullOrWhiteSpace(e.Code))
            .WithMessage("Mã Line chỉ gồm chữ và số, tối đa 20 ký tự."));

        RuleForEach(x => x.StationCodes).ChildRules(entry => entry.RuleFor(e => e.Code)
            .Matches(CodePattern).MaximumLength(20).When(e => !string.IsNullOrWhiteSpace(e.Code))
            .WithMessage("Số hiệu thiết bị chỉ gồm chữ và số, tối đa 20 ký tự."));
    }

    private sealed class QrLabelSettingsDtoValidator : AbstractValidator<QrLabelSettingsDto>
    {
        public QrLabelSettingsDtoValidator()
        {
            RuleFor(x => x.IndustryCode).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Mã ngành hàng bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.SupplierCode).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Mã nhà cung cấp bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.ClassificationCode).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Mã phân loại bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.ProductionPlaceCode).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Nơi sản xuất bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.ItemCount).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Số hạng mục bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.InspectionItemCode).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Mã hạng mục kiểm tra bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.MeasuredValue).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Giá trị đo bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.UpperLimit).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Giới hạn trên bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.LowerLimit).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Giới hạn dưới bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.ReworkHistory).NotEmpty().Matches(CodePattern).MaximumLength(20).WithMessage("Lịch sử rework bắt buộc, chỉ chữ/số, tối đa 20 ký tự.");
            RuleFor(x => x.YearCodeBaseYear).InclusiveBetween(2000, 2100).WithMessage("Năm bắt đầu của mã năm phải trong khoảng 2000-2100.");
        }
    }
}
