namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>ProductionPlanDto</c> phía backend (US-05).</summary>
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

    /// <summary>US-39: người vận hành của công đoạn <see cref="StageId"/> (cặp Kế hoạch, Công đoạn) — rỗng nếu chưa khai báo.</summary>
    public string OperatorNames { get; set; } = string.Empty;

    /// <summary>US-39: công đoạn mà <see cref="OperatorNames"/> thuộc về (server echo lại stageId đã gửi).</summary>
    public int? StageId { get; set; }

    /// <summary>US-40: trạng thái vòng đời tại công đoạn <see cref="StageId"/> (chưa có bản ghi = Draft); null nếu không gửi stageId.</summary>
    public PlanStatus? PlanStatus { get; set; }

    public decimal StandardQuantityPerHour { get; set; }

    /// <summary>
    /// US-05 AC7/AC9 (=US-21a) — "Tổng số lượng Lot" hiện có của <see cref="Lot"/> (nhập tay), <c>null</c> = "Chưa
    /// xác định". Hiển thị lại tự động khi mở kế hoạch để sửa (AC2 US-21a).
    /// </summary>
    public int? LotTotalQuantity { get; set; }

    /// <summary>Hiển thị Takt time dạng "m:ss" (US-05 AC1e) — thay cho hiển thị số giây thô trên DataGrid.</summary>
    public string TaktTimeDisplay => TaktTimeFormat.ToDisplay(TaktTimeSeconds);

    /// <summary>Hiển thị Thời gian bắt đầu dạng "dd/MM/yyyy HH:mm" (US-05 AC1d) — thay cho ToString mặc định .NET.</summary>
    public string StartTimeDisplay => StartTime.ToString("dd/MM/yyyy HH:mm");
}
