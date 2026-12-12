using ProductionMES.Application.Abstractions.Persistence;
using ProductionMES.Application.DTOs.Testers;
using ProductionMES.Domain.Entities;
using ProductionMES.Domain.Enums;
using ProductionMES.Domain.Exceptions;

namespace ProductionMES.Application.Services.Testers;

/// <summary>Implementation <see cref="ITesterGoldenService"/> (US-35).</summary>
public class TesterGoldenService : ITesterGoldenService
{
    private readonly IUnitOfWork _unitOfWork;

    public TesterGoldenService(IUnitOfWork unitOfWork)
    {
        _unitOfWork = unitOfWork;
    }

    public async Task<TesterGoldenConfirmationStateDto> ConfirmAsync(
        int workStationId, string goldenCrc, int userId, string userName, CancellationToken cancellationToken = default)
    {
        if (userId <= 0 || string.IsNullOrWhiteSpace(userName))
        {
            throw new BusinessRuleException("Thiếu thông tin người xác nhận (yêu cầu đăng nhập Tổ trưởng hợp lệ).");
        }

        var gm = (goldenCrc ?? string.Empty).Trim().ToUpperInvariant();
        if (gm.Length == 0 || gm == "0000")
        {
            throw new BusinessRuleException("Máy chưa có mẫu chuẩn (GM = 0000) — cần Learn trước khi xác nhận.");
        }

        var station = await GetStationAsync(workStationId, cancellationToken);
        if (!station.UseArduino)
        {
            throw new BusinessRuleException("Trạm này không có máy thông điện — không có mẫu chuẩn để xác nhận.");
        }

        var (planStage, plan) = await FindRunningAsync(station, cancellationToken);
        if (planStage is null || plan is null)
        {
            throw new BusinessRuleException("Trạm chưa có kế hoạch nào đang Running — Áp dụng kế hoạch trước khi xác nhận mẫu chuẩn.");
        }

        var confirmation = new TesterGoldenConfirmation
        {
            WorkStationId = station.Id,
            ProductionPlanId = plan.Id,
            Model = plan.Model,
            Revision = plan.Revision,
            GoldenCrc = gm,
            ConfirmedByUserId = userId,
            ConfirmedByUserName = userName.Trim(),
            // Giờ local hệ thống, KHÔNG quy đổi UTC (API-Conventions.md mục 10).
            ConfirmedAtUtc = DateTime.Now,
        };

        await _unitOfWork.Repository<TesterGoldenConfirmation>().AddAsync(confirmation, cancellationToken);
        await _unitOfWork.SaveChangesAsync(cancellationToken);
        return ToDto(plan, confirmation);
    }

    public async Task<TesterGoldenConfirmationStateDto> GetStateAsync(int workStationId, CancellationToken cancellationToken = default)
    {
        var station = await GetStationAsync(workStationId, cancellationToken);
        var (planStage, plan) = await FindRunningAsync(station, cancellationToken);
        if (planStage is null || plan is null)
        {
            return new TesterGoldenConfirmationStateDto { HasRunningPlan = false };
        }

        var confirmations = await _unitOfWork.Repository<TesterGoldenConfirmation>().FindAsync(
            c => c.WorkStationId == station.Id && c.ProductionPlanId == plan.Id, cancellationToken);

        // Chỉ tính xác nhận lưu SAU lần Áp dụng gần nhất (áp dụng lại kế hoạch đã Paused phải xác nhận lại — AC1).
        var valid = confirmations
            .Where(c => planStage.AppliedAtUtc is null || c.ConfirmedAtUtc >= planStage.AppliedAtUtc)
            .OrderByDescending(c => c.ConfirmedAtUtc)
            .ThenByDescending(c => c.Id)
            .FirstOrDefault();

        return ToDto(plan, valid);
    }

    private async Task<WorkStation> GetStationAsync(int workStationId, CancellationToken cancellationToken)
        => await _unitOfWork.Repository<WorkStation>().GetByIdAsync(workStationId, cancellationToken)
            ?? throw new EntityNotFoundException($"Không tìm thấy trạm làm việc với Id = {workStationId}.");

    private async Task<(ProductionPlanStage? PlanStage, ProductionPlan? Plan)> FindRunningAsync(WorkStation station, CancellationToken cancellationToken)
    {
        var planStage = (await _unitOfWork.Repository<ProductionPlanStage>().FindAsync(
                x => x.LineId == station.LineId && x.StageId == station.StageId && x.PlanStatus == PlanStatus.Running, cancellationToken))
            .FirstOrDefault();
        if (planStage is null)
        {
            return (null, null);
        }

        var plan = await _unitOfWork.Repository<ProductionPlan>().GetByIdAsync(planStage.ProductionPlanId, cancellationToken);
        return (planStage, plan);
    }

    private static TesterGoldenConfirmationStateDto ToDto(ProductionPlan plan, TesterGoldenConfirmation? confirmation) => new()
    {
        HasRunningPlan = true,
        ProductionPlanId = plan.Id,
        Model = plan.Model,
        Revision = plan.Revision,
        ConfirmedGoldenCrc = confirmation?.GoldenCrc,
        ConfirmedByUserName = confirmation?.ConfirmedByUserName,
        ConfirmedAtUtc = confirmation?.ConfirmedAtUtc,
    };
}
