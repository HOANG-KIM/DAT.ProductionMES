namespace ProductionMES.Domain.Enums;

/// <summary>Trạng thái tem QR đã cấp tại trạm thông điện (US-29/AC19).</summary>
public enum GeneratedTagStatus
{
    /// <summary>Chờ dán: đã cấp mã/in nhưng chưa quét xác nhận. Mỗi trạm tối đa 1 tem Pending (AC14).</summary>
    Pending = 0,

    /// <summary>Đã xác nhận: quét đúng mã và lưu <c>Scan</c> OK.</summary>
    Confirmed = 1,

    /// <summary>Đã hủy bởi Tổ trưởng (AC16) — số thứ tự bị bỏ trống.</summary>
    Cancelled = 2,
}
