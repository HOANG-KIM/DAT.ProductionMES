using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.ProductionPlans;

/// <summary>
/// DTO trả về cho client, đại diện 1 kế hoạch sản xuất (US-05, cập nhật FR-05 13/08/2026). KHÔNG có trạng thái
/// vòng đời ở đây — trạng thái (Draft/Running/Paused/Completed/Cancelled) gắn theo cặp (Kế hoạch, Công đoạn),
/// xem <see cref="ProductionPlanStages.ProductionPlanStageDto.PlanStatus"/> (US-05a).
/// </summary>
public class ProductionPlanDto
{
    public int Id { get; set; }

    public int LineId { get; set; }

    public string Customer { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public string? Revision { get; set; }

    public int PlannedQuantity { get; set; }

    public decimal TaktTimeSeconds { get; set; }

    public DateTime StartTime { get; set; }

    /// <summary>US-39: người vận hành của công đoạn <see cref="StageId"/> (rỗng = chưa khai báo / không có StageId).</summary>
    public string OperatorNames { get; set; } = string.Empty;

    /// <summary>US-39: công đoạn mà <see cref="OperatorNames"/> thuộc về (echo lại tham số stageId đã gửi); null nếu không gửi.</summary>
    public int? StageId { get; set; }

    /// <summary>
    /// US-40: trạng thái vòng đời của cặp (kế hoạch, <see cref="StageId"/>) — chưa có bản ghi = Draft; null nếu
    /// không gửi stageId. Chỉ để hiển thị/lọc ở danh sách, nguồn sự thật vẫn là <c>ProductionPlanStage.PlanStatus</c>.
    /// </summary>
    public PlanStatus? PlanStatus { get; set; }

    /// <summary>
    /// Sản lượng chuẩn theo giờ = 3600 / Takt time (FR-06/US-06/AC-04) — giá trị dẫn xuất, tính lúc map
    /// Entity → DTO, không lưu cột riêng trong DB.
    /// </summary>
    public decimal StandardQuantityPerHour { get; set; }

    /// <summary>
    /// US-05 AC7/AC9 (=US-21a) — "Tổng số lượng Lot" hiện có của <see cref="Lot"/> (đọc từ entity
    /// <c>Domain.Entities.Lot</c>, nhập tay) — <c>null</c> = "Chưa xác định". Hiển thị lại tự động khi mở kế
    /// hoạch để sửa (AC2 US-21a), không bắt nhập lại.
    /// </summary>
    public int? LotTotalQuantity { get; set; }
}
