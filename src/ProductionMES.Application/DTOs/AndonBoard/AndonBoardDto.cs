namespace ProductionMES.Application.DTOs.AndonBoard;

/// <summary>
/// Dữ liệu bảng PLAN/ACTUAL/BALANCE theo mốc giờ tại màn hình trạm (US-09, FR-09/FR-09a) — luôn trả về đúng 1
/// trạm (WorkStationId lấy từ danh tính API Key đã xác thực, xem <c>AndonBoardController</c>, cùng nguyên tắc
/// với <c>ScansController</c> theo ADR-005).
/// </summary>
public class AndonBoardDto
{
    public int WorkStationId { get; set; }

    public int LineId { get; set; }

    public int StageId { get; set; }

    /// <summary>
    /// False khi (Line, Công đoạn) của trạm hiện KHÔNG có <c>ProductionPlanStage</c> nào đang <c>Running</c> —
    /// mọi field số liệu bên dưới sẽ là 0/rỗng, UI hiển thị trạng thái "chưa có kế hoạch active" thay vì lỗi.
    /// Khác với luồng scan (<c>ScanService</c>) — endpoint này chỉ HIỂN THỊ nên không ném lỗi cho trường hợp này.
    /// </summary>
    public bool HasActivePlan { get; set; }

    public int? ProductionPlanId { get; set; }

    /// <summary>Model sản phẩm (<c>ProductionPlan.Model</c>) — chỉ có giá trị khi <see cref="HasActivePlan"/> = true, bổ sung theo mockup 13/08/2026.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>US-32 AC4: Revision (<c>ProductionPlan.Revision</c>) hiển thị chung dòng MODEL — rỗng khi chưa có kế hoạch hoặc kế hoạch cũ chưa nhập.</summary>
    public string Revision { get; set; } = string.Empty;

    /// <summary>Lot sản xuất (<c>ProductionPlan.Lot</c>) — chỉ có giá trị khi <see cref="HasActivePlan"/> = true.</summary>
    public string Lot { get; set; } = string.Empty;

    /// <summary>Số lượng kế hoạch (PROD.PLAN, <c>ProductionPlan.PlannedQuantity</c>) — chỉ có giá trị khi <see cref="HasActivePlan"/> = true.</summary>
    public int PlannedQuantity { get; set; }

    /// <summary>
    /// US-21a AC8 (viết lại hoàn toàn 19/08/2026) — "Tổng số lượng Lot" NHẬP TAY (entity <c>Domain.Entities.Lot</c>,
    /// KHÔNG phải SUM PlannedQuantity). <c>null</c> khi KHÔNG có kế hoạch active (<see cref="HasActivePlan"/> =
    /// false) HOẶC khi Lot này CHƯA XÁC ĐỊNH (chưa từng có ai nhập). Client chỉ hiển thị ô "Tổng SL Lot" khi field
    /// này có giá trị.
    /// </summary>
    public int? LotTotalQuantity { get; set; }

    /// <summary>Takt time (giây/sản phẩm, <c>ProductionPlan.TaktTimeSeconds</c>) — đơn vị giây, client tự format phút:giây (giống US-05).</summary>
    public decimal TaktTimeSeconds { get; set; }

    /// <summary>Thời gian bắt đầu kế hoạch (STARTING TIME, <c>ProductionPlan.StartTime</c>) — chỉ có giá trị khi <see cref="HasActivePlan"/> = true.</summary>
    public DateTime? PlanStartTime { get; set; }

    /// <summary>Tên nhân viên vận hành (ô PER, <c>ProductionPlanStage.OperatorNames</c> của công đoạn trạm, US-39; free text; rỗng -> "(chưa khai báo)") — chỉ có giá trị khi <see cref="HasActivePlan"/> = true.</summary>
    public string OperatorNames { get; set; } = string.Empty;

    /// <summary>AC1: số lượng đã scan OK lũy kế đến hiện tại (đúng cặp Kế hoạch, Công đoạn của trạm).</summary>
    public int ActualCumulative { get; set; }

    /// <summary>AC1/AC5: sản lượng kế hoạch lũy kế đến hiện tại — đã trừ phần giao với khung giờ nghỉ (FR-09a).</summary>
    public int PlanCumulative { get; set; }

    /// <summary>AC1/AC2/AC3: chênh lệch = ActualCumulative − PlanCumulative. Dương → xanh, âm → đỏ (UI quyết định màu).</summary>
    public int Balance { get; set; }

    /// <summary>
    /// Tổng lượt scan có kết quả khác Ok (DuplicateTag/PreviousStageNotPassed) lũy kế TOÀN CA — gộp 1 chỉ số duy
    /// nhất cho cả bảng, không tách theo từng mốc giờ (quyết định layout 13/08/2026).
    /// </summary>
    public int NgCount { get; set; }

    /// <summary>%NG = NgCount / (NgCount + ActualCumulative) × 100, làm tròn 1 chữ số thập phân. 0 khi chưa có lượt scan nào.</summary>
    public decimal NgPercent { get; set; }

    /// <summary>Mốc "hiện tại" (giờ tường tại nhà máy) dùng làm cơ sở tính toàn bộ số liệu ở trên — phục vụ debug, UI không bắt buộc dùng trực tiếp.</summary>
    public DateTime GeneratedAtLocal { get; set; }

    /// <summary>Các dòng theo mốc giờ (AC6) — phần tử cuối cùng luôn là dòng "hiện tại" (<see cref="AndonBoardHourRowDto.IsCurrent"/> = true).</summary>
    public IReadOnlyList<AndonBoardHourRowDto> Rows { get; set; } = Array.Empty<AndonBoardHourRowDto>();
}
