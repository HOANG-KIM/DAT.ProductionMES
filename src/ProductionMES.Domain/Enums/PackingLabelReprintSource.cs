namespace ProductionMES.Domain.Enums;

/// <summary>US-42 AC10: nơi phát lệnh in lại tem thùng.</summary>
public enum PackingLabelReprintSource
{
    /// <summary>Nút "IN LẠI" nhanh ở màn hình Andon (US-25 AC13/US-41) — Operator, không đăng nhập, ghi theo trạm.</summary>
    QuickReprint = 1,

    /// <summary>Trang "In lại tem thùng" ở màn hình chính (US-42) — Tổ trưởng đã đăng nhập, tìm theo Model + Lot + Số thùng.</summary>
    Lookup = 2,
}
