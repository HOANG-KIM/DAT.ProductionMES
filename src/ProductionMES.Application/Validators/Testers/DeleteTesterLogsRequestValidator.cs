using FluentValidation;
using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Validators.Testers;

/// <summary>Validator cho <see cref="DeleteTesterLogsRequest"/> (US-44 AC5/AC6).</summary>
public class DeleteTesterLogsRequestValidator : AbstractValidator<DeleteTesterLogsRequest>
{
    public const int MaxIds = 500;

    public DeleteTesterLogsRequestValidator()
    {
        RuleFor(x => x.Ids)
            .NotEmpty().WithMessage("Chưa chọn dòng log nào để xoá.")
            .Must(ids => ids is null || ids.Count <= MaxIds).WithMessage($"Mỗi lần chỉ xoá tối đa {MaxIds} dòng.");
        RuleForEach(x => x.Ids).GreaterThan(0).WithMessage("Id dòng log không hợp lệ.");
        RuleFor(x => x.Reason)
            .NotEmpty().WithMessage("Lý do xoá là bắt buộc.")
            .Must(r => !string.IsNullOrWhiteSpace(r)).WithMessage("Lý do xoá là bắt buộc.")
            .MaximumLength(200).WithMessage("Lý do xoá tối đa 200 ký tự.");
    }
}
