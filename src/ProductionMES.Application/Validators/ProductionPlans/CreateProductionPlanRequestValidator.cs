using FluentValidation;
using ProductionMES.Application.DTOs.ProductionPlans;

namespace ProductionMES.Application.Validators.ProductionPlans;

public class CreateProductionPlanRequestValidator : AbstractValidator<CreateProductionPlanRequest>
{
    public CreateProductionPlanRequestValidator()
    {
        RuleFor(x => x.LineId)
            .GreaterThan(0).WithMessage("Phải chọn 1 Line hợp lệ.");

        RuleFor(x => x.Customer)
            .NotEmpty().WithMessage("Khách hàng không được để trống.")
            .MaximumLength(200).WithMessage("Khách hàng tối đa 200 ký tự.");

        RuleFor(x => x.Model)
            .NotEmpty().WithMessage("Model không được để trống.")
            .MaximumLength(200).WithMessage("Model tối đa 200 ký tự.");

        RuleFor(x => x.Lot)
            .NotEmpty().WithMessage("Lot không được để trống.")
            .MaximumLength(100).WithMessage("Lot tối đa 100 ký tự.");

        // US-32 AC1 (05/12/2026): Revision BẮT BUỘC (thay US-05 AC2 cũ "có thể để trống") — in nối sau Model trên
        // tem QR thông điện và hiển thị trên Andon.
        RuleFor(x => x.Revision)
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Revision không được để trống.")
            .MaximumLength(50).WithMessage("Revision tối đa 50 ký tự.");

        RuleFor(x => x.PlannedQuantity)
            .GreaterThan(0).WithMessage("Số lượng kế hoạch phải lớn hơn 0.");

        RuleFor(x => x.TaktTimeSeconds)
            .GreaterThan(0).WithMessage("Takt time phải lớn hơn 0.");

        RuleFor(x => x.StartTime)
            .NotEqual(default(DateTime)).WithMessage("Thời gian bắt đầu không được để trống.");

        RuleFor(x => x.OperatorNames)
            // US-39: bắt buộc hay không phụ thuộc công đoạn có thuộc trình tự Line (cần tra DB) -> kiểm tra ở Service.
            .MaximumLength(500).WithMessage("Tên nhân viên vận hành tối đa 500 ký tự.");

        // US-05 AC7 (=US-21a AC1): "bắt buộc khi Lot hoàn toàn mới" cần tra DB (Service, không validate ở đây) —
        // chỉ ràng buộc format thuần túy: nếu CÓ nhập thì phải > 0.
        RuleFor(x => x.LotTotalQuantity)
            .GreaterThan(0).When(x => x.LotTotalQuantity.HasValue)
            .WithMessage("Tổng số lượng Lot phải lớn hơn 0.");
    }
}
