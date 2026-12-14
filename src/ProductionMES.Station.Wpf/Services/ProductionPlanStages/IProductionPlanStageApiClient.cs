using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.ProductionPlanStages;

/// <summary>
/// Gọi <c>api/v1/production-plan-stages</c> và <c>api/v1/production-plans/{id}/stages</c> (US-05a/US-05b) — vòng
/// đời trạng thái theo cặp (Kế hoạch, Công đoạn). Trình tự công đoạn (US-03) KHÔNG còn ở đây — xem
/// <c>ILineStageSequenceApiClient</c>.
/// </summary>
public interface IProductionPlanStageApiClient
{
    /// <summary>Màn "Chọn kế hoạch" (US-05b AC2) — danh sách kế hoạch áp dụng cho (Line, Công đoạn).</summary>
    Task<IReadOnlyList<ProductionPlanStageSelectionDto>> GetByLineAndStageAsync(
        int lineId, int stageId, bool includeClosed = false, CancellationToken cancellationToken = default);

    /// <param name="testerLabelTemplateId">US-29 AC9: template tem QR cho công đoạn có trạm thông điện (bắt buộc ở lần áp dụng đầu — server kiểm tra).</param>
    /// <summary>US-05b AC6: <paramref name="pauseCurrentRunning"/> = true (chỉ gửi sau khi Tổ trưởng xác nhận) để server tự Tạm dừng kế hoạch đang chạy ở công đoạn này.</summary>
    Task<ProductionPlanStageDto> ApplyAsync(
        int productionPlanId, int stageId, int? testerLabelTemplateId = null, bool pauseCurrentRunning = false,
        CancellationToken cancellationToken = default);

    Task<ProductionPlanStageDto> PauseAsync(int productionPlanId, int stageId, CancellationToken cancellationToken = default);

    Task<ProductionPlanStageDto> CloseAsync(int productionPlanId, int stageId, bool confirm, CancellationToken cancellationToken = default);
}
