namespace ProductionMES.Station.Tester.Station;

/// <summary>
/// Chuyển mọi lời gọi về LUỒNG XỬ LÝ DUY NHẤT (Dispatcher của WPF) — <see cref="TesterStationController"/> không thread-safe,
/// mọi chuyển trạng thái phải chạy trên cùng 1 luồng (spec-app mục 5.2).
/// </summary>
public interface ITesterDispatcher
{
    void Post(Action action);
}

/// <summary>Hẹn giờ cho timeout lệnh. <paramref name="callback"/> phải được chạy trên luồng xử lý duy nhất.</summary>
public interface ITesterScheduler
{
    IDisposable Schedule(TimeSpan delay, Action callback);
}

/// <summary>Kết quả kiểm tra tem trên server (FR-08) — <see cref="Payload"/> là dữ liệu thô của client (vd <c>ScanResultDto</c>) để UI dựng banner Lưu/Thoát.</summary>
public sealed record TagCheckResult(bool Accepted, string? RejectionReason = null, object? Payload = null);

/// <summary>Dữ liệu lưu Scan theo kết quả máy (US-12 AC2).</summary>
/// <param name="Nets">US-34: <c>NETS</c> đo được của kết quả OK (null = firmware cũ không gửi) — server ghi vào log thông điện cùng giao dịch với Scan.</param>
/// <param name="StartedAt">US-34: thời điểm thấy máy TESTING (null = server tính theo takt time, như US-29).</param>
public sealed record TesterScanSave(
    string TagCode, string BootId, int Seq, string GoldenCrc, string FirmwareVersion, DateTime TestedAt,
    string? Nets = null, DateTime? StartedAt = null);

/// <summary>Kết quả cuối cùng của 1 lượt máy gửi về (US-34 quyết định 6). <c>Ok</c> do server tự ghi cùng giao dịch lưu Scan, trạm chỉ gửi <c>Ng</c>/<c>Rejected</c>.</summary>
public enum TesterLogResult
{
    Ok,
    Ng,
    Rejected,
}

/// <summary>Lý do dòng NG không có mã tem (US-37 AC10) — khớp TÊN với <c>TesterNoTagReason</c> phía backend.</summary>
public enum TesterNoTagReason
{
    FirstRoundNoLabel,
    SkippedBySupervisor,
    LinkLostOrReset,
}

/// <summary>Dòng log thông điện trạm gửi lên (US-34): NG hoặc REJECTED. Kế hoạch/nhân viên/lỗi do server tự snapshot/tính.</summary>
public sealed record TesterTestLogEntry(
    TesterLogResult Result, string BootId, int Seq, string GoldenCrc, string? Nets, string? FirmwareVersion,
    DateTime? StartedAt, DateTime EndedAt, string? TagCode = null, string? RejectReason = null, TesterNoTagReason? NoTagReason = null);

/// <summary>Kết quả bấm "Bỏ qua quét tem" của Tổ trưởng (US-37 AC6).</summary>
public sealed record TesterNgSkipOutcome(bool Success, string Message = "");

/// <summary>Kết quả tra cứu dòng log theo (BootId, Seq) — US-37 AC8.</summary>
public sealed record TesterLogLookup(bool Exists, string? TagCode = null, TesterNoTagReason? NoTagReason = null);

/// <summary>Mẫu chuẩn lấy từ máy (<c>#GOLDEN</c>) để lưu 1 lần cho mỗi GM trên server (US-34 AC3).</summary>
public sealed record TesterGoldenSave(string GoldenCrc, int Pins, string Nets, string? FirmwareVersion, string? BootId);

/// <summary>Trạng thái xác nhận mẫu chuẩn của trạm (US-35): <see cref="ConfirmedGoldenCrc"/> null = chưa xác nhận cho lần Áp dụng này.</summary>
public sealed record TesterGoldenConfirmationState(
    bool HasRunningPlan, int? ProductionPlanId, string Model, string? Revision, string? ConfirmedGoldenCrc, string? ConfirmedBy);

/// <summary>Kết quả bấm "ĐÃ CÀI ĐÚNG — ĐĂNG NHẬP ĐỂ LƯU" (US-35 AC1).</summary>
public sealed record TesterGoldenConfirmOutcome(bool Success, string Message = "");

/// <summary>Lý do <c>REJECTED</c> ghi vào log thông điện (US-34 quyết định 6).</summary>
public static class TesterRejectReasons
{
    public const string WireRemoved = "Rút dây trước khi quét tem";
    public const string Discarded = "Tổ trưởng hủy kết quả";
    public const string MachineReboot = "Máy thông điện khởi động lại";
    public const string LinkLost = "Mất kết nối máy thông điện";
    public const string ResultGone = "Máy không còn giữ kết quả";
    public const string Stopped = "Tắt máy thông điện / đóng App";

    public static string SaveFailed(string message) => $"Lưu lên server thất bại: {message}";
}

/// <summary>Kết quả lưu — <see cref="Accepted"/> = false nghĩa là server từ chối (vd tem bị chiếm giữa lúc kiểm tra và lúc lưu).</summary>
public sealed record TesterSaveResult(bool Accepted, string? RejectionReason = null, object? Payload = null);

/// <summary>Loại event log gửi lên server (khớp <c>TesterEventType</c> phía backend theo TÊN).</summary>
public enum TesterEventType
{
    VoidRemoved,
    VoidDiscard,
    VoidReboot,
    VoidLinkLost,
    LinkLost,
    LinkRestored,
    BindFail,
    ScanOnNg,
    DbError,

    /// <summary>NG_TAG_REJECTED — quét tem NG ở TĐ2 nhưng tem không hợp lệ (US-37 AC5).</summary>
    NgTagRejected,

    /// <summary>NG_TAG_SKIPPED — Tổ trưởng bỏ qua quét tem NG (US-37 AC6).</summary>
    NgTagSkipped,

    /// <summary>GOLDEN_CHANGED — mẫu trên máy khác mẫu đã xác nhận (US-35 AC3), Detail = "từ -> đến".</summary>
    GoldenChanged,

    /// <summary>LABEL_MISMATCH — quét sai tem so với tem vừa in (US-29 AC12).</summary>
    LabelMismatch,
}

public sealed record TesterEvent(TesterEventType Type, string? TagCode = null, int? Seq = null, string? Detail = null, string? ApprovedBy = null);

/// <summary>
/// Các lời gọi server mà luồng máy thông điện cần. Mọi lỗi (mất mạng, 4xx/5xx) phải được ném ra dưới dạng exception với
/// <see cref="Exception.Message"/> là thông báo tiếng Việt sẵn để hiển thị (không có hàng đợi offline — US-12 AC14).
/// </summary>
public interface ITesterServerApi
{
    /// <summary>US-12 AC3/AC4: kiểm tra tem (FR-08), KHÔNG ghi dữ liệu.</summary>
    Task<TagCheckResult> CheckTagAsync(string tagCode, CancellationToken cancellationToken);

    /// <summary>US-12 AC2/AC15: lưu Scan OK theo kết quả máy — idempotent theo (BootId, Seq).</summary>
    Task<TesterSaveResult> SaveTesterScanAsync(TesterScanSave save, CancellationToken cancellationToken);

    /// <summary>US-14 AC12: ghi event log. Controller bắt mọi exception và chỉ ghi file khi lỗi.</summary>
    Task RecordEventAsync(TesterEvent testerEvent, CancellationToken cancellationToken);

    /// <summary>US-34 AC3: lưu mẫu chuẩn (GM chưa có trên server). Idempotent theo GM.</summary>
    Task SaveGoldenAsync(TesterGoldenSave golden, CancellationToken cancellationToken);

    /// <summary>US-34 AC1/AC2: ghi 1 dòng log thông điện NG / REJECTED. Idempotent theo (trạm, BootId, Seq).</summary>
    Task RecordTestLogAsync(TesterTestLogEntry entry, CancellationToken cancellationToken);

    /// <summary>US-35 AC2-AC4: xác nhận mẫu chuẩn còn hiệu lực của trạm cho kế hoạch đang Running (kèm Model/Revision).</summary>
    Task<TesterGoldenConfirmationState> GetGoldenConfirmationAsync(CancellationToken cancellationToken);

    /// <summary>
    /// US-35 AC1: lưu xác nhận mẫu chuẩn — BẮT BUỘC token Tổ trưởng của lần đăng nhập này (<paramref name="supervisorAccessToken"/>, permission
    /// <c>TesterGolden.Confirm</c>).
    /// </summary>
    Task ConfirmGoldenAsync(string supervisorAccessToken, string goldenCrc, CancellationToken cancellationToken);

    /// <summary>
    /// US-37 AC4/AC5: trạm Lần 2 lưu NG kèm mã tem (1 giao dịch Scan NG + log NG có tem). <see cref="TesterSaveResult.Accepted"/> = false: tem bị
    /// từ chối (FR-08/rework) — không lưu gì.
    /// </summary>
    Task<TesterSaveResult> SaveTesterNgScanAsync(TesterScanSave save, CancellationToken cancellationToken);

    /// <summary>US-37 AC6: Tổ trưởng bỏ qua quét tem — ghi dòng NG không tem, lý do SkippedBySupervisor, người duyệt lấy từ token.</summary>
    Task SkipNgTagAsync(string supervisorAccessToken, TesterTestLogEntry entry, CancellationToken cancellationToken);

    /// <summary>US-37 AC8: đã có dòng log cho (BootId, Seq) chưa.</summary>
    Task<TesterLogLookup> LookupTestLogAsync(string bootId, int seq, CancellationToken cancellationToken);

    /// <summary>US-46: trạng thái hàng mẫu (sợi đầu tiên) của kế hoạch đang chạy.</summary>
    Task<FirstArticleState> GetFirstArticleAsync(CancellationToken cancellationToken);

    /// <summary>US-46: QC xác nhận OK — token của lần đăng nhập này (permission <c>FirstArticle.Confirm</c>).</summary>
    Task<FirstArticleState> ConfirmFirstArticleAsync(string qcAccessToken, string tagCode, CancellationToken cancellationToken);

    /// <summary>US-46: QC kiểm tra NG, thông điện lại.</summary>
    Task<FirstArticleState> MarkFirstArticleNgAsync(string tagCode, CancellationToken cancellationToken);

    /// <summary>US-46: đã quét đúng tem — lưu hàng mẫu.</summary>
    Task<FirstArticleState> SaveFirstArticleAsync(string tagCode, CancellationToken cancellationToken);
}

/// <summary>Trạng thái App đối với máy thông điện (spec-app 7.1).</summary>
public enum TesterState
{
    /// <summary>Công tắc TẮT / trạm không có máy: không mở cổng, không PING.</summary>
    Stopped = 0,

    /// <summary>Chưa kết nối / mất kết nối / đang chờ đồng bộ — CHẶN quét.</summary>
    Disconnected,

    /// <summary>"Đặt dây và chờ thông điện".</summary>
    Ready,

    /// <summary>
    /// US-29: máy báo OK, đang xin mã + in tem QR (hoặc xin mã/in lỗi, chờ "Thử lại"/"In lại"). Chỉ dùng khi controller có
    /// <see cref="ITesterLabelGateway"/>.
    /// </summary>
    Printing,

    /// <summary>Đang giữ kết quả OK — "QUÉT MÃ QR TRÊN DÂY".</summary>
    WaitScan,

    /// <summary>Đã gửi BIND, chờ BIND_OK — "Đang xác nhận…".</summary>
    Binding,

    /// <summary>Đã BIND_OK, đang lưu lên server / chờ UNLOCKED — "Đang lưu…".</summary>
    Saving,

    /// <summary>Đã gửi DISCARD, chờ VOID.</summary>
    Discarding,

    /// <summary>
    /// US-37: trạm Lần 2, máy NGLOCK báo NG và đang khóa — "DÂY NG — QUÉT TEM CỦA SỢI DÂY LỖI". Chỉ nhận tem để lưu NG kèm tem, hoặc Tổ trưởng
    /// "Bỏ qua quét tem".
    /// </summary>
    WaitNgTag,
}

public enum TesterScanOutcomeKind
{
    /// <summary>Không nhận quét: mất kết nối / chưa bật.</summary>
    Blocked,

    /// <summary>Đang bận xử lý lệnh/quét khác — mã quét bị bỏ.</summary>
    Busy,

    /// <summary>Ở <c>Ready</c>: đã gửi <c>#BIND,SEQ=0</c>; kết quả hiển thị qua <see cref="TesterStationController.NoticeRaised"/>.</summary>
    SentToMachine,

    /// <summary>US-29 AC12: quét mã khác tem vừa in — KHÔNG BIND, máy vẫn khóa.</summary>
    LabelMismatch,

    /// <summary>Ở <c>WaitScan</c>: tem bị FR-08 từ chối — KHÔNG gửi BIND; UI hiện banner Lưu/Thoát (<see cref="TesterScanOutcome.RejectionPayload"/>).</summary>
    Rejected,

    /// <summary>Không gọi được server kiểm tra tem — máy vẫn khóa, ở lại <c>WaitScan</c>.</summary>
    ServerError,

    /// <summary>Trạng thái đổi trong lúc chờ server (rút dây, mất kết nối...) — không gửi BIND.</summary>
    Aborted,

    /// <summary>US-33 AC4/AC5: trạm Lần 2 — tem bị FR-08 từ chối: đã ghi REJECTED + tự #DISCARD, KHÔNG banner Lưu/Thoát; <see cref="TesterScanOutcome.Message"/> là chữ banner đỏ.</summary>
    RejectedAutoDiscarded,

    /// <summary>US-37 AC5: ở <c>WaitNgTag</c> tem không hợp lệ — banner đỏ <see cref="TesterScanOutcome.Message"/>, KHÔNG lưu, máy vẫn khóa, popup giữ nguyên.</summary>
    NgTagRejected,

    /// <summary>US-37 AC4: ở <c>WaitNgTag</c> đã lưu NG kèm tem trên server, đã gửi <c>SAVED</c> (chờ <c>UNLOCKED</c>).</summary>
    NgTagSaved,

    /// <summary>Tem hợp lệ, đã gửi BIND; phần còn lại (BIND_OK -> lưu -> SAVED -> UNLOCKED) chạy bất đồng bộ.</summary>
    Bound,
}

public sealed record TesterScanOutcome(TesterScanOutcomeKind Kind, string Message = "", object? RejectionPayload = null);

public enum TesterNoticeKind
{
    /// <summary>"ĐÃ LƯU &lt;mã tem&gt;".</summary>
    Saved,

    /// <summary>"DÂY NG — ..." (US-12 AC7, US-34 AC1): máy báo NG, hoặc quét QR khi dây NG còn trên jig.</summary>
    WireNg,

    /// <summary>"Chưa thông điện" (AC8).</summary>
    NotTested,

    /// <summary>"Đang thông điện — chờ kết quả rồi quét lại" (AC8).</summary>
    Testing,

    /// <summary>"Dây đã bị rút — thông điện lại" (AC5/AC6).</summary>
    WireRemoved,

    /// <summary>Đã nhận lại kết quả OK từ máy (BAD_SEQ / đồng bộ) — quét lại QR (AC9).</summary>
    ResultRecovered,

    /// <summary>Máy reset làm mất kết quả đang chờ (US-14 AC5).</summary>
    MachineReset,

    /// <summary>Máy đã tự hủy kết quả vì mất link quá lâu (US-14 AC5).</summary>
    ResultVoidedByMachine,

    /// <summary>"Đang xác nhận lần trước — vui lòng chờ" (AC10).</summary>
    BindBusy,

    /// <summary>"Không phản hồi từ máy thông điện" (AC10).</summary>
    NoResponse,

    /// <summary>Máy báo lỗi / lý do chưa biết.</summary>
    MachineError,

    /// <summary>Lưu lên server lỗi — nút "Thử lại" (AC13).</summary>
    SaveFailed,

    /// <summary>Đã hủy kết quả theo yêu cầu của Tổ trưởng (AC11).</summary>
    Discarded,

    /// <summary>US-29 AC11: xin mã tem lỗi — nút "Thử lại", máy vẫn khóa.</summary>
    LabelIssueFailed,

    /// <summary>US-29 AC11: lệnh in lỗi — nút "In lại" (không tính lượt in lại), máy vẫn khóa.</summary>
    LabelPrintFailed,

    /// <summary>US-29 AC14: dùng lại tem đã in cho kết quả OK mới (không in tem mới).</summary>
    LabelReused,

    /// <summary>US-29 AC12: quét sai tem.</summary>
    LabelMismatch,

    /// <summary>Mất kết nối máy (US-14 AC3).</summary>
    LinkLost,

    /// <summary>Kết nối máy có lại.</summary>
    LinkRestored,

    /// <summary>US-34 AC5: máy báo OK nhưng trạm chưa có kế hoạch Running — App tự hủy kết quả, không ghi log.</summary>
    NoActivePlan,

    /// <summary>US-33 AC4/AC5: trạm Lần 2 từ chối tem — banner đỏ, đã tự #DISCARD.</summary>
    TagRejected,

    /// <summary>US-35 AC2: máy gửi kết quả OK khi Tổ trưởng chưa xác nhận mẫu chuẩn — App tự hủy, không ghi log.</summary>
    GoldenConfirmRequired,

    /// <summary>US-37 AC5: quét tem NG không hợp lệ ở TĐ2 — banner đỏ, popup giữ nguyên.</summary>
    NgTagRejected,

    /// <summary>US-37 AC6: Tổ trưởng đã bỏ qua quét tem NG.</summary>
    NgTagSkipped,

    /// <summary>US-37 AC7: mất kết nối/máy reset khi chờ quét tem NG — đã ghi NG không tem.</summary>
    NgTagAbandoned,

    /// <summary>US-46: máy có kết quả trong lúc chờ QC xác nhận sợi đầu tiên — App tự nhả, không ghi gì.</summary>
    FirstArticleWaiting,
}

public sealed record TesterNotice(TesterNoticeKind Kind, string Message, string? TagCode = null);

/// <summary>Văn bản hiển thị (tiếng Việt) dùng chung cho controller và UI.</summary>
public static class TesterTexts
{
    public const string Disconnected = "MẤT KẾT NỐI MÁY THÔNG ĐIỆN";
    public const string Ready = "Đặt dây và chờ thông điện";
    public const string WaitScan = "OK — QUÉT MÃ QR TRÊN DÂY";
    public const string Binding = "Đang xác nhận…";
    public const string Saving = "Đang lưu…";
    public const string SaveFailed = "LƯU LỖI — bấm Thử lại";
    public const string NotUnlocked = "CHƯA MỞ KHÓA MÁY — bấm Thử lại";
    public const string Discarding = "Đang hủy kết quả…";

    public const string Printing = "ĐANG IN TEM…";
    public const string LabelIssueFailed = "LỖI XIN MÃ TEM — bấm Thử lại";
    public const string LabelPrintFailed = "IN LỖI — bấm In lại";

    public static string StickAndScan(string sequence) => $"DÁN TEM SỐ {sequence} VÀ QUÉT MÃ QR";

    public static string ReuseLabel(string sequence) => $"DÙNG TEM ĐÃ IN SỐ {sequence} — DÁN VÀ QUÉT";

    public static string WrongLabel(string sequence) => $"SAI TEM — quét tem số {sequence} vừa in";

    public const string ScanBlockedDisconnected = "Mất kết nối máy thông điện — không nhận mã quét.";
    public const string ScanBlockedStopped = "Máy thông điện đang không được sử dụng.";
    public const string ScanBusy = "Đang xử lý — vui lòng chờ.";
    public const string StateChanged = "Trạng thái máy đã thay đổi trong lúc kiểm tra tem — vui lòng quét lại.";

    /// <summary>Quét QR khi dây NG còn trên jig (US-34 AC1) — thay "dùng chế độ Scan NG" cũ: trạm thông điện không dùng Scan NG.</summary>
    public const string WireNg = "DÂY NG — sửa xong thông điện lại";

    /// <summary>Banner khi máy báo NG: kèm danh sách lỗi HỞ/CHẬP nếu tính được (US-34 AC1).</summary>
    public static string WireNgWithDefects(string? defects) => string.IsNullOrEmpty(defects) ? "DÂY NG" : $"DÂY NG — {defects}";

    public const string NoActivePlan = "Chưa áp dụng kế hoạch";

    /// <summary>US-33 AC2: chữ lớn ở trạm Lần 2 sau khi máy báo OK.</summary>
    public const string SecondRoundWaitScan = "THÔNG ĐIỆN LẦN 2 OK — QUÉT TEM TRÊN DÂY";

    /// <summary>
    /// US-33 AC4: banner đỏ khi trạm Lần 2 từ chối tem. Lý do "CHƯA THÔNG ĐIỆN LẦN n" kèm hướng dẫn "Mang dây về Thông điện n"; lý do khác
    /// (trùng tem, khóa rework...) hiện đúng lý do.
    /// </summary>
    public static string SecondRoundRejected(string reason)
    {
        const string prefix = "CHƯA THÔNG ĐIỆN LẦN ";
        return reason.StartsWith(prefix, StringComparison.Ordinal) && reason.Length > prefix.Length
            ? $"{reason} — Mang dây về Thông điện {reason[prefix.Length..].Trim()}"
            : reason;
    }

    /// <summary>US-35 AC2: chữ trạng thái khi chờ Tổ trưởng xác nhận mẫu chuẩn.</summary>
    public const string AwaitGoldenConfirm = "CHỜ TỔ TRƯỞNG XÁC NHẬN MẪU CHUẨN";

    /// <summary>US-35 AC3: dòng phụ trên banner khi GM trên máy khác lần đã xác nhận.</summary>
    public const string GoldenChangedSubline = "Mẫu trên máy vừa thay đổi — xác nhận lại";

    /// <summary>US-35 AC1: câu hỏi trên banner — KHÔNG hiển thị GM.</summary>
    public static string GoldenConfirmQuestion(string? model, string? revision)
        => $"ĐÃ CÀI MẪU CHUẨN ĐÚNG CHO MODEL {model} / REV {(string.IsNullOrEmpty(revision) ? "-" : revision)} CHƯA?";

    /// <summary>US-34 AC3: không lấy được mẫu chuẩn từ máy sau 2 lần thử — khóa quét.</summary>
    public const string GoldenUnavailable = "Không đọc được mẫu chuẩn từ máy";

    /// <summary>US-34 AC7: firmware cũ chưa gửi NETS.</summary>
    public static string FirmwareLegacy(string? firmware) => $"Firmware chưa hỗ trợ log chi tiết (FW {(string.IsNullOrEmpty(firmware) ? "?" : firmware)})";
    /// <summary>US-46: trạm khóa chờ QC.</summary>
    public const string FirstArticleWaiting = "TẠM KHÓA — CHỜ QC XÁC NHẬN";
    public const string NotTested = "Chưa thông điện";
    public const string Testing = "Đang thông điện — chờ kết quả rồi quét lại";
    public const string WireRemoved = "Dây đã bị rút — thông điện lại";
    public const string ResultRecovered = "Máy đang có kết quả OK — quét lại mã QR trên dây";
    public const string MachineReset = "Máy thông điện vừa khởi động lại — kết quả cũ đã mất, thông điện lại";
    public const string ResultVoidedByMachine = "Máy đã hủy kết quả đang chờ (mất kết nối quá lâu) — thông điện lại";
    public const string BindBusy = "Đang xác nhận lần trước — vui lòng chờ";
    public const string BindBusyFinal = "Máy thông điện đang bận — thử quét lại";
    public const string NoResponse = "Không phản hồi từ máy thông điện";
    public const string NotUnlockedNotice = "Đã lưu nhưng chưa nhận xác nhận mở khóa từ máy — bấm Thử lại";
    public const string Discarded = "Đã hủy kết quả — thông điện lại";
    public const string DiscardGone = "Kết quả đã không còn trên máy";
    public const string LinkLost = "Mất kết nối máy thông điện";
    public const string LinkRestored = "Đã kết nối lại máy thông điện";

    public static string Saved(string tagCode) => $"ĐÃ LƯU {tagCode}";

    /// <summary>US-37 AC3: tiêu đề popup/chữ lớn khi máy NGLOCK khóa chờ quét tem NG ở TĐ2.</summary>
    public const string NgWaitTag = "DÂY NG — QUÉT TEM CỦA SỢI DÂY LỖI";

    public const string NgSaving = "Đang lưu NG…";

    public const string NgUnlocking = "Đã lưu NG — đang mở khóa máy…";

    /// <summary>US-37 AC4: "ĐÃ LƯU NG &lt;tem&gt;".</summary>
    public static string NgSaved(string tagCode) => $"ĐÃ LƯU NG {tagCode}";

    public const string NgSkipped = "Đã bỏ qua quét tem NG — ghi NG không có tem";

    public const string NgAbandoned = "Mất kết nối/máy reset khi chờ quét tem NG — đã ghi NG không có tem";

    public const string NgUnlockNoAck = "Chưa nhận xác nhận mở khóa NG từ máy — sẽ tự gửi lại";

    public static string MachineError(string raw) => $"Máy thông điện báo lỗi: {raw}";
}

/// <summary>Tem QR đã cấp tại trạm thông điện (US-29) — dữ liệu tối thiểu controller cần.</summary>
/// <param name="Id">Id tem trên server.</param>
/// <param name="TagCode">Toàn bộ chuỗi QR (quét xác nhận phải khớp đúng chuỗi này).</param>
/// <param name="SequenceDisplay">Số thứ tự hiển thị (vd <c>0131</c>).</param>
/// <param name="PrintCount">Số lần đã in (0 = chưa in thành công lần nào).</param>
/// <param name="IsReused">true khi là tem chờ dán được gắn lại cho kết quả OK mới (AC14).</param>
/// <param name="IsSample">US-46: tem hàng mẫu — in xong nhả máy và chờ QC, không chờ quét như tem sản xuất.</param>
public sealed record TesterLabel(int Id, string TagCode, string SequenceDisplay, int PrintCount, bool IsReused, bool IsSample = false);

/// <summary>Yêu cầu xin mã tem khi máy báo OK (AC10).</summary>
/// <param name="StartedAt">Thời điểm thấy máy chuyển sang TESTING; null = không bắt được (server tính theo takt time).</param>
/// <param name="GoldenCrc">US-46: dữ liệu đo (GM/NETS/firmware), server giữ lại nếu sợi này là hàng mẫu.</param>
public sealed record TesterLabelIssue(
    string BootId, int Seq, DateTime? StartedAt, DateTime EndedAt, string? GoldenCrc = null, string? Nets = null, string? FirmwareVersion = null);

/// <summary>
/// Xin mã + in tem QR (US-29). Mọi lỗi (mất mạng, 4xx/5xx, lỗi in) phải ném exception với <see cref="Exception.Message"/> là
/// thông báo tiếng Việt sẵn để hiển thị — không có hàng đợi offline.
/// </summary>
public interface ITesterLabelGateway
{
    /// <summary>AC10/AC14: cấp tem mới hoặc gắn tem chờ dán cũ sang kết quả mới. Idempotent theo (BootId, Seq).</summary>
    Task<TesterLabel> IssueAsync(TesterLabelIssue issue, CancellationToken cancellationToken);

    /// <summary>Gửi tem tới máy in (tải file đã merge từ server rồi in). KHÔNG đổi bộ đếm in trên server.</summary>
    Task PrintAsync(TesterLabel label, CancellationToken cancellationToken);

    /// <summary>Báo server đã in lần đầu thành công (PrintCount 0 -> 1).</summary>
    Task<TesterLabel> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken);

    /// <summary>
    /// AC13: tính 1 lượt in lại trên server — mọi lần in lại cần token Tổ trưởng đã duyệt (<paramref name="approverAccessToken"/>).
    /// </summary>
    Task<TesterLabel> CountReprintAsync(int labelId, string approverAccessToken, CancellationToken cancellationToken);
}

public enum TesterReprintOutcomeKind
{
    /// <summary>Đã in lại xong.</summary>
    Done,

    /// <summary>In lại cần Tổ trưởng duyệt — UI mở LoginDialog rồi gọi lại kèm token.</summary>
    NeedsApproval,

    /// <summary>Không in lại được ở trạng thái hiện tại / đang bận.</summary>
    NotAllowed,

    /// <summary>Server từ chối hoặc lệnh in lỗi — xem <see cref="TesterReprintOutcome.Message"/>.</summary>
    Failed,
}

public sealed record TesterReprintOutcome(TesterReprintOutcomeKind Kind, string Message = "");
