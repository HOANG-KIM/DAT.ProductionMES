namespace ProductionMES.Domain.Enums;

/// <summary>
/// Loại sự kiện máy thông điện ghi vào event log trên server (US-14 AC12, spec-app mục 8.2). Tên giá trị tương ứng
/// <c>VOID_REMOVED</c>, <c>VOID_DISCARD</c>, ... trong tài liệu.
/// </summary>
public enum TesterEventType
{
    /// <summary>VOID_REMOVED — dây bị rút khi đang giữ kết quả OK (US-12 AC5/AC6).</summary>
    VoidRemoved = 0,

    /// <summary>VOID_DISCARD — Tổ trưởng hủy kết quả đang chờ (US-12 AC11), kèm người duyệt.</summary>
    VoidDiscard = 1,

    /// <summary>VOID_REBOOT — máy reset (BOOT khác) làm mất kết quả đang chờ (US-14 AC5).</summary>
    VoidReboot = 2,

    /// <summary>VOID_LINK_LOST — máy tự hủy kết quả vì mất link quá lâu (US-14 AC5).</summary>
    VoidLinkLost = 3,

    /// <summary>LINK_LOST — mất kết nối máy (US-14 AC3).</summary>
    LinkLost = 4,

    /// <summary>LINK_RESTORED — kết nối máy có lại (US-14 AC4).</summary>
    LinkRestored = 5,

    /// <summary>BIND_FAIL — máy từ chối BIND hoặc không phản hồi (US-12 AC9/AC10).</summary>
    BindFail = 6,

    /// <summary>SCAN_ON_NG — quét QR khi dây NG còn trên jig (US-12 AC7), kèm mã tem.</summary>
    ScanOnNg = 7,

    /// <summary>DB_ERROR — lưu Scan lên server lỗi khi đang Saving (US-12 AC13).</summary>
    DbError = 8,

    /// <summary>LABEL_PRINTED — in tem QR lần đầu thành công (US-29 AC19).</summary>
    LabelPrinted = 9,

    /// <summary>LABEL_REPRINTED — in lại tem (US-29 AC13), kèm người duyệt từ lần thứ 2.</summary>
    LabelReprinted = 10,

    /// <summary>LABEL_MISMATCH — quét sai tem so với tem vừa in (US-29 AC12).</summary>
    LabelMismatch = 11,

    /// <summary>LABEL_CANCELLED — Tổ trưởng hủy tem chờ dán (US-29 AC16).</summary>
    LabelCancelled = 12,

    /// <summary>LABEL_MANUAL_PRINT — in tem bằng tay ở Bypass (US-29 AC17).</summary>
    LabelManualPrint = 13,

    /// <summary>NETS_MISMATCH — máy báo OK nhưng NETS đo được khác mẫu chuẩn (US-34 AC2): chỉ cảnh báo để kiểm tra firmware, không chặn.</summary>
    NetsMismatch = 14,

    /// <summary>GOLDEN_CHANGED — mẫu trên máy khác mẫu đã xác nhận (US-35 AC3), Detail = "từ -> đến".</summary>
    GoldenChanged = 15,

    /// <summary>NG_TAG_REJECTED — thông điện lần 2 đang chờ quét tem NG nhưng tem quét không hợp lệ (US-37 AC5), Detail = lý do.</summary>
    NgTagRejected = 16,

    /// <summary>NG_TAG_SKIPPED — Tổ trưởng "Bỏ qua quét tem" NG ở thông điện lần 2 (US-37 AC6), kèm người duyệt.</summary>
    NgTagSkipped = 17,

    /// <summary>LABEL_REPRINT_VERIFIED — Tổ trưởng đã quét đúng mã + xác nhận chữ trên tem vừa in lại (US-45 AC12). Lần in lại không có dòng này đi kèm = chưa kiểm tra.</summary>
    LabelReprintVerified = 18,

    /// <summary>US-46: QC kiểm tra sợi đầu tiên NG, phải thông điện lại.</summary>
    FirstArticleNg = 19,

    /// <summary>US-46: QC xác nhận sợi đầu tiên OK, kèm người xác nhận.</summary>
    FirstArticleOk = 20,

    /// <summary>US-46: đã quét tem, lưu hàng mẫu.</summary>
    FirstArticleSaved = 21,
}
