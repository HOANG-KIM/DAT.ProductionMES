using ProductionMES.Shared.Testers;
using ProductionMES.Station.Tester.Protocol;

namespace ProductionMES.Station.Tester.Station;

/// <summary>
/// State machine "thông điện TRƯỚC, quét QR SAU" của App (US-12, US-14 AC5-AC8; spec-app mục 7.1/7.3/7.5). Nơi DUY NHẤT
/// ra quyết định — ViewModel chỉ hiển thị trạng thái và chuyển thao tác người dùng vào đây.
/// </summary>
/// <remarks>
/// Luồng xử lý: mọi sự kiện từ <see cref="ITesterLink"/> (luồng nền) được đưa qua <see cref="ITesterDispatcher"/> về luồng
/// duy nhất; mọi phương thức public khác cũng phải được gọi trên luồng đó (UI thread). Mỗi lúc chỉ có MỘT lệnh chờ phản
/// hồi (BIND/SAVED/DISCARD/RESULT?), timeout <see cref="TesterOptions.CommandTimeoutMs"/>, gửi lại tối đa 2 lần; PING do
/// <see cref="TesterLink"/> gửi độc lập.
///
/// Nguyên tắc an toàn dữ liệu: (1) chỉ gửi SAVED sau khi server đã commit; (2) mất kết nối máy => chặn quét, không lưu gì;
/// (3) mất server khi Saving => không SAVED, máy vẫn khóa, "Thử lại"; KHÔNG hàng đợi offline (US-12 AC14).
/// </remarks>
public sealed class TesterStationController : IDisposable
{
    /// <summary>Số lần gửi tối đa cho 1 lệnh: gửi đầu + tối đa 2 lần gửi lại (US-12 AC10).</summary>
    private const int MaxAttempts = 3;

    private readonly ITesterLink _link;
    private readonly ITesterServerApi _api;
    private readonly ITesterDispatcher _dispatcher;
    private readonly ITesterScheduler _scheduler;
    private readonly TesterOptions _options;
    private readonly ITesterLog _log;
    private readonly Func<DateTime> _now;
    private readonly ITesterLabelGateway? _labels;

    private TesterState _state = TesterState.Stopped;
    private HeldResult? _held;
    private Pending? _pending;
    private int _generation;
    private bool _scanBusy;
    private bool _awaitingFirstPong;
    private bool _awaitBusyPong;
    private bool _linkLostLogged;
    private bool _disposed;
    private string? _lastResultGoldenCrc;
    private DateTime? _testingSince;
    private string? _discardApprover;
    private TesterState _stateBeforeDiscard = TesterState.WaitScan;

    // US-34: mẫu chuẩn + log NG/REJECTED.
    private readonly Dictionary<string, string> _goldenNets = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, TesterGoldenSave> _goldenUnuploaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _goldenUploaded = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _goldenUploading = new(StringComparer.OrdinalIgnoreCase);
    private readonly List<TesterTestLogEntry> _deferredLogs = new();
    private GoldenFetch? _goldenFetch;
    private string? _wireNgText;
    private string? _wireNgGm;
    private string? _wireNgNets;
    private (string Boot, int Seq)? _lastNgKey;
    private TesterGoldenConfirmationState? _goldenConfirm;
    private bool _confirmFetching;
    private bool _confirmRefetch;
    private string? _lastGoldenChangedKey;

    public TesterStationController(
        ITesterLink link,
        ITesterServerApi api,
        ITesterDispatcher dispatcher,
        ITesterScheduler scheduler,
        TesterOptions options,
        ITesterLog log,
        Func<DateTime>? now = null,
        ITesterLabelGateway? labels = null)
    {
        _link = link;
        _api = api;
        _dispatcher = dispatcher;
        _scheduler = scheduler;
        _options = options;
        _log = log;
        _now = now ?? (() => DateTime.Now);
        _labels = labels;

        _link.PortOpened += OnLinkPortOpened;
        _link.PortClosed += OnLinkPortClosed;
        _link.MessageReceived += OnLinkMessage;
    }

    // ---------------------------------------------------------------------------------------------------------
    // Trạng thái quan sát được (đọc trên luồng xử lý)
    // ---------------------------------------------------------------------------------------------------------

    public TesterState State => _state;

    /// <summary>true khi đã đồng bộ xong với máy (không phải Stopped/Disconnected).</summary>
    public bool IsConnected => _state is not (TesterState.Stopped or TesterState.Disconnected);

    /// <summary>Phiên bản firmware (HELLO) — null nếu chưa nhận.</summary>
    public string? Firmware { get; private set; }

    /// <summary>Số pin (HELLO) — chỉ hiển thị/ghi log, chưa kiểm tra theo Model.</summary>
    public int? Pins { get; private set; }

    /// <summary>GM (CRC golden matrix) 4 ký tự hex — null nếu chưa nhận.</summary>
    public string? GoldenCrc { get; private set; }

    /// <summary>true khi máy chưa có mẫu (GM = 0000 hoặc PONG ST=NO_SAMPLE) — UI hiện banner "Máy chưa có mẫu — cần Learn" (US-14 AC8).</summary>
    public bool NoSample { get; private set; }

    /// <summary>BOOT id hiện tại của máy (HELLO gần nhất).</summary>
    public string? BootId { get; private set; }

    /// <summary>
    /// US-34 AC7: firmware có gửi <c>NETS</c> hay không — <c>null</c> = chưa biết (chưa có RESULT/GOLDEN nào), <c>true</c> = firmware
    /// mới, <c>false</c> = firmware cũ (RESULT không có NETS hoặc trả <c>ERR,BAD_CMD</c> cho <c>#GOLDEN?</c>).
    /// </summary>
    public bool? NetsSupported { get; private set; }

    /// <summary>US-34 AC7: UI hiện banner vàng "Firmware chưa hỗ trợ log chi tiết (FW x.y.z)".</summary>
    public bool FirmwareLacksDetail => NetsSupported == false;

    /// <summary>US-34 AC3: không đọc được mẫu chuẩn từ máy (đã thử đủ số lần) — chặn quét, banner "Không đọc được mẫu chuẩn từ máy".</summary>
    public bool GoldenUnavailable { get; private set; }

    /// <summary>
    /// US-34 AC1: chữ banner đỏ "DÂY NG — &lt;lỗi&gt;" — khác null từ lúc máy báo NG tới khi có kết quả kế tiếp / bắt đầu thông
    /// điện lại; trong thời gian đó ô quét bị khóa (UI).
    /// </summary>
    public string? WireNgText => _wireNgText;

    /// <summary>
    /// US-34 AC5: trạm hiện có kế hoạch Running hay không (null = không biết, coi như có). Khi trả false: kết quả OK bị tự
    /// <c>#DISCARD</c> và KHÔNG ghi log, kết quả NG không ghi log.
    /// </summary>
    public Func<bool>? HasRunningPlan { get; set; }

    /// <summary>
    /// US-33: trạm Lần 2 — KHÔNG cấp/in tem (OK vào thẳng chờ quét "THÔNG ĐIỆN LẦN 2 OK — QUÉT TEM TRÊN DÂY"); quét tem bị FR-08 từ chối thì
    /// KHÔNG banner Lưu/Thoát, ghi REJECTED kèm mã tem + lý do và tự <c>#DISCARD</c>. Đặt trước <see cref="Start"/> (UI đọc từ server).
    /// </summary>
    public bool SecondRound { get; set; }

    private bool UseLabels => _labels is not null && !SecondRound;

    /// <summary>
    /// US-35 AC2: chờ Tổ trưởng xác nhận mẫu chuẩn cho kế hoạch đang Running — chưa có xác nhận còn hiệu lực với GM hiện trên máy
    /// (sau Áp dụng kế hoạch, lần kết nối đầu, GM đổi giữa ca, bật lại công tắc). Trong lúc này: OK tự <c>#DISCARD</c>, NG bỏ
    /// qua, KHÔNG ghi log, KHÔNG cho quét. Chỉ xét khi máy đã kết nối (mất kết nối đã có banner riêng). Chưa đọc được trạng thái
    /// xác nhận từ server (<c>_goldenConfirm == null</c>) coi như chưa xác nhận (an toàn) và tự thử đọc lại.
    /// </summary>
    public bool AwaitingGoldenConfirmation
        => _state is not (TesterState.Stopped or TesterState.Disconnected)
           && GoldenCrc is not null
           && (_goldenConfirm is null || (_goldenConfirm.HasRunningPlan && !GoldenMatchesConfirmation()));

    /// <summary>US-35 AC2: máy chưa có mẫu (<c>GM=0000</c>) thì không cho Lưu — chỉ banner "Máy chưa có mẫu — cần Learn".</summary>
    public bool CanConfirmGolden => AwaitingGoldenConfirmation && !NoSample;

    /// <summary>US-35 AC3: GM trên máy khác GM đã xác nhận -> banner thêm dòng "Mẫu trên máy vừa thay đổi — xác nhận lại".</summary>
    public bool GoldenChangedSinceConfirmation
        => AwaitingGoldenConfirmation && _goldenConfirm?.ConfirmedGoldenCrc is { Length: > 0 } && !GoldenMatchesConfirmation();

    /// <summary>US-35 AC1: Model của kế hoạch đang Running (từ server) để hiển thị câu hỏi trên banner.</summary>
    public string? GoldenPlanModel => _goldenConfirm?.Model;

    /// <summary>US-35 AC1: Revision của kế hoạch đang Running (từ server).</summary>
    public string? GoldenPlanRevision => _goldenConfirm?.Revision;

    /// <summary>SEQ của kết quả OK đang giữ — null nếu không giữ kết quả nào.</summary>
    public int? HeldSeq => _held?.Seq;

    /// <summary>Mã tem đang xử lý (đã BIND) — null nếu chưa có.</summary>
    public string? HeldTagCode => _held?.TagCode;

    /// <summary>Chữ trạng thái lớn hiển thị trên AndonBoardWindow.</summary>
    public string StatusText => _state switch
    {
        TesterState.Stopped => string.Empty,
        TesterState.Disconnected => TesterTexts.Disconnected,
        TesterState.Ready when AwaitingGoldenConfirmation => TesterTexts.AwaitGoldenConfirm,
        TesterState.Ready when _wireNgText is not null => _wireNgText,
        TesterState.Ready => TesterTexts.Ready,
        TesterState.Printing => _held switch
        {
            { LabelInFlight: true } => TesterTexts.Printing,
            { Label: null } => TesterTexts.LabelIssueFailed,
            { PrintFailed: true } => TesterTexts.LabelPrintFailed,
            _ => TesterTexts.Printing,
        },
        TesterState.WaitScan when SecondRound => TesterTexts.SecondRoundWaitScan,
        TesterState.WaitScan when UseLabels && _held?.Label is { } label => label.IsReused && label.PrintCount > 0
            ? TesterTexts.ReuseLabel(label.SequenceDisplay)
            : TesterTexts.StickAndScan(label.SequenceDisplay),
        TesterState.WaitScan => TesterTexts.WaitScan,
        TesterState.Binding => TesterTexts.Binding,
        TesterState.Saving => _held switch
        {
            { SaveFailed: true } => TesterTexts.SaveFailed,
            { SavedUnacked: true } => TesterTexts.NotUnlocked,
            _ => TesterTexts.Saving,
        },
        TesterState.Discarding => TesterTexts.Discarding,
        _ => string.Empty,
    };

    /// <summary>
    /// US-11 AC9: chỉ đổi được công tắc khi KHÔNG có kết quả đang chờ (Stopped/Disconnected/Ready). Ở WaitScan/Binding/Saving/
    /// Discarding phải hủy kết quả trước.
    /// </summary>
    public bool CanChangeMode => _state is TesterState.Stopped or TesterState.Disconnected or TesterState.Ready;

    /// <summary>"Hủy kết quả" (cần Tổ trưởng): ở WaitScan, hoặc ở Saving khi lưu lỗi (AC11).</summary>
    public bool CanDiscard => _pending is null && _held is { } h
        && ((_state == TesterState.WaitScan && !h.LabelInFlight)
            || (_state == TesterState.Printing && !h.LabelInFlight)
            || (_state == TesterState.Saving && h.SaveFailed && !h.DbSaved && !h.SaveInFlight));

    /// <summary>true khi controller chạy luồng in tem QR (US-29) — có <see cref="ITesterLabelGateway"/>.</summary>
    public bool LabelMode => UseLabels;

    /// <summary>Tem QR của kết quả đang giữ (đã xin được mã) — null nếu chưa có.</summary>
    public TesterLabel? CurrentLabel => _held?.Label;

    /// <summary>"Thử lại" xin mã tem (AC11): đang Printing mà xin mã lỗi.</summary>
    public bool CanRetryLabel => UseLabels && _state == TesterState.Printing && _pending is null
        && _held is { Label: null, LabelInFlight: false };

    /// <summary>"In lại" (AC11/AC13): có tem, đang chờ dán hoặc in lỗi, không có thao tác nào đang chạy.</summary>
    public bool CanReprint => UseLabels && _pending is null
        && _held is { Label: not null, LabelInFlight: false }
        && (_state == TesterState.WaitScan || (_state == TesterState.Printing && _held.PrintFailed));

    /// <summary>
    /// true khi lần "In lại" tiếp theo cần Tổ trưởng duyệt (AC13: mọi lần in lại) — chỉ đúng khi <see cref="CanReprint"/>.
    /// Không cần duyệt khi tem in lần đầu bị lỗi (PrintCount = 0) hoặc lần in lại đã duyệt + tính lượt nhưng in lỗi.
    /// </summary>
    public bool ReprintNeedsApproval => _held is { Label: { PrintCount: >= 1 }, ReprintCounted: false };

    /// <summary>"Thử lại" ở Saving khi lưu lỗi / chưa nhận UNLOCKED (AC13).</summary>
    public bool CanRetrySave => _state == TesterState.Saving && _pending is null && _held is { } h
        && !h.SaveInFlight && (h.SaveFailed || h.SavedUnacked);

    /// <summary>Mọi thay đổi quan sát được (state, firmware, GM, cờ nút...) — UI đọc lại toàn bộ.</summary>
    public event Action? Changed;

    /// <summary>Thông báo cho người vận hành (DÂY NG, Chưa thông điện, Đã lưu...).</summary>
    public event Action<TesterNotice>? NoticeRaised;

    /// <summary>Scan đã commit lên server (sau BIND_OK) — <c>payload</c> là dữ liệu thô của client (vd <c>ScanResultDto</c>) để UI cập nhật bộ đếm thùng.</summary>
    public event Action<string, object?>? ScanSaved;

    // ---------------------------------------------------------------------------------------------------------
    // Điều khiển vòng đời
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>Bật chế độ dùng máy: mở cổng COM, PING, chờ đồng bộ. Idempotent.</summary>
    public void Start()
    {
        if (_disposed || _state != TesterState.Stopped)
        {
            return;
        }

        _generation++;
        _held = null;
        ClearPending();
        CancelGoldenFetch();
        ClearWireNg();
        _lastNgKey = null;
        _goldenConfirm = null;
        _confirmFetching = false;
        _confirmRefetch = false;
        _lastGoldenChangedKey = null;
        GoldenUnavailable = false;
        _awaitingFirstPong = true;
        _awaitBusyPong = false;
        _linkLostLogged = false;
        _scanBusy = false;
        _testingSince = null;
        SetState(TesterState.Disconnected);
        _link.Start();
        RefreshGoldenConfirmation();
    }

    /// <summary>Tắt chế độ dùng máy (công tắc TẮT): đóng cổng COM, ngừng PING (US-11 AC7). Kết quả đang giữ coi như bỏ. Idempotent.</summary>
    public void Stop()
    {
        if (_state == TesterState.Stopped)
        {
            return;
        }

        _generation++;
        _link.Stop();
        ClearPending();
        _goldenConfirm = null;
        CancelGoldenFetch();
        ClearWireNg();
        if (_held is { } stoppedHeld)
        {
            LogRejected(stoppedHeld, TesterRejectReasons.Stopped);
        }

        _held = null;
        _awaitingFirstPong = false;
        _awaitBusyPong = false;
        _scanBusy = false;
        _testingSince = null;
        SetState(TesterState.Stopped);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _link.PortOpened -= OnLinkPortOpened;
        _link.PortClosed -= OnLinkPortClosed;
        _link.MessageReceived -= OnLinkMessage;
        Stop();
        _link.Dispose();
    }

    // ---------------------------------------------------------------------------------------------------------
    // Thao tác của người dùng
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Mã QR vừa quét (US-12). Ở <c>Ready</c>: gửi <c>#BIND,SEQ=0</c> NGAY, KHÔNG gọi server kiểm tra tem (AC7/AC8). Ở
    /// <c>WaitScan</c>: kiểm tra tem trên server (FR-08, không lưu); hợp lệ -> BIND; bị từ chối -> KHÔNG BIND, máy vẫn khóa (AC3).
    /// </summary>
    public async Task<TesterScanOutcome> HandleScanAsync(string tagCode)
    {
        if (_state == TesterState.Stopped)
        {
            return new TesterScanOutcome(TesterScanOutcomeKind.Blocked, TesterTexts.ScanBlockedStopped);
        }

        if (_state == TesterState.Disconnected)
        {
            return new TesterScanOutcome(TesterScanOutcomeKind.Blocked, TesterTexts.ScanBlockedDisconnected);
        }

        if (GoldenUnavailable)
        {
            // US-34 AC3: chưa có mẫu chuẩn thì không chắc kết quả/log đúng — khóa quét tới khi đọc được (tự thử lại khi có HELLO/RESULT).
            return new TesterScanOutcome(TesterScanOutcomeKind.Blocked, TesterTexts.GoldenUnavailable);
        }

        if (AwaitingGoldenConfirmation)
        {
            // US-35 AC2: chưa được Tổ trưởng xác nhận mẫu chuẩn thì không cho quét.
            return new TesterScanOutcome(TesterScanOutcomeKind.Blocked, TesterTexts.AwaitGoldenConfirm);
        }

        if (_scanBusy || _pending is not null)
        {
            return new TesterScanOutcome(TesterScanOutcomeKind.Busy, TesterTexts.ScanBusy);
        }

        switch (_state)
        {
            case TesterState.Ready:
                // Không giữ kết quả OK: hỏi thẳng máy để nhận đúng lý do (DÂY NG / Chưa thông điện / Đang thông điện...).
                StartPending(PendingKind.BindAtReady, TesterCommand.Bind(0), tagCode);
                return new TesterScanOutcome(TesterScanOutcomeKind.SentToMachine);

            case TesterState.WaitScan when UseLabels:
                return HandleLabelScan(tagCode);

            case TesterState.WaitScan:
                return await CheckAndBindAsync(tagCode);

            default:
                return new TesterScanOutcome(TesterScanOutcomeKind.Busy, TesterTexts.ScanBusy);
        }
    }

    /// <summary>"Hủy kết quả" đã được Tổ trưởng duyệt (AC11): gửi <c>#DISCARD</c>. Trả false nếu lúc này không hủy được.</summary>
    public bool Discard(string approvedBy)
    {
        if (!CanDiscard)
        {
            return false;
        }

        _discardApprover = approvedBy;
        _stateBeforeDiscard = _state;
        SetState(TesterState.Discarding);
        StartPending(PendingKind.Discard, TesterCommand.Discard(_held!.Seq), _held.TagCode);
        return true;
    }

    /// <summary>"Thử lại" (AC13): lưu lại lên server nếu chưa commit, hoặc gửi lại SAVED nếu đã commit mà chưa nhận UNLOCKED.</summary>
    public bool RetrySave()
    {
        if (!CanRetrySave)
        {
            return false;
        }

        var held = _held!;
        held.SaveFailed = false;
        held.SavedUnacked = false;
        if (held.DbSaved)
        {
            SendSaved(held);
        }
        else
        {
            StartSave(held);
        }

        RaiseChanged();
        return true;
    }

    // ---------------------------------------------------------------------------------------------------------
    // Quét tem ở WaitScan
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// US-29 AC12: ở <c>WaitScan</c> với tem đã in — quét ĐÚNG mã vừa in thì BIND (không gọi <c>CheckTagAsync</c>: mã mới sinh
    /// không thể trùng và đây là công đoạn đầu; server vẫn kiểm tra FR-08 khi lưu); quét mã khác -> "SAI TEM", không BIND,
    /// máy vẫn khóa, ghi event <see cref="TesterEventType.LabelMismatch"/>.
    /// </summary>
    private TesterScanOutcome HandleLabelScan(string tagCode)
    {
        var held = _held!;
        if (held.Label is not { } label || held.LabelInFlight)
        {
            return new TesterScanOutcome(TesterScanOutcomeKind.Busy, TesterTexts.ScanBusy);
        }

        if (!string.Equals(tagCode.Trim(), label.TagCode, StringComparison.Ordinal))
        {
            var message = TesterTexts.WrongLabel(label.SequenceDisplay);
            RecordEvent(new TesterEvent(TesterEventType.LabelMismatch, tagCode, held.Seq, $"Quét '{tagCode}' thay vì tem số {label.SequenceDisplay}."));
            Notice(TesterNoticeKind.LabelMismatch, message, tagCode);
            return new TesterScanOutcome(TesterScanOutcomeKind.LabelMismatch, message);
        }

        held.TagCode = label.TagCode;
        SetState(TesterState.Binding);
        StartPending(PendingKind.BindHeld, TesterCommand.Bind(held.Seq), label.TagCode);
        return new TesterScanOutcome(TesterScanOutcomeKind.Bound);
    }

    private async Task<TesterScanOutcome> CheckAndBindAsync(string tagCode)
    {
        var held = _held!;
        var generation = _generation;
        _scanBusy = true;

        TagCheckResult check;
        try
        {
            check = await _api.CheckTagAsync(tagCode, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _scanBusy = false;
            _log.Warn($"Kiểm tra tem '{tagCode}' lỗi: {ex.Message}");
            return new TesterScanOutcome(TesterScanOutcomeKind.ServerError, ex.Message);
        }

        _scanBusy = false;

        // Trong lúc chờ server: có thể rút dây (VOID), mất kết nối, tắt công tắc... => không BIND.
        if (generation != _generation || _state != TesterState.WaitScan || !ReferenceEquals(_held, held) || _pending is not null)
        {
            return new TesterScanOutcome(TesterScanOutcomeKind.Aborted, TesterTexts.StateChanged);
        }

        if (!check.Accepted)
        {
            if (SecondRound)
            {
                // US-33 AC4/AC5: TĐ2 — mọi lý do từ chối của FR-08: không BIND, không lưu Scan, không Lưu/Thoát (US-27); ghi REJECTED
                // (mã tem + lý do) rồi tự #DISCARD để máy mở khóa, người vận hành mang dây về TĐ1.
                held.TagCode = tagCode;
                var reason = string.IsNullOrWhiteSpace(check.RejectionReason) ? "Scan bị từ chối." : check.RejectionReason;
                LogRejected(held, reason);
                var text = TesterTexts.SecondRoundRejected(reason);
                AutoDiscardHeld(held, TesterNoticeKind.TagRejected, text);
                return new TesterScanOutcome(TesterScanOutcomeKind.RejectedAutoDiscarded, text);
            }

            return new TesterScanOutcome(TesterScanOutcomeKind.Rejected, check.RejectionReason ?? string.Empty, check.Payload);
        }

        held.TagCode = tagCode;
        SetState(TesterState.Binding);
        StartPending(PendingKind.BindHeld, TesterCommand.Bind(held.Seq), tagCode);
        return new TesterScanOutcome(TesterScanOutcomeKind.Bound);
    }

    // ---------------------------------------------------------------------------------------------------------
    // Sự kiện từ link (luồng nền -> luồng xử lý duy nhất)
    // ---------------------------------------------------------------------------------------------------------

    private void OnLinkPortOpened() => _dispatcher.Post(HandlePortOpened);

    private void OnLinkPortClosed(string reason) => _dispatcher.Post(() => HandlePortClosed(reason));

    private void OnLinkMessage(TesterMessage message) => _dispatcher.Post(() => HandleMessage(message));

    private void HandlePortOpened()
    {
        if (_state == TesterState.Stopped)
        {
            return;
        }

        // Cổng vừa (mở lại) mở: chờ HELLO + PONG đầu tiên rồi mới đồng bộ (spec-app 7.3). TesterLink đã gửi #HELLO?.
        _awaitingFirstPong = true;
        ClearPending();
    }

    private void HandlePortClosed(string reason)
    {
        if (_state == TesterState.Stopped)
        {
            return;
        }

        var wasConnected = _state != TesterState.Disconnected;
        ClearPending();
        CancelGoldenFetch();
        ClearWireNg();
        _awaitBusyPong = false;
        _awaitingFirstPong = true;
        SetState(TesterState.Disconnected);

        if (wasConnected)
        {
            // US-14 AC3/AC6: giữ kết quả (nếu có) trong bộ nhớ, chờ đồng bộ lại; ghi event, chặn quét.
            _linkLostLogged = true;
            RecordEvent(new TesterEvent(TesterEventType.LinkLost, Seq: _held?.Seq, TagCode: _held?.TagCode, Detail: reason));
            Notice(TesterNoticeKind.LinkLost, TesterTexts.LinkLost);
        }
    }

    private void HandleMessage(TesterMessage message)
    {
        if (_disposed || _state == TesterState.Stopped)
        {
            return;
        }

        switch (message)
        {
            case HelloMessage hello:
                HandleHello(hello);
                break;
            case PongMessage pong:
                HandlePong(pong);
                break;
            case ResultMessage result:
                HandleResult(result);
                break;
            case GoldenMessage golden:
                HandleGolden(golden);
                break;
            case BindOkMessage bindOk:
                HandleBindOk(bindOk);
                break;
            case BindFailMessage bindFail:
                HandleBindFail(bindFail);
                break;
            case UnlockedMessage unlocked:
                HandleUnlocked(unlocked);
                break;
            case VoidMessage voided:
                HandleVoid(voided);
                break;
            case ErrorMessage error:
                HandleError(error);
                break;
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // HELLO / PONG / đồng bộ lại
    // ---------------------------------------------------------------------------------------------------------

    private void HandleHello(HelloMessage hello)
    {
        var previousBoot = BootId;
        if (Firmware is not null && !string.Equals(Firmware, hello.Firmware, StringComparison.Ordinal))
        {
            // Firmware khác (nạp lại) -> phải biết lại có NETS hay không.
            NetsSupported = null;
        }

        Firmware = hello.Firmware;
        Pins = hello.Pins;
        BootId = hello.BootId;
        UpdateMachineGolden(hello.GoldenCrc);
        _log.Info($"HELLO: FW={hello.Firmware} PINS={hello.Pins} GM={hello.GoldenCrc} BOOT={hello.BootId}");

        if (previousBoot is not null && !string.Equals(previousBoot, hello.BootId, StringComparison.OrdinalIgnoreCase))
        {
            _testingSince = null;
            ClearWireNg();
            // Máy đã reset: kết quả đang chờ (nếu có) mất (US-14 AC5).
            if (_held is { } held)
            {
                LogRejected(held, TesterRejectReasons.MachineReboot);
                RecordEvent(new TesterEvent(TesterEventType.VoidReboot, held.TagCode, held.Seq, $"BOOT {previousBoot} -> {hello.BootId}"));
                ClearPending();
                _awaitBusyPong = false;
                _held = null;
                if (_state is TesterState.WaitScan or TesterState.Binding or TesterState.Saving or TesterState.Discarding)
                {
                    SetState(TesterState.Ready);
                }

                Notice(TesterNoticeKind.MachineReset, TesterTexts.MachineReset);
            }
        }

        EnsureGolden(hello.GoldenCrc);
        RaiseChanged();
    }

    private void HandlePong(PongMessage pong)
    {
        TrackTestingStart(pong);

        // Cờ "chưa có mẫu" theo PONG: ST=NO_SAMPLE bật; trạng thái khác thì giữ theo GM đã biết (HELLO/RESULT).
        if (pong.State == MachineState.NoSample)
        {
            NoSample = true;
        }
        else if (GoldenCrc is not null)
        {
            NoSample = IsEmptyGoldenCrc(GoldenCrc);
        }

        if (_awaitingFirstPong)
        {
            _awaitingFirstPong = false;
            SyncAfterConnect(pong);
            return;
        }

        if (_awaitBusyPong && _state == TesterState.Binding && _held is { } held)
        {
            _awaitBusyPong = false;
            ReconcileAfterBusy(pong, held);
            return;
        }

        if (AwaitingGoldenConfirmation && _held is null && pong.State == MachineState.WaitBind && pong.Seq > 0)
        {
            // US-35 AC2: máy còn giữ 1 kết quả OK chưa bị hủy (DISCARD trước đó có thể rơi mất) — hủy lại.
            _link.Send(TesterCommand.Discard(pong.Seq));
        }

        RaiseChanged();
    }

    /// <summary>
    /// US-29 AC5: ghi nhận thời điểm đầu tiên thấy máy ở <c>TESTING</c> (không sửa firmware — chỉ dựa PONG). Giữ nguyên qua
    /// các PONG TESTING tiếp theo; xóa khi máy về trạng thái không còn liên quan tới 1 lượt kiểm tra (IDLE/NO_SAMPLE/...).
    /// WAIT_BIND/BINDING KHÔNG xóa vì RESULT có thể đến sau PONG đó.
    /// </summary>
    private void TrackTestingStart(PongMessage pong)
    {
        switch (pong.State)
        {
            case MachineState.Testing:
                _testingSince ??= _now();
                // US-34 AC1: bắt đầu thông điện lại -> bỏ banner DÂY NG của lượt trước.
                ClearWireNg();
                break;
            case MachineState.WaitBind:
            case MachineState.Binding:
                break;
            default:
                _testingSince = null;
                break;
        }
    }

    /// <summary>Đồng bộ lại theo PONG đầu tiên sau khi (tái) kết nối — bảng spec-app 7.3 / US-14 AC5.</summary>
    private void SyncAfterConnect(PongMessage pong)
    {
        RefreshGoldenConfirmation();
        if (_linkLostLogged)
        {
            _linkLostLogged = false;
            RecordEvent(new TesterEvent(TesterEventType.LinkRestored, Detail: $"FW={Firmware} BOOT={BootId}"));
            Notice(TesterNoticeKind.LinkRestored, TesterTexts.LinkRestored);
        }

        ClearWireNg();
        var held = _held;
        var machineSeq = pong.Seq;

        if (pong.State == MachineState.WaitBind && machineSeq > 0)
        {
            if (held is not null && held.Seq == machineSeq)
            {
                // Máy vẫn giữ đúng kết quả App giữ -> tiếp tục WaitScan (US-29: hoặc Printing nếu chưa xin/in xong tem).
                ResumeLabelState(held);
                return;
            }

            // Máy có kết quả mà App không giữ (hoặc giữ cái khác) -> lấy lại bằng #RESULT?.
            ReplaceHeldAndRecover(held, "máy giữ kết quả khác SEQ");
            return;
        }

        if (pong.State == MachineState.Binding && machineSeq > 0)
        {
            if (held is not null && held.Seq == machineSeq)
            {
                // Máy đã BIND_OK: coi như App đã nhận BIND_OK (BIND_OK có thể rơi mất đúng lúc mất link) -> tiếp tục Saving.
                held.BindAcked = true;
                SetState(TesterState.Saving);
                ResumeSaving(held);
                return;
            }

            ReplaceHeldAndRecover(held, "máy đang chờ SAVED cho kết quả khác SEQ");
            return;
        }

        // SEQ = 0 (hoặc trạng thái không liên quan tới kết quả đang chờ): máy không giữ kết quả nào.
        if (held is not null)
        {
            _held = null;
            if (held.DbSaved)
            {
                // US-12 AC16: đã commit lên server nhưng mất kết nối trước UNLOCKED — bản ghi vẫn hợp lệ (đã có BIND_OK),
                // máy tự mở khóa sau khi mất link quá 5 giây. Không phải sự cố, không ghi VOID.
                Notice(TesterNoticeKind.Saved, TesterTexts.Saved(held.TagCode ?? string.Empty), held.TagCode);
            }
            else
            {
                // Máy đã hủy (mất link quá lâu) -> kết quả của App không còn hiệu lực.
                LogRejected(held, TesterRejectReasons.LinkLost);
                RecordEvent(new TesterEvent(TesterEventType.VoidLinkLost, held.TagCode, held.Seq, "Máy không còn giữ kết quả sau khi kết nối lại."));
                Notice(TesterNoticeKind.ResultVoidedByMachine, TesterTexts.ResultVoidedByMachine);
            }
        }

        SetState(TesterState.Ready);
    }

    private void ReplaceHeldAndRecover(HeldResult? previousHeld, string detail)
    {
        if (previousHeld is not null)
        {
            LogRejected(previousHeld, TesterRejectReasons.LinkLost);
            RecordEvent(new TesterEvent(TesterEventType.VoidLinkLost, previousHeld.TagCode, previousHeld.Seq, $"Kết quả cũ bị thay thế: {detail}."));
            _held = null;
        }

        SetState(TesterState.Ready);
        StartPending(PendingKind.ResultQuery, TesterCommand.ResultQuery());
    }

    /// <summary>AC10: sau BUSY ở Binding, đối chiếu PONG đầu tiên để biết máy đang ở đâu.</summary>
    private void ReconcileAfterBusy(PongMessage pong, HeldResult held)
    {
        if (pong.State == MachineState.Binding && pong.Seq == held.Seq)
        {
            held.BindAcked = true;
            SetState(TesterState.Saving);
            ResumeSaving(held);
            return;
        }

        if (pong.State == MachineState.WaitBind && pong.Seq == held.Seq)
        {
            // BIND lần trước chưa được xử lý: về WaitScan để quét lại.
            SetState(TesterState.WaitScan);
            Notice(TesterNoticeKind.ResultRecovered, TesterTexts.ResultRecovered, held.TagCode);
            return;
        }

        LogRejected(held, TesterRejectReasons.ResultGone);
        RecordEvent(new TesterEvent(TesterEventType.BindFail, held.TagCode, held.Seq, $"Sau BUSY máy báo ST={pong.RawState},SEQ={pong.Seq} — mất kết quả."));
        _held = null;
        SetState(TesterState.Ready);
        Notice(TesterNoticeKind.WireRemoved, TesterTexts.WireRemoved);
    }

    // ---------------------------------------------------------------------------------------------------------
    // RESULT / BIND_OK / BIND_FAIL / UNLOCKED / VOID / ERR
    // ---------------------------------------------------------------------------------------------------------

    private void HandleResult(ResultMessage result)
    {
        if (_state == TesterState.Disconnected)
        {
            // Chưa đồng bộ xong: bỏ qua, bước đồng bộ (PONG đầu tiên) sẽ gửi #RESULT? nếu máy đang giữ kết quả.
            _log.Debug($"Bỏ qua RESULT SEQ={result.Seq} khi chưa đồng bộ.");
            return;
        }

        if (result.Kind == TesterResultKind.Ng)
        {
            HandleNgResult(result);
            return;
        }

        if (result.Kind != TesterResultKind.Ok)
        {
            _log.Warn($"RESULT với R={result.Result} không hợp lệ — bỏ qua.");
            return;
        }

        // US-34 AC7: có NETS = firmware mới; thiếu NETS = firmware cũ (vẫn chạy luồng OK như trước, log ghi Nets = null).
        NetsSupported = result.Nets is not null;
        ClearWireNg();
        EnsureGolden(result.GoldenCrc);

        if (_lastResultGoldenCrc is not null && !string.Equals(_lastResultGoldenCrc, result.GoldenCrc, StringComparison.OrdinalIgnoreCase))
        {
            _log.Info($"Mẫu (golden matrix) đã thay đổi: {_lastResultGoldenCrc} -> {result.GoldenCrc}");
        }

        _lastResultGoldenCrc = result.GoldenCrc;
        UpdateMachineGolden(result.GoldenCrc);

        if (AwaitingGoldenConfirmation && _held is null)
        {
            // US-35 AC2: chưa xác nhận mẫu chuẩn -> tự #DISCARD kết quả OK, không giữ, không ghi log, không cho quét.
            if (_pending?.Kind == PendingKind.ResultQuery)
            {
                ClearPending();
            }

            _log.Info($"RESULT OK SEQ={result.Seq} khi chờ xác nhận mẫu chuẩn — tự #DISCARD.");
            _link.Send(TesterCommand.Discard(result.Seq));
            Notice(TesterNoticeKind.GoldenConfirmRequired, TesterTexts.AwaitGoldenConfirm);
            RaiseChanged();
            return;
        }

        switch (_state)
        {
            case TesterState.Ready:
            case TesterState.WaitScan:
                var recovered = _pending?.Kind == PendingKind.ResultQuery;
                if (recovered)
                {
                    ClearPending();
                }

                var isNewResult = _held is null || _held.Seq != result.Seq;
                if (isNewResult)
                {
                    if (BootId is null)
                    {
                        // Chưa biết BOOT (HELLO rơi mất): hỏi lại để có bộ khóa (BOOT, SEQ) chống lưu trùng.
                        _link.Send(TesterCommand.HelloQuery());
                    }

                    var received = _now();
                    _held = new HeldResult(result.Seq, result.GoldenCrc, BootId ?? string.Empty, received)
                    {
                        // US-29 AC5: thời điểm thấy TESTING qua PONG (null nếu không bắt được -> server tính theo takt time).
                        TestStartedAt = _testingSince is { } since && since <= received ? since : null,
                        Nets = result.Nets,
                    };
                    _testingSince = null;

                    if (HasRunningPlan?.Invoke() == false)
                    {
                        // US-34 AC5: chưa có kế hoạch Running -> không ghi log, tự #DISCARD, banner "Chưa áp dụng kế hoạch".
                        _held.SuppressLog = true;
                        AutoDiscardWithoutPlan(_held);
                        break;
                    }
                }

                if (!UseLabels)
                {
                    SetState(TesterState.WaitScan);
                }
                else if (isNewResult)
                {
                    // US-29 AC10: OK -> xin mã + in tem trước khi cho quét.
                    SetState(TesterState.Printing);
                    StartLabelFlow(_held!);
                }
                else
                {
                    ResumeLabelState(_held!);
                }

                if (recovered)
                {
                    Notice(TesterNoticeKind.ResultRecovered, TesterTexts.ResultRecovered);
                }

                break;

            default:
                // Binding/Saving/Discarding: máy không thể sinh kết quả mới; RESULT trùng SEQ (gửi lại) hoặc lạ -> bỏ qua.
                _log.Debug($"Bỏ qua RESULT SEQ={result.Seq} khi đang ở {_state}.");
                break;
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // US-34: kết quả NG, mẫu chuẩn (#GOLDEN), log thông điện
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// US-34 AC1: máy báo NG — ghi 1 dòng log NG (không mã tem), hiện lỗi HỞ/CHẬP, ở lại <c>Ready</c>. KHÔNG gửi
    /// BIND/SAVED/DISCARD (máy không khóa, rút dây được ngay).
    /// </summary>
    private void HandleNgResult(ResultMessage result)
    {
        if (_state != TesterState.Ready)
        {
            // Máy chỉ gửi NG khi không giữ kết quả OK nào — nếu App đang giữ OK thì lệch trạng thái, không đoán.
            _log.Warn($"Bỏ qua RESULT NG SEQ={result.Seq} khi đang ở {_state}.");
            return;
        }

        var boot = BootId ?? string.Empty;
        if (_lastNgKey is { } last && last.Seq == result.Seq && string.Equals(last.Boot, boot, StringComparison.OrdinalIgnoreCase))
        {
            _log.Debug($"Bỏ qua RESULT NG SEQ={result.Seq} trùng lần trước.");
            return;
        }

        _lastNgKey = (boot, result.Seq);
        if (result.Nets is not null)
        {
            NetsSupported = true;
        }

        UpdateMachineGolden(result.GoldenCrc);
        if (AwaitingGoldenConfirmation)
        {
            // US-35 AC2: chưa xác nhận mẫu chuẩn -> bỏ qua kết quả NG, không ghi log, không banner.
            return;
        }

        EnsureGolden(result.GoldenCrc);

        var received = _now();
        DateTime? startedAt = _testingSince is { } since && since <= received ? since : null;
        _testingSince = null;

        _wireNgGm = result.GoldenCrc;
        _wireNgNets = result.Nets ?? string.Empty;
        _wireNgText = TesterTexts.WireNgWithDefects(ComputeDefectText(_wireNgGm, _wireNgNets));

        PostTestLog(new TesterTestLogEntry(
            TesterLogResult.Ng, boot, result.Seq, result.GoldenCrc, result.Nets, Firmware, startedAt, received));

        Notice(TesterNoticeKind.WireNg, _wireNgText);
        RaiseChanged();
    }

    /// <summary>Chuỗi lỗi HỞ/CHẬP so mẫu đã biết với NETS đo được; null khi chưa có mẫu của GM đó hoặc NETS sai cú pháp.</summary>
    private string? ComputeDefectText(string? goldenCrc, string? nets)
    {
        if (string.IsNullOrEmpty(goldenCrc) || !_goldenNets.TryGetValue(goldenCrc, out var goldenNets))
        {
            return null;
        }

        var diff = TesterNetlist.Compare(goldenNets, nets);
        return diff is null || diff.IsMatch ? null : diff.ToText();
    }

    private void ClearWireNg()
    {
        _wireNgText = null;
        _wireNgGm = null;
        _wireNgNets = null;
    }

    /// <summary>
    /// US-34 AC3: xử lý <c>#GOLDEN</c> (trả lời <c>#GOLDEN?</c> hoặc máy tự gửi sau khi Lưu mẫu): nhớ mẫu, đẩy lên server (mỗi GM
    /// 1 lần), cập nhật banner DÂY NG nếu đang chờ mẫu để tính lỗi.
    /// </summary>
    private void HandleGolden(GoldenMessage golden)
    {
        NetsSupported = true;
        CancelGoldenFetch();
        GoldenUnavailable = false;
        UpdateMachineGolden(golden.GoldenCrc);
        _log.Info($"GOLDEN: GM={golden.GoldenCrc} PINS={golden.Pins} NETS={golden.Nets}");

        if (NoSample)
        {
            // Máy chưa có mẫu (GM=0000): không có gì để lưu, banner "Máy chưa có mẫu — cần Learn" lo phần còn lại.
            RaiseChanged();
            return;
        }

        var normalized = TesterNetlist.Normalize(golden.Nets) ?? golden.Nets;
        _goldenNets[golden.GoldenCrc] = normalized;
        if (!_goldenUploaded.Contains(golden.GoldenCrc))
        {
            _goldenUnuploaded[golden.GoldenCrc] = new TesterGoldenSave(golden.GoldenCrc, golden.Pins, normalized, Firmware, BootId);
            StartGoldenUpload(golden.GoldenCrc, 1);
        }

        if (_wireNgGm is not null && string.Equals(_wireNgGm, golden.GoldenCrc, StringComparison.OrdinalIgnoreCase))
        {
            _wireNgText = TesterTexts.WireNgWithDefects(ComputeDefectText(_wireNgGm, _wireNgNets));
        }

        RaiseChanged();
    }

    private sealed class GoldenFetch
    {
        public GoldenFetch(string goldenCrc) => GoldenCrc = goldenCrc;

        public string GoldenCrc { get; }

        public int Attempts { get; set; } = 1;

        public IDisposable? Timer { get; set; }
    }

    /// <summary>
    /// US-34 AC3: gặp GM chưa biết (HELLO/RESULT) -> gửi <c>#GOLDEN?</c> (độc lập với lệnh chờ phản hồi <see cref="_pending"/>,
    /// timeout <see cref="TesterOptions.CommandTimeoutMs"/>, tối đa <see cref="MaxAttempts"/> lần gửi = gửi đầu + thử lại 2 lần).
    /// GM đã có mẫu trong bộ nhớ nhưng chưa đẩy được lên server thì đẩy lại, không hỏi máy.
    /// </summary>
    private void EnsureGolden(string? goldenCrc)
    {
        if (string.IsNullOrEmpty(goldenCrc) || IsEmptyGoldenCrc(goldenCrc) || NetsSupported == false || _state == TesterState.Stopped)
        {
            return;
        }

        if (_goldenNets.ContainsKey(goldenCrc))
        {
            GoldenUnavailable = false;
            if (!_goldenUploaded.Contains(goldenCrc) && !_goldenUploading.Contains(goldenCrc) && _goldenUnuploaded.ContainsKey(goldenCrc))
            {
                StartGoldenUpload(goldenCrc, 1);
            }

            return;
        }

        if (_goldenFetch is not null)
        {
            return;
        }

        var fetch = new GoldenFetch(goldenCrc);
        _goldenFetch = fetch;
        _link.Send(TesterCommand.GoldenQuery(goldenCrc));
        ArmGoldenTimer(fetch);
    }

    private void ArmGoldenTimer(GoldenFetch fetch)
    {
        fetch.Timer?.Dispose();
        fetch.Timer = _scheduler.Schedule(TimeSpan.FromMilliseconds(_options.CommandTimeoutMs), () => OnGoldenTimeout(fetch));
    }

    private void OnGoldenTimeout(GoldenFetch fetch)
    {
        if (!ReferenceEquals(_goldenFetch, fetch))
        {
            return;
        }

        if (_state is TesterState.Stopped or TesterState.Disconnected)
        {
            CancelGoldenFetch();
            return;
        }

        if (fetch.Attempts < MaxAttempts)
        {
            fetch.Attempts++;
            _log.Warn($"#GOLDEN? không phản hồi — gửi lại lần {fetch.Attempts}/{MaxAttempts}.");
            _link.Send(TesterCommand.GoldenQuery(fetch.GoldenCrc));
            ArmGoldenTimer(fetch);
            return;
        }

        _log.Warn($"#GOLDEN? không phản hồi sau {MaxAttempts} lần gửi.");
        _goldenFetch = null;
        GoldenUnavailable = true;
        FlushDeferredLogs(fetch.GoldenCrc);
        RaiseChanged();
    }

    private void CancelGoldenFetch()
    {
        _goldenFetch?.Timer?.Dispose();
        _goldenFetch = null;
    }

    private void StartGoldenUpload(string goldenCrc, int attempt)
    {
        if (!_goldenUnuploaded.TryGetValue(goldenCrc, out var save))
        {
            return;
        }

        _goldenUploading.Add(goldenCrc);
        _ = UploadGoldenAsync(save, attempt);
    }

    private async Task UploadGoldenAsync(TesterGoldenSave save, int attempt)
    {
        Exception? error = null;
        try
        {
            await _api.SaveGoldenAsync(save, CancellationToken.None);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        _dispatcher.Post(() => OnGoldenUploaded(save, attempt, error));
    }

    private void OnGoldenUploaded(TesterGoldenSave save, int attempt, Exception? error)
    {
        _goldenUploading.Remove(save.GoldenCrc);
        if (error is null)
        {
            _goldenUploaded.Add(save.GoldenCrc);
            _goldenUnuploaded.Remove(save.GoldenCrc);
            FlushDeferredLogs(save.GoldenCrc);
            return;
        }

        _log.Warn($"Lưu mẫu chuẩn GM={save.GoldenCrc} lên server thất bại (lần {attempt}): {error.Message}");
        if (attempt < MaxAttempts && !_disposed)
        {
            _goldenUploading.Add(save.GoldenCrc);
            _scheduler.Schedule(TimeSpan.FromMilliseconds(_options.CommandTimeoutMs), () =>
            {
                _goldenUploading.Remove(save.GoldenCrc);
                StartGoldenUpload(save.GoldenCrc, attempt + 1);
            });
            return;
        }

        // Hết số lần thử: vẫn gửi các log đang chờ (server sẽ không tính được cột Lỗi cho chúng); lần gặp GM sau sẽ đẩy lại mẫu.
        FlushDeferredLogs(save.GoldenCrc);
    }

    /// <summary>
    /// Gửi 1 dòng log NG/REJECTED lên server. Không có kế hoạch Running (<see cref="HasRunningPlan"/> = false) -> bỏ (AC5). Log
    /// NG phải đợi mẫu chuẩn của GM lên server trước (server tự tính cột Lỗi từ mẫu trong DB).
    /// </summary>
    private void PostTestLog(TesterTestLogEntry entry)
    {
        if (HasRunningPlan?.Invoke() == false)
        {
            _log.Info($"Không ghi log thông điện SEQ={entry.Seq} ({entry.Result}): trạm chưa có kế hoạch Running.");
            return;
        }

        if (entry.Result == TesterLogResult.Ng && NetsSupported == true && !string.IsNullOrEmpty(entry.GoldenCrc)
            && !IsEmptyGoldenCrc(entry.GoldenCrc) && !_goldenUploaded.Contains(entry.GoldenCrc)
            && (_goldenFetch is not null || _goldenUploading.Contains(entry.GoldenCrc) || _goldenUnuploaded.ContainsKey(entry.GoldenCrc)))
        {
            _deferredLogs.Add(entry);
            return;
        }

        _ = SendTestLogAsync(entry, 1);
    }

    private void FlushDeferredLogs(string goldenCrc)
    {
        var ready = _deferredLogs.Where(e => string.Equals(e.GoldenCrc, goldenCrc, StringComparison.OrdinalIgnoreCase)).ToList();
        foreach (var entry in ready)
        {
            _deferredLogs.Remove(entry);
            _ = SendTestLogAsync(entry, 1);
        }
    }

    private async Task SendTestLogAsync(TesterTestLogEntry entry, int attempt)
    {
        Exception? error = null;
        try
        {
            await _api.RecordTestLogAsync(entry, CancellationToken.None);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        if (error is null)
        {
            return;
        }

        _log.Warn($"Ghi log thông điện {entry.Result} SEQ={entry.Seq} lỗi (lần {attempt}/{MaxAttempts}): {error.Message}");
        if (attempt < MaxAttempts && !_disposed)
        {
            _dispatcher.Post(() => _scheduler.Schedule(
                TimeSpan.FromMilliseconds(_options.CommandTimeoutMs), () => _ = SendTestLogAsync(entry, attempt + 1)));
        }
    }

    /// <summary>
    /// US-34 AC2: kết quả OK kết thúc mà KHÔNG lưu được Scan -> đúng 1 dòng log <c>REJECTED</c> kèm lý do (và mã tem nếu đã quét).
    /// Không ghi khi đã/đang lưu Scan (log OK do server ghi cùng giao dịch) hoặc đã ghi rồi.
    /// </summary>
    private void LogRejected(HeldResult held, string reason)
    {
        if (held.LogWritten || held.SuppressLog || held.DbSaved || held.SaveInFlight)
        {
            return;
        }

        held.LogWritten = true;
        PostTestLog(new TesterTestLogEntry(
            TesterLogResult.Rejected,
            string.IsNullOrEmpty(held.BootId) ? BootId ?? string.Empty : held.BootId,
            held.Seq,
            held.GoldenCrc,
            held.Nets,
            Firmware,
            held.TestStartedAt,
            held.ReceivedAt,
            held.TagCode,
            reason));
    }

    /// <summary>US-34 AC5: OK mà trạm chưa có kế hoạch Running -> tự hủy kết quả trên máy, không log.</summary>
    private void AutoDiscardWithoutPlan(HeldResult held)
        => AutoDiscardHeld(held, TesterNoticeKind.NoActivePlan, TesterTexts.NoActivePlan);

    /// <summary>Tự #DISCARD kết quả OK đang giữ (không cần Tổ trưởng), không ghi log; thông báo <paramref name="kind"/> thay cho "Đã hủy kết quả".</summary>
    private void AutoDiscardHeld(HeldResult held, TesterNoticeKind kind, string text)
    {
        held.SuppressLog = true;
        held.SuppressKind = kind;
        held.SuppressText = text;
        _discardApprover = null;
        _stateBeforeDiscard = TesterState.WaitScan;
        SetState(TesterState.Discarding);
        StartPending(PendingKind.Discard, TesterCommand.Discard(held.Seq), null);
        Notice(kind, text);
    }

    // ---------------------------------------------------------------------------------------------------------
    // US-35: xác nhận mẫu chuẩn khi áp dụng kế hoạch
    // ---------------------------------------------------------------------------------------------------------

    private bool GoldenMatchesConfirmation()
        => _goldenConfirm?.ConfirmedGoldenCrc is { Length: > 0 } confirmed
           && GoldenCrc is not null
           && string.Equals(confirmed, GoldenCrc, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Cập nhật GM trên máy (HELLO/RESULT/#GOLDEN). GM đổi so với mẫu đã xác nhận -> ghi event <c>GOLDEN_CHANGED</c> và tự hủy
    /// kết quả OK đang giữ (US-35 AC3).
    /// </summary>
    private void UpdateMachineGolden(string goldenCrc)
    {
        GoldenCrc = goldenCrc;
        NoSample = IsEmptyGoldenCrc(goldenCrc);
        OnConfirmationInputsChanged();
    }

    private void OnConfirmationInputsChanged()
    {
        if (_goldenConfirm?.ConfirmedGoldenCrc is { Length: > 0 } confirmed && GoldenCrc is not null
            && _state is not (TesterState.Stopped) && !string.Equals(confirmed, GoldenCrc, StringComparison.OrdinalIgnoreCase))
        {
            var key = $"{confirmed}>{GoldenCrc}";
            if (!string.Equals(_lastGoldenChangedKey, key, StringComparison.Ordinal))
            {
                _lastGoldenChangedKey = key;
                RecordEvent(new TesterEvent(TesterEventType.GoldenChanged, Detail: $"{confirmed} -> {GoldenCrc}"));
            }
        }

        if (AwaitingGoldenConfirmation && _held is { SuppressLog: false } held && _pending is null
            && _state is TesterState.WaitScan or TesterState.Printing)
        {
            AutoDiscardHeld(held, TesterNoticeKind.GoldenConfirmRequired, TesterTexts.AwaitGoldenConfirm);
        }
    }

    /// <summary>
    /// US-35: đọc lại xác nhận mẫu chuẩn từ server (Andon gọi khi kế hoạch đổi / sau khi quay lại từ màn hình Tổ trưởng; controller tự
    /// gọi lúc Start và khi đồng bộ lại). Idempotent — gọi chồng thì chạy lại 1 lần sau khi lần hiện tại xong; lỗi mạng tự thử lại sau 5 giây.
    /// </summary>
    public void RefreshGoldenConfirmation()
    {
        if (_disposed || _state == TesterState.Stopped)
        {
            return;
        }

        if (_confirmFetching)
        {
            _confirmRefetch = true;
            return;
        }

        _confirmFetching = true;
        _ = FetchGoldenConfirmationAsync(_generation);
    }

    private async Task FetchGoldenConfirmationAsync(int generation)
    {
        TesterGoldenConfirmationState? state = null;
        Exception? error = null;
        try
        {
            state = await _api.GetGoldenConfirmationAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        _dispatcher.Post(() => OnGoldenConfirmationFetched(generation, state, error));
    }

    private void OnGoldenConfirmationFetched(int generation, TesterGoldenConfirmationState? state, Exception? error)
    {
        if (generation != _generation)
        {
            return;
        }

        _confirmFetching = false;
        if (error is not null || state is null)
        {
            _log.Warn($"Không đọc được xác nhận mẫu chuẩn từ server: {error?.Message} — tự thử lại sau 5 giây.");
            _scheduler.Schedule(TimeSpan.FromSeconds(5), RefreshGoldenConfirmation);
            RaiseChanged();
            return;
        }

        _goldenConfirm = state;
        OnConfirmationInputsChanged();
        RaiseChanged();

        if (_confirmRefetch)
        {
            _confirmRefetch = false;
            RefreshGoldenConfirmation();
        }
    }

    /// <summary>
    /// US-35 AC1: Tổ trưởng bấm "ĐÃ CÀI ĐÚNG — ĐĂNG NHẬP ĐỂ LƯU" và đã đăng nhập (token CỦA LẦN NÀY, permission <c>TesterGolden.Confirm</c>):
    /// lưu xác nhận cho GM hiện trên máy. Lỗi -> banner giữ nguyên.
    /// </summary>
    public async Task<TesterGoldenConfirmOutcome> ConfirmGoldenAsync(string supervisorAccessToken)
    {
        if (!CanConfirmGolden || GoldenCrc is null)
        {
            return new TesterGoldenConfirmOutcome(false, "Lúc này không xác nhận được mẫu chuẩn.");
        }

        var goldenCrc = GoldenCrc;
        var generation = _generation;
        try
        {
            await _api.ConfirmGoldenAsync(supervisorAccessToken, goldenCrc, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _log.Warn($"Xác nhận mẫu chuẩn GM={goldenCrc} thất bại: {ex.Message}");
            return new TesterGoldenConfirmOutcome(false, ex.Message);
        }

        if (generation == _generation && _goldenConfirm is { } current)
        {
            _goldenConfirm = current with { ConfirmedGoldenCrc = goldenCrc };
            _lastGoldenChangedKey = null;
            RaiseChanged();
            RefreshGoldenConfirmation(); // lấy lại bản chuẩn từ server (người xác nhận, thời điểm).
        }

        return new TesterGoldenConfirmOutcome(true);
    }

    private void HandleBindOk(BindOkMessage bindOk)
    {
        var held = _held;
        if (held is null || held.Seq != bindOk.Seq)
        {
            _log.Warn($"BIND_OK SEQ={bindOk.Seq} không khớp kết quả đang giữ ({held?.Seq.ToString() ?? "không có"}) — bỏ qua.");
            return;
        }

        // BIND_OK hợp lệ khi đang Binding, hoặc "muộn" (hết lượt gửi lại, App đã về WaitScan) miễn đã có tem (BIND đã gửi).
        if (_state is not (TesterState.Binding or TesterState.WaitScan) || held.TagCode is null)
        {
            _log.Warn($"BIND_OK SEQ={bindOk.Seq} ngoài dự kiến ở trạng thái {_state} — bỏ qua.");
            return;
        }

        if (_pending?.Kind == PendingKind.BindHeld)
        {
            ClearPending();
        }

        _awaitBusyPong = false;
        held.BindAcked = true;
        SetState(TesterState.Saving);
        StartSave(held);
    }

    private void HandleBindFail(BindFailMessage fail)
    {
        var pending = _pending;
        if (pending is null || pending.Kind is not (PendingKind.BindAtReady or PendingKind.BindHeld))
        {
            _log.Warn($"BIND_FAIL REASON={fail.RawReason} khi không chờ BIND — bỏ qua.");
            return;
        }

        if (pending.Kind == PendingKind.BindAtReady)
        {
            HandleBindFailAtReady(fail, pending);
            return;
        }

        HandleBindFailWhileBinding(fail, pending);
    }

    private void HandleBindFailAtReady(BindFailMessage fail, Pending pending)
    {
        var tag = pending.Tag;
        switch (fail.Reason)
        {
            case BindFailReason.Busy:
                // Máy báo bận: gửi lại tối đa 2 lần rồi báo.
                if (pending.Attempts < MaxAttempts)
                {
                    pending.Attempts++;
                    _link.Send(pending.Command);
                    ArmTimer(pending);
                    return;
                }

                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, Detail: "BUSY"));
                Notice(TesterNoticeKind.BindBusy, TesterTexts.BindBusyFinal, tag);
                return;

            case BindFailReason.Ng:
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.ScanOnNg, tag, Detail: "Quét QR khi dây NG còn trên jig."));
                Notice(TesterNoticeKind.WireNg, TesterTexts.WireNg, tag);
                return;

            case BindFailReason.NoPending:
            case BindFailReason.Removed:
                ClearPending();
                Notice(TesterNoticeKind.NotTested, TesterTexts.NotTested, tag);
                return;

            case BindFailReason.Testing:
                ClearPending();
                Notice(TesterNoticeKind.Testing, TesterTexts.Testing, tag);
                return;

            case BindFailReason.BadSeq:
                // Máy đang giữ kết quả OK mà App lỡ mất: lấy lại bằng #RESULT? rồi báo quét lại (AC9).
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, Detail: "BAD_SEQ"));
                StartPending(PendingKind.ResultQuery, TesterCommand.ResultQuery());
                return;

            default:
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, Detail: fail.RawReason));
                Notice(TesterNoticeKind.MachineError, TesterTexts.MachineError(fail.RawReason), tag);
                return;
        }
    }

    private void HandleBindFailWhileBinding(BindFailMessage fail, Pending pending)
    {
        var held = _held!;
        var tag = pending.Tag ?? held.TagCode;
        switch (fail.Reason)
        {
            case BindFailReason.NoPending:
            case BindFailReason.Removed:
                // AC6: dây đã rút sát lúc BIND -> không lưu, về Ready.
                ClearPending();
                LogRejected(held, TesterRejectReasons.WireRemoved);
                RecordEvent(new TesterEvent(TesterEventType.VoidRemoved, tag, held.Seq, $"BIND_FAIL {fail.RawReason}"));
                _held = null;
                SetState(TesterState.Ready);
                Notice(TesterNoticeKind.WireRemoved, TesterTexts.WireRemoved, tag);
                return;

            case BindFailReason.Busy:
                // AC10: máy đã BIND rồi / hàng chờ đầy. Không gửi trùng; đợi PONG để đồng bộ.
                ClearPending();
                _awaitBusyPong = true;
                Notice(TesterNoticeKind.BindBusy, TesterTexts.BindBusy, tag);
                return;

            case BindFailReason.BadSeq:
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, held.Seq, "BAD_SEQ"));
                SetState(TesterState.WaitScan);
                StartPending(PendingKind.ResultQuery, TesterCommand.ResultQuery());
                return;

            default:
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, held.Seq, fail.RawReason));
                SetState(TesterState.WaitScan);
                Notice(TesterNoticeKind.MachineError, TesterTexts.MachineError(fail.RawReason), tag);
                return;
        }
    }

    private void HandleUnlocked(UnlockedMessage unlocked)
    {
        var held = _held;
        if (held is null || held.Seq != unlocked.Seq)
        {
            _log.Warn($"UNLOCKED SEQ={unlocked.Seq} không khớp kết quả đang giữ — bỏ qua.");
            return;
        }

        if (_pending?.Kind == PendingKind.Saved)
        {
            ClearPending();
        }

        _held = null;
        ReturnToReady();
        Notice(TesterNoticeKind.Saved, TesterTexts.Saved(held.TagCode ?? string.Empty), held.TagCode);
    }

    private void HandleVoid(VoidMessage voided)
    {
        var held = _held;
        if (held is null)
        {
            _log.Debug($"VOID {voided.RawReason} khi không giữ kết quả — bỏ qua.");
            return;
        }

        ClearPending();
        _awaitBusyPong = false;
        _held = null;

        switch (voided.Reason)
        {
            case VoidReason.Discard:
                if (held.SuppressKind is not null)
                {
                    // Hệ thống tự hủy (TĐ2 từ chối tem / chưa có kế hoạch / chưa xác nhận mẫu / mẫu đổi): KHÔNG phải Tổ trưởng hủy -> không
                    // ghi REJECTED "Tổ trưởng hủy" (dòng REJECTED đúng lý do, nếu có, đã ghi trước khi gửi #DISCARD), event ghi rõ "Tự hủy", không
                    // người duyệt. Thông báo đã phát 1 lần ở AutoDiscardHeld nên KHÔNG phát lại.
                    RecordEvent(new TesterEvent(TesterEventType.VoidDiscard, held.TagCode, held.Seq, $"Tự hủy: {held.SuppressText}"));
                    _discardApprover = null;
                    ReturnToReady();
                }
                else
                {
                    LogRejected(held, TesterRejectReasons.Discarded);
                    RecordEvent(new TesterEvent(TesterEventType.VoidDiscard, held.TagCode, held.Seq, "Tổ trưởng hủy kết quả.", _discardApprover));
                    _discardApprover = null;
                    ReturnToReady();
                    Notice(TesterNoticeKind.Discarded, TesterTexts.Discarded, held.TagCode);
                }

                break;

            case VoidReason.Removed:
                LogRejected(held, TesterRejectReasons.WireRemoved);
                RecordEvent(new TesterEvent(TesterEventType.VoidRemoved, held.TagCode, held.Seq, "Dây bị rút."));
                ReturnToReady();
                Notice(TesterNoticeKind.WireRemoved, TesterTexts.WireRemoved, held.TagCode);
                break;

            default:
                LogRejected(held, TesterRejectReasons.WireRemoved);
                RecordEvent(new TesterEvent(TesterEventType.VoidRemoved, held.TagCode, held.Seq, $"VOID {voided.RawReason}"));
                ReturnToReady();
                Notice(TesterNoticeKind.WireRemoved, TesterTexts.WireRemoved, held.TagCode);
                break;
        }
    }

    private void HandleError(ErrorMessage error)
    {
        _log.Warn($"ERR CODE={error.RawCode}");

        if (error.Code == ErrorCode.BadCmd && _goldenFetch is not null)
        {
            // US-34 AC7: firmware cũ không biết #GOLDEN? -> không có NETS/GOLDEN. Không phải lỗi của lệnh đang chờ (BIND...).
            _log.Warn("Máy trả BAD_CMD cho #GOLDEN? — firmware cũ, không hỗ trợ log chi tiết.");
            CancelGoldenFetch();
            NetsSupported = false;
            GoldenUnavailable = false;
            RaiseChanged();
            return;
        }

        var pending = _pending;
        if (pending is null)
        {
            RaiseChanged();
            return;
        }

        switch (pending.Kind)
        {
            case PendingKind.BindAtReady:
            case PendingKind.BindHeld:
                if (error.Code == ErrorCode.Busy)
                {
                    // Cùng ý nghĩa BIND_FAIL,REASON=BUSY.
                    HandleBindFail(new BindFailMessage(null, BindFailReason.Busy, "BUSY"));
                    return;
                }

                // Lệnh sai / quá dài...: không còn gì để chờ.
                var tag = pending.Tag;
                ClearPending();
                RecordEvent(new TesterEvent(TesterEventType.BindFail, tag, _held?.Seq, $"ERR {error.RawCode}"));
                if (_state == TesterState.Binding)
                {
                    SetState(TesterState.WaitScan);
                }

                Notice(TesterNoticeKind.MachineError, TesterTexts.MachineError(error.RawCode), tag);
                return;

            case PendingKind.Saved:
                if (error.Code is ErrorCode.NoPending or ErrorCode.BadSeq)
                {
                    // Máy không còn chờ SAVED (đã hủy/rút dây) mà bản ghi đã commit -> kết thúc, bản ghi vẫn hợp lệ.
                    ClearPending();
                    var held = _held;
                    _held = null;
                    ReturnToReady();
                    Notice(TesterNoticeKind.Saved, TesterTexts.Saved(held?.TagCode ?? string.Empty), held?.TagCode);
                }

                return;

            case PendingKind.Discard:
                if (error.Code is ErrorCode.NoPending or ErrorCode.BadSeq)
                {
                    ClearPending();
                    var goneHeld = _held;
                    if (goneHeld is not null)
                    {
                        LogRejected(goneHeld, TesterRejectReasons.ResultGone);
                    }

                    _held = null;
                    _discardApprover = null;
                    ReturnToReady();
                    if (goneHeld?.SuppressKind is null)
                    {
                        // Tự hủy đã được thông báo 1 lần ở AutoDiscardHeld — không báo thêm "Kết quả đã không còn trên máy".
                        Notice(TesterNoticeKind.Discarded, TesterTexts.DiscardGone);
                    }
                }

                return;

            case PendingKind.ResultQuery:
                if (error.Code is ErrorCode.NoPending or ErrorCode.BadSeq)
                {
                    // Máy không còn kết quả nào (vừa bị hủy/rút dây).
                    ClearPending();
                    if (_held is { } lostHeld)
                    {
                        LogRejected(lostHeld, TesterRejectReasons.ResultGone);
                    }

                    _held = null;
                    ReturnToReady();
                }

                return;
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // Lưu lên server (Saving) + SAVED
    // ---------------------------------------------------------------------------------------------------------

    private void StartSave(HeldResult held)
    {
        if (held.TagCode is null)
        {
            // Phòng vệ: không thể ở Saving mà chưa có tem (BIND_OK chỉ đến sau khi đã BIND với tem).
            held.SaveFailed = true;
            held.SaveError = "Chưa có mã tem để lưu.";
            RaiseChanged();
            return;
        }

        held.SaveInFlight = true;
        held.SaveFailed = false;
        var generation = _generation;
        var save = new TesterScanSave(
            held.TagCode, string.IsNullOrEmpty(held.BootId) ? BootId ?? string.Empty : held.BootId, held.Seq, held.GoldenCrc, Firmware ?? string.Empty, held.ReceivedAt,
            held.Nets, held.TestStartedAt);

        _ = RunSaveAsync(held, generation, save);
        RaiseChanged();
    }

    private async Task RunSaveAsync(HeldResult held, int generation, TesterScanSave save)
    {
        TesterSaveResult? result = null;
        Exception? error = null;
        try
        {
            result = await _api.SaveTesterScanAsync(save, CancellationToken.None);
        }
        catch (Exception ex)
        {
            error = ex;
        }

        _dispatcher.Post(() => OnSaveCompleted(held, generation, result, error));
    }

    private void OnSaveCompleted(HeldResult held, int generation, TesterSaveResult? result, Exception? error)
    {
        held.SaveInFlight = false;
        var failed = error is not null || result is null || !result.Accepted;
        if (generation != _generation)
        {
            // Công tắc đã tắt/bật lại trong lúc lưu: kết quả lưu (nếu thành công) vẫn hợp lệ trên server, không còn gì để làm ở máy.
            // Lưu hỏng thì kết quả này kết thúc không có Scan -> ghi REJECTED (US-34 AC2).
            if (failed)
            {
                LogRejected(held, TesterRejectReasons.SaveFailed(error?.Message ?? result?.RejectionReason ?? "Server từ chối lưu."));
            }

            return;
        }

        if (failed)
        {
            var message = error?.Message ?? result?.RejectionReason ?? "Server từ chối lưu.";
            held.SaveFailed = true;
            held.SaveError = message;
            _log.Warn($"Lưu Scan SEQ={held.Seq} tem '{held.TagCode}' thất bại: {message}");
            RecordEvent(new TesterEvent(TesterEventType.DbError, held.TagCode, held.Seq, message));
            if (ReferenceEquals(_held, held))
            {
                // AC13: KHÔNG gửi SAVED — máy vẫn khóa, dây còn trên jig. Nút "Thử lại" / Tổ trưởng "Hủy".
                Notice(TesterNoticeKind.SaveFailed, $"Lưu lên server thất bại: {message}", held.TagCode);
            }
            else
            {
                // Dây bị rút/máy reset trong lúc lưu rồi lưu lại hỏng: kết quả đã kết thúc mà không có Scan.
                LogRejected(held, TesterRejectReasons.SaveFailed(message));
            }

            return;
        }

        held.DbSaved = true;
        held.SaveFailed = false;
        ScanSaved?.Invoke(held.TagCode ?? string.Empty, result!.Payload);

        if (!ReferenceEquals(_held, held))
        {
            // Dây bị rút/máy reset trong lúc lưu: bản ghi đã commit vẫn hợp lệ (đã có BIND_OK), không còn SAVED để gửi.
            Notice(TesterNoticeKind.Saved, TesterTexts.Saved(held.TagCode ?? string.Empty), held.TagCode);
            return;
        }

        if (_state == TesterState.Disconnected)
        {
            // AC16/US-14 AC6: đã commit nhưng mất kết nối máy — chờ đồng bộ lại (ResumeSaving) hoặc máy tự mở khóa sau 5 giây.
            RaiseChanged();
            return;
        }

        // CHỈ sau khi server commit mới gửi SAVED.
        SendSaved(held);
    }

    private void SendSaved(HeldResult held)
    {
        StartPending(PendingKind.Saved, TesterCommand.Saved(held.Seq), held.TagCode);
    }

    /// <summary>Sau khi đồng bộ vào Saving (máy đang BINDING): gửi SAVED nếu đã commit, lưu nếu chưa; không làm gì nếu đang lưu dở.</summary>
    private void ResumeSaving(HeldResult held)
    {
        if (held.SaveInFlight)
        {
            return;
        }

        if (held.DbSaved)
        {
            SendSaved(held);
        }
        else
        {
            StartSave(held);
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // Xin mã + in tem QR (US-29)
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>
    /// Đưa trạng thái về đúng chỗ khi đã có kết quả đang giữ (đồng bộ lại sau reconnect/restart, RESULT lặp): đã có tem và in
    /// xong -> <c>WaitScan</c>; còn thiếu tem hoặc in lỗi -> <c>Printing</c> (xin mã lại nếu chưa có tem và không đang chạy).
    /// Không có <see cref="ITesterLabelGateway"/> -> luồng cũ (<c>WaitScan</c>).
    /// </summary>
    private void ResumeLabelState(HeldResult held)
    {
        if (!UseLabels || (held.Label is not null && !held.PrintFailed))
        {
            SetState(TesterState.WaitScan);
            return;
        }

        SetState(TesterState.Printing);
        if (held.Label is null && !held.LabelInFlight)
        {
            StartLabelFlow(held);
        }
    }

    /// <summary>"Thử lại" sau khi xin mã tem lỗi (AC11) — idempotent theo (BootId, Seq) nên an toàn gọi lại.</summary>
    public bool RetryLabel()
    {
        if (!CanRetryLabel)
        {
            return false;
        }

        StartLabelFlow(_held!);
        return true;
    }

    private void StartLabelFlow(HeldResult held)
    {
        if (!UseLabels || held.LabelInFlight)
        {
            return;
        }

        held.LabelInFlight = true;
        held.PrintFailed = false;
        held.LabelError = null;
        var generation = _generation;
        var issue = new TesterLabelIssue(
            string.IsNullOrEmpty(held.BootId) ? BootId ?? string.Empty : held.BootId,
            held.Seq,
            held.TestStartedAt,
            held.ReceivedAt);

        _ = RunLabelFlowAsync(held, generation, issue);
        RaiseChanged();
    }

    private async Task RunLabelFlowAsync(HeldResult held, int generation, TesterLabelIssue issue)
    {
        TesterLabel? label = null;
        Exception? issueError = null;
        Exception? printError = null;
        try
        {
            label = await _labels!.IssueAsync(issue, CancellationToken.None);
        }
        catch (Exception ex)
        {
            issueError = ex;
        }

        // Tem đã in từ trước (tem chờ dán dùng lại) thì KHÔNG in nữa (AC14).
        if (label is not null && label.PrintCount == 0)
        {
            try
            {
                await _labels!.PrintAsync(label, CancellationToken.None);
                label = await _labels.RegisterPrintedAsync(label.Id, CancellationToken.None);
            }
            catch (Exception ex)
            {
                printError = ex;
            }
        }

        _dispatcher.Post(() => OnLabelFlowCompleted(held, generation, label, issueError, printError));
    }

    private void OnLabelFlowCompleted(HeldResult held, int generation, TesterLabel? label, Exception? issueError, Exception? printError)
    {
        held.LabelInFlight = false;
        if (generation != _generation || !ReferenceEquals(_held, held))
        {
            // Công tắc tắt/bật lại, rút dây, máy reset trong lúc xin mã/in: tem (nếu đã cấp) vẫn Chờ dán trên server và sẽ được dùng lại (AC14).
            RaiseChanged();
            return;
        }

        if (label is null)
        {
            held.LabelError = issueError?.Message ?? "Không xin được mã tem.";
            _log.Warn($"Xin mã tem SEQ={held.Seq} thất bại: {held.LabelError}");
            Notice(TesterNoticeKind.LabelIssueFailed, $"Xin mã tem thất bại: {held.LabelError}");
            RaiseChanged();
            return;
        }

        held.Label = label;
        held.TagCode = null;
        if (printError is not null)
        {
            held.PrintFailed = true;
            _log.Warn($"In tem số {label.SequenceDisplay} thất bại: {printError.Message}");
            Notice(TesterNoticeKind.LabelPrintFailed, $"In tem lỗi: {printError.Message}", label.TagCode);
            RaiseChanged();
            return;
        }

        if (label.IsReused && label.PrintCount > 0)
        {
            Notice(TesterNoticeKind.LabelReused, TesterTexts.ReuseLabel(label.SequenceDisplay), label.TagCode);
        }

        // Mất kết nối trong lúc in: giữ nguyên Disconnected, đồng bộ lại sẽ đưa về WaitScan (ResumeLabelState).
        if (_state == TesterState.Printing)
        {
            SetState(TesterState.WaitScan);
        }
        else
        {
            RaiseChanged();
        }
    }

    /// <summary>
    /// "In lại" tem hiện tại (AC11/AC13) — luôn in ĐÚNG mã cũ. Tem in lần đầu lỗi (PrintCount = 0) hoặc lần in lại trước đã tính
    /// lượt mà in lỗi: in lại không tính thêm lượt. Ngược lại tính 1 lượt in lại trên server TRƯỚC khi in; mọi lần in lại
    /// (<see cref="ReprintNeedsApproval"/>) phải truyền token Tổ trưởng đã đăng nhập (permission <c>TesterLabel.Reprint</c>).
    /// </summary>
    public async Task<TesterReprintOutcome> ReprintAsync(string? approverAccessToken = null)
    {
        if (!CanReprint)
        {
            return new TesterReprintOutcome(TesterReprintOutcomeKind.NotAllowed, TesterTexts.ScanBusy);
        }

        var held = _held!;
        var label = held.Label!;
        if (ReprintNeedsApproval && string.IsNullOrEmpty(approverAccessToken))
        {
            return new TesterReprintOutcome(TesterReprintOutcomeKind.NeedsApproval);
        }

        var generation = _generation;
        held.LabelInFlight = true;
        var wasPrintFailedState = _state == TesterState.Printing;
        RaiseChanged();

        try
        {
            if (label.PrintCount == 0)
            {
                await _labels!.PrintAsync(label, CancellationToken.None);
                label = await _labels.RegisterPrintedAsync(label.Id, CancellationToken.None);
            }
            else
            {
                if (!held.ReprintCounted)
                {
                    label = await _labels!.CountReprintAsync(label.Id, approverAccessToken!, CancellationToken.None);
                    held.Label = label;
                    held.ReprintCounted = true;
                }

                await _labels!.PrintAsync(label, CancellationToken.None);
                held.ReprintCounted = false;
            }
        }
        catch (Exception ex)
        {
            held.LabelInFlight = false;
            if (generation == _generation && ReferenceEquals(_held, held))
            {
                held.PrintFailed = true;
                Notice(TesterNoticeKind.LabelPrintFailed, $"In tem lỗi: {ex.Message}", label.TagCode);
            }

            RaiseChanged();
            return new TesterReprintOutcome(TesterReprintOutcomeKind.Failed, ex.Message);
        }

        held.LabelInFlight = false;
        if (generation != _generation || !ReferenceEquals(_held, held))
        {
            RaiseChanged();
            return new TesterReprintOutcome(TesterReprintOutcomeKind.Done);
        }

        held.Label = label;
        held.PrintFailed = false;
        if (wasPrintFailedState && _state == TesterState.Printing)
        {
            SetState(TesterState.WaitScan);
        }
        else
        {
            RaiseChanged();
        }

        return new TesterReprintOutcome(TesterReprintOutcomeKind.Done);
    }

    // ---------------------------------------------------------------------------------------------------------
    // Lệnh chờ phản hồi + timeout
    // ---------------------------------------------------------------------------------------------------------

    private enum PendingKind
    {
        BindAtReady,
        BindHeld,
        Saved,
        Discard,
        ResultQuery,
    }

    private sealed class Pending
    {
        public PendingKind Kind { get; init; }

        public TesterCommand Command { get; init; }

        public string? Tag { get; init; }

        public int Attempts { get; set; } = 1;

        public IDisposable? Timer { get; set; }
    }

    private void StartPending(PendingKind kind, TesterCommand command, string? tag = null)
    {
        ClearPending();
        var pending = new Pending { Kind = kind, Command = command, Tag = tag };
        _pending = pending;
        _link.Send(command);
        ArmTimer(pending);
        RaiseChanged();
    }

    private void ArmTimer(Pending pending)
    {
        pending.Timer?.Dispose();
        pending.Timer = _scheduler.Schedule(TimeSpan.FromMilliseconds(_options.CommandTimeoutMs), () => OnPendingTimeout(pending));
    }

    private void ClearPending()
    {
        _pending?.Timer?.Dispose();
        _pending = null;
    }

    private void OnPendingTimeout(Pending pending)
    {
        if (!ReferenceEquals(_pending, pending))
        {
            return;
        }

        if (_state is TesterState.Stopped or TesterState.Disconnected)
        {
            ClearPending();
            return;
        }

        if (pending.Attempts < MaxAttempts)
        {
            pending.Attempts++;
            _log.Warn($"Lệnh {pending.Command.ToLine()} không phản hồi — gửi lại lần {pending.Attempts}/{MaxAttempts}.");
            _link.Send(pending.Command);
            ArmTimer(pending);
            return;
        }

        _log.Warn($"Lệnh {pending.Command.ToLine()} không phản hồi sau {MaxAttempts} lần gửi.");
        ClearPending();

        switch (pending.Kind)
        {
            case PendingKind.BindAtReady:
                RecordEvent(new TesterEvent(TesterEventType.BindFail, pending.Tag, Detail: "Không phản hồi (timeout)."));
                Notice(TesterNoticeKind.NoResponse, TesterTexts.NoResponse, pending.Tag);
                break;

            case PendingKind.BindHeld:
                RecordEvent(new TesterEvent(TesterEventType.BindFail, pending.Tag, _held?.Seq, "Không phản hồi (timeout)."));
                if (_state == TesterState.Binding)
                {
                    SetState(TesterState.WaitScan);
                }

                Notice(TesterNoticeKind.NoResponse, TesterTexts.NoResponse, pending.Tag);
                break;

            case PendingKind.Saved:
                if (_held is { } held && _state == TesterState.Saving)
                {
                    held.SavedUnacked = true;
                    Notice(TesterNoticeKind.SaveFailed, TesterTexts.NotUnlockedNotice, held.TagCode);
                }

                break;

            case PendingKind.Discard:
                if (_state == TesterState.Discarding)
                {
                    SetState(_stateBeforeDiscard);
                }

                _discardApprover = null;
                Notice(TesterNoticeKind.NoResponse, TesterTexts.NoResponse);
                break;

            case PendingKind.ResultQuery:
                Notice(TesterNoticeKind.NoResponse, TesterTexts.NoResponse);
                break;
        }

        RaiseChanged();
    }

    // ---------------------------------------------------------------------------------------------------------
    // Tiện ích
    // ---------------------------------------------------------------------------------------------------------

    private sealed class HeldResult
    {
        public HeldResult(int seq, string goldenCrc, string bootId, DateTime receivedAt)
        {
            Seq = seq;
            GoldenCrc = goldenCrc;
            BootId = bootId;
            ReceivedAt = receivedAt;
        }

        public int Seq { get; }

        public string GoldenCrc { get; }

        public string BootId { get; }

        public DateTime ReceivedAt { get; }

        public string? TagCode { get; set; }

        /// <summary>US-34: <c>NETS</c> đo được của kết quả OK này (null = firmware cũ).</summary>
        public string? Nets { get; init; }

        /// <summary>US-34: đã ghi (hoặc đã giao cho server ghi) dòng log của kết quả này — đảm bảo đúng 1 dòng/kết quả.</summary>
        public bool LogWritten { get; set; }

        /// <summary>US-34 AC5: không ghi log (trạm chưa có kế hoạch Running).</summary>
        public bool SuppressLog { get; set; }

        public TesterNoticeKind? SuppressKind { get; set; }

        public string? SuppressText { get; set; }

        public bool BindAcked { get; set; }

        public bool SaveInFlight { get; set; }

        public bool DbSaved { get; set; }

        public bool SaveFailed { get; set; }

        public bool SavedUnacked { get; set; }

        public string? SaveError { get; set; }

        /// <summary>US-29 AC5: thời điểm thấy máy TESTING qua PONG; null = không bắt được.</summary>
        public DateTime? TestStartedAt { get; init; }

        /// <summary>US-29: tem QR đã cấp cho kết quả này; null = chưa xin được.</summary>
        public TesterLabel? Label { get; set; }

        /// <summary>Đang xin mã / in / in lại.</summary>
        public bool LabelInFlight { get; set; }

        public string? LabelError { get; set; }

        /// <summary>Có tem nhưng lệnh in lỗi — chờ "In lại" (không tính lượt in lại nếu là lần in đầu).</summary>
        public bool PrintFailed { get; set; }

        /// <summary>Đã tính 1 lượt in lại trên server cho lần in lại hiện tại nhưng in lỗi -> lần "In lại" kế tiếp không tính nữa.</summary>
        public bool ReprintCounted { get; set; }
    }

    private static bool IsEmptyGoldenCrc(string goldenCrc)
        => string.Equals(goldenCrc, "0000", StringComparison.Ordinal);

    /// <summary>
    /// Về <c>Ready</c> sau khi kết quả kết thúc (VOID/UNLOCKED/ERR...). Nếu đang <c>Disconnected</c> (chưa đồng bộ xong) thì GIỮ
    /// NGUYÊN — không được mở khóa quét trước khi PONG đầu tiên xác nhận máy (US-14 AC3/AC5).
    /// </summary>
    private void ReturnToReady()
    {
        if (_state == TesterState.Disconnected)
        {
            RaiseChanged();
            return;
        }

        SetState(TesterState.Ready);
    }

    private void SetState(TesterState state)
    {
        _state = state;
        RaiseChanged();
    }

    private void RaiseChanged()
    {
        try
        {
            Changed?.Invoke();
        }
        catch (Exception ex)
        {
            _log.Error("Lỗi trong handler Changed của TesterStationController.", ex);
        }
    }

    private void Notice(TesterNoticeKind kind, string message, string? tagCode = null)
    {
        _log.Info($"NOTICE {kind}: {message}");
        try
        {
            NoticeRaised?.Invoke(new TesterNotice(kind, message, tagCode));
        }
        catch (Exception ex)
        {
            _log.Error("Lỗi trong handler NoticeRaised của TesterStationController.", ex);
        }
    }

    /// <summary>Ghi event log lên server (fire-and-forget). Lỗi (mất server...) chỉ ghi file, KHÔNG chặn thao tác (US-14 AC12).</summary>
    private void RecordEvent(TesterEvent testerEvent)
    {
        _log.Info($"EVENT {testerEvent.Type} tag={testerEvent.TagCode} seq={testerEvent.Seq} detail={testerEvent.Detail} by={testerEvent.ApprovedBy}");
        _ = RecordEventSafeAsync(testerEvent);
    }

    private async Task RecordEventSafeAsync(TesterEvent testerEvent)
    {
        try
        {
            await _api.RecordEventAsync(testerEvent, CancellationToken.None);
        }
        catch (Exception ex)
        {
            _log.Warn($"Không ghi được event log {testerEvent.Type} lên server: {ex.Message} — chỉ ghi file.");
        }
    }
}
