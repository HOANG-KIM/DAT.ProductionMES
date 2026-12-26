namespace ProductionMES.Domain.Enums;

/// <summary>Trạng thái hàng mẫu (sợi đầu tiên) của 1 kế hoạch tại Thông điện 1 (US-46).</summary>
public enum FirstArticleStatus
{
    /// <summary>Đã thông điện OK + cấp tem, chờ QC kiểm tra. Trạm bị khóa.</summary>
    WaitingQc = 0,

    /// <summary>QC kiểm tra NG — phải thông điện lại; lần OK kế tiếp giữ nguyên số thứ tự, đổi mã QR.</summary>
    QcNg = 1,

    /// <summary>QC đã xác nhận OK — chờ dán và quét đúng tem để lưu mẫu. Trạm vẫn khóa.</summary>
    QcOk = 2,

    /// <summary>Đã quét tem, lưu làm hàng mẫu — trạm chạy bình thường.</summary>
    Saved = 3,
}
