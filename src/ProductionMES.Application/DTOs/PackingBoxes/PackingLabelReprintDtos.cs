using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.PackingBoxes;

/// <summary>US-42 (gợi ý nhập Lot): 1 Lot của Model đã có thùng đóng xong — kèm khoảng số thùng để gợi ý ô "Số thùng".</summary>
public class PackingReprintLotSuggestionDto
{
    public string Lot { get; set; } = string.Empty;

    /// <summary>Số thùng nhỏ nhất / lớn nhất đã đóng xong của (Model, Lot).</summary>
    public int MinBoxNo { get; set; }

    public int MaxBoxNo { get; set; }

    /// <summary>Số thùng đã đóng xong (có thể nhỏ hơn MaxBoxNo - MinBoxNo + 1 nếu dãy số không liền).</summary>
    public int CompletedBoxCount { get; set; }

    /// <summary>Thời điểm đóng xong thùng gần nhất — giờ local hệ thống.</summary>
    public DateTime? LastPackedAt { get; set; }
}

/// <summary>US-42 AC4: thông tin xem trước (chỉ đọc) của thùng tìm được theo Model + Lot + Số thùng.</summary>
public class PackingReprintBoxDto
{
    public int BoxId { get; set; }

    /// <summary>Model theo snapshot của thùng (in lên tem).</summary>
    public string Model { get; set; } = string.Empty;

    public string PartName { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public int BoxNo { get; set; }

    /// <summary>Số lượng thực tế trong thùng (= số đã quét OK).</summary>
    public int Quantity { get; set; }

    /// <summary>Ngày đóng xong thùng — giờ local hệ thống.</summary>
    public DateTime? PackedAt { get; set; }

    /// <summary>Tuần theo mã Lot, dự phòng theo ngày đóng (cùng quy tắc token <c>{{Week}}</c> trên tem).</summary>
    public int? Week { get; set; }

    public string LineName { get; set; } = string.Empty;

    public string WorkStationName { get; set; } = string.Empty;

    public int ProductionPlanId { get; set; }

    /// <summary>Trạng thái kế hoạch tại công đoạn Đóng thùng của thùng — <c>null</c> nếu không còn cấu hình công đoạn.</summary>
    public PlanStatus? PlanStatus { get; set; }

    /// <summary>Số lần đã in lại (đếm từ log, AC10) — gồm cả nút "IN LẠI" nhanh ở Andon.</summary>
    public int ReprintCount { get; set; }
}

/// <summary>US-42 AC6/AC10: ghi log sau khi trạm đã gửi lệnh in lại thành công từ trang "In lại tem thùng".</summary>
public class CreatePackingLabelReprintRequest
{
    public int PackingBoxId { get; set; }

    /// <summary>Trạm ĐANG IN (AC7).</summary>
    public int WorkStationId { get; set; }

    /// <summary>AC8: 1..5.</summary>
    public int Copies { get; set; } = 1;

    /// <summary>AC9: không bắt buộc, tối đa 200 ký tự.</summary>
    public string? Reason { get; set; }
}

/// <summary>Kết quả ghi log in lại — trả số lần đã in lại MỚI để trang cập nhật phần xem trước.</summary>
public class PackingLabelReprintResultDto
{
    public int PackingBoxId { get; set; }

    public int ReprintCount { get; set; }
}
