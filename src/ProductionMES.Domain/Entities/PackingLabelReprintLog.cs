using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// US-42 AC10: 1 lần in lại tem thùng đã gửi lệnh in THÀNH CÔNG (lần lỗi ở lệnh gọi in không ghi) — chỉ thêm, không
/// sửa/xoá. "Số lần đã in lại" của thùng đếm từ bảng này. Không khoá ngoại ở DB (CLAUDE.md) — <see cref="PackingBoxId"/>/
/// <see cref="WorkStationId"/>/<see cref="ReprintedByUserId"/> là cột tham chiếu thuần.
/// </summary>
public class PackingLabelReprintLog
{
    public int Id { get; set; }

    public int PackingBoxId { get; set; }

    /// <summary>Trạm ĐANG IN (không phải trạm đã đóng thùng — AC7).</summary>
    public int WorkStationId { get; set; }

    public PackingLabelReprintSource Source { get; set; }

    /// <summary>Số bản đã in (AC8: 1..5; nút nhanh luôn 1).</summary>
    public int Copies { get; set; }

    /// <summary>Lý do (AC9, không bắt buộc).</summary>
    public string? Reason { get; set; }

    /// <summary>Tổ trưởng đã đăng nhập — <c>null</c> với nút nhanh ở Andon (ghi theo trạm).</summary>
    public int? ReprintedByUserId { get; set; }

    public string? ReprintedByUserName { get; set; }

    /// <summary>Giờ local hệ thống (cùng quy ước <see cref="PackingBox.OpenedAtUtc"/>).</summary>
    public DateTime ReprintedAtUtc { get; set; }
}
