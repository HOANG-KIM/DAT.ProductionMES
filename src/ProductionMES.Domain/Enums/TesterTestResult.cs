namespace ProductionMES.Domain.Enums;

/// <summary>
/// Kết quả cuối cùng của 1 lượt máy thông điện gửi về (US-34 quyết định 6). Lưu dạng chuỗi ở DB.
/// </summary>
public enum TesterTestResult
{
    /// <summary>Máy OK, quét và lưu <c>Scan</c> thành công — có mã tem.</summary>
    Ok = 0,

    /// <summary>Máy báo NG — không có mã tem.</summary>
    Ng = 1,

    /// <summary>Máy OK nhưng không lưu được (tem bị từ chối, rút dây, Tổ trưởng hủy, máy reset/mất kết nối...) — kèm lý do.</summary>
    Rejected = 2,
}
