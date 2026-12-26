using System.Globalization;

namespace ProductionMES.Station.Tester.Station;

/// <summary>Bước xác nhận sợi đầu tiên (US-46) — khớp TÊN với <c>FirstArticlePhase</c> phía backend.</summary>
public enum FirstArticlePhase
{
    NotRequired,

    /// <summary>Sợi OK kế tiếp là hàng mẫu.</summary>
    Required,

    /// <summary>Đã in tem, chờ QC kiểm tra — trạm khóa.</summary>
    WaitingQc,

    /// <summary>QC kiểm tra NG — thông điện lại.</summary>
    QcNg,

    /// <summary>QC đã xác nhận OK, chờ quét đúng tem — trạm vẫn khóa.</summary>
    QcOk,
}

/// <summary>Trạng thái hàng mẫu đọc từ server. <see cref="IsOwnStation"/> = false: sợi mẫu đang ở trạm Thông điện 1 khác của cùng kế hoạch.</summary>
public sealed record FirstArticleState(
    FirstArticlePhase Phase, bool IsOwnStation = false, string? StationName = null, TesterLabel? Label = null,
    string? ConfirmedBy = null, DateTime? ConfirmedAt = null)
{
    public static readonly FirstArticleState None = new(FirstArticlePhase.NotRequired);
}

public sealed record FirstArticleOutcome(bool Success, string Message = "");

/// <summary>
/// Hàng mẫu — sợi đầu tiên của kế hoạch phải được QC xác nhận rồi mới chạy tiếp (US-46). Dùng chung cho máy BẬT (qua
/// <see cref="TesterStationController"/>) và Bypass. Server là nguồn sự thật; lớp này giữ bản sao để khóa trạm và điều khiển nút.
/// </summary>
/// <remarks>Không thread-safe: mọi lời gọi phải trên luồng xử lý duy nhất (Dispatcher WPF), giống <see cref="TesterStationController"/>.</remarks>
public sealed class FirstArticleGate
{
    private readonly ITesterServerApi _api;
    private readonly ITesterLabelGateway _labels;
    private readonly ITesterLog _log;

    private FirstArticleState _state = FirstArticleState.None;
    private bool _reprintCounted;

    /// <summary>Tăng mỗi khi trạng thái đổi — kết quả đọc server bắt đầu trước lần đổi đó bị bỏ (đã cũ).</summary>
    private int _version;

    public FirstArticleGate(ITesterServerApi api, ITesterLabelGateway labels, ITesterLog log)
    {
        _api = api;
        _labels = labels;
        _log = log;
    }

    public event Action? Changed;

    public FirstArticleState State => _state;

    public FirstArticlePhase Phase => _state.Phase;

    /// <summary>Đang gọi server / in.</summary>
    public bool IsBusy { get; private set; }

    /// <summary>Trạm bị khóa: không nhận kết quả máy, không cấp tem, chỉ nhận quét tem hàng mẫu.</summary>
    public bool IsBlocking => Phase is FirstArticlePhase.WaitingQc or FirstArticlePhase.QcOk;

    private bool IsOwnBlocking => IsBlocking && _state is { IsOwnStation: true, Label: not null };

    public bool CanDecide => Phase == FirstArticlePhase.WaitingQc && IsOwnBlocking && !IsBusy;

    public bool CanReprint => IsOwnBlocking && !IsBusy;

    /// <summary>Không cần duyệt khi lần in đầu lỗi (PrintCount = 0) hoặc lần in lại trước đã tính lượt mà in lỗi.</summary>
    public bool ReprintNeedsApproval => _state.Label is { PrintCount: >= 1 } && !_reprintCounted;

    public string Title => Phase switch
    {
        FirstArticlePhase.Required => "SỢI ĐẦU TIÊN CỦA KẾ HOẠCH — HÀNG MẪU",
        FirstArticlePhase.WaitingQc => $"CHỜ QC KIỂM TRA SỢI ĐẦU TIÊN — TEM SỐ {Sequence}",
        FirstArticlePhase.QcNg => "SỢI ĐẦU TIÊN NG — THÔNG ĐIỆN LẠI",
        FirstArticlePhase.QcOk => $"QC ĐÃ XÁC NHẬN OK — {_state.ConfirmedBy} · {_state.ConfirmedAt:HH:mm}",
        _ => string.Empty,
    };

    public string Hint => Phase switch
    {
        FirstArticlePhase.WaitingQc or FirstArticlePhase.QcOk when !_state.IsOwnStation => $"Sợi mẫu đang ở {_state.StationName}. Trạm này chạy được sau khi mẫu đã lưu.",
        FirstArticlePhase.Required => "Thông điện OK xong phải có QC xác nhận mới được chạy tiếp. Không tính vào số lượng.",
        FirstArticlePhase.WaitingQc => "Lấy sợi ra kiểm tra. CHƯA dán, CHƯA quét tem cho tới khi QC xác nhận OK.",
        FirstArticlePhase.QcNg => "Sửa sợi vừa kiểm hoặc lấy sợi khác, thông điện lại. Vẫn phải có QC xác nhận OK mới được chạy tiếp.",
        FirstArticlePhase.QcOk => $"Dán tem {Sequence} lên đúng sợi QC vừa kiểm tra rồi quét để lưu hàng mẫu.",
        _ => string.Empty,
    };

    /// <summary>Nhắc ở panel dưới khi phải thông điện lại: tem cũ không còn dùng được.</summary>
    public string OldLabelHint => Phase == FirstArticlePhase.QcNg && _state.Label is not null
        ? $"Bỏ tem {Sequence} cũ — thông điện OK sẽ in tem {Sequence} mới"
        : string.Empty;

    /// <summary>Chữ trạng thái lớn khi trạm đang khóa.</summary>
    public string StatusText => Phase switch
    {
        FirstArticlePhase.WaitingQc or FirstArticlePhase.QcOk when !_state.IsOwnStation => "TẠM KHÓA — CHỜ LƯU HÀNG MẪU",
        FirstArticlePhase.WaitingQc or FirstArticlePhase.QcOk when _state.Label is { PrintCount: 0 } => $"TEM SỐ {Sequence} CHƯA IN ĐƯỢC — BẤM IN LẠI",
        FirstArticlePhase.WaitingQc => TesterTexts.FirstArticleWaiting,
        FirstArticlePhase.QcOk => TesterTexts.StickAndScan(Sequence),
        _ => string.Empty,
    };

    private string Sequence => _state.Label?.SequenceDisplay ?? "----";

    /// <summary>Đọc lại từ server. Lỗi mạng: giữ nguyên trạng thái (server vẫn tự chặn) — nơi gọi đọc lại định kỳ.</summary>
    public async Task RefreshAsync()
    {
        if (IsBusy)
        {
            return;
        }

        var version = _version;
        FirstArticleState state;
        try
        {
            state = await _api.GetFirstArticleAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            _log.Warn($"Không đọc được trạng thái hàng mẫu từ server: {ex.Message}");
            return;
        }

        if (version == _version && state != _state)
        {
            Apply(state);
        }
    }

    /// <summary>Server vừa cấp tem hàng mẫu cho trạm này: khóa ngay, không đợi lần đọc kế tiếp.</summary>
    public void Adopt(TesterLabel label)
        => Apply(new FirstArticleState(FirstArticlePhase.WaitingQc, IsOwnStation: true, Label: label));

    /// <summary>QC xác nhận OK — <paramref name="qcAccessToken"/> là token của chính lần đăng nhập này.</summary>
    public Task<FirstArticleOutcome> ConfirmOkAsync(string qcAccessToken)
        => CanDecide
            ? RunAsync(() => _api.ConfirmFirstArticleAsync(qcAccessToken, _state.Label!.TagCode, CancellationToken.None))
            : NotAllowed();

    /// <summary>NG — làm lại: không đăng nhập, không lý do.</summary>
    public Task<FirstArticleOutcome> MarkNgAsync()
        => CanDecide
            ? RunAsync(() => _api.MarkFirstArticleNgAsync(_state.Label!.TagCode, CancellationToken.None))
            : NotAllowed();

    /// <summary>Mã quét khi trạm đang khóa: chỉ nhận đúng tem hàng mẫu, sau khi QC đã xác nhận.</summary>
    public async Task<FirstArticleOutcome> ScanAsync(string tagCode)
    {
        if (IsBusy)
        {
            return new FirstArticleOutcome(false, TesterTexts.ScanBusy);
        }

        if (!IsOwnBlocking || Phase != FirstArticlePhase.QcOk)
        {
            return new FirstArticleOutcome(false, "CHƯA ĐƯỢC QUÉT — chờ QC xác nhận sợi đầu tiên.");
        }

        var label = _state.Label!;
        tagCode = tagCode.Trim();
        if (!string.Equals(tagCode, label.TagCode, StringComparison.Ordinal))
        {
            _ = RecordMismatchAsync(tagCode, label);
            return new FirstArticleOutcome(false, TesterTexts.WrongLabel(label.SequenceDisplay));
        }

        var outcome = await RunAsync(() => _api.SaveFirstArticleAsync(label.TagCode, CancellationToken.None));
        return outcome.Success ? new FirstArticleOutcome(true, SavedText(label.SequenceDisplay)) : outcome;
    }

    /// <summary>In lại ĐÚNG mã hiện tại, trước hoặc sau khi QC xác nhận. Cũng dùng để in lần đầu ở Bypass.</summary>
    public async Task<TesterReprintOutcome> ReprintAsync(string? approverAccessToken = null)
    {
        if (!CanReprint)
        {
            return new TesterReprintOutcome(TesterReprintOutcomeKind.NotAllowed, TesterTexts.ScanBusy);
        }

        var label = _state.Label!;
        if (ReprintNeedsApproval && string.IsNullOrEmpty(approverAccessToken))
        {
            return new TesterReprintOutcome(TesterReprintOutcomeKind.NeedsApproval);
        }

        SetBusy(true);
        try
        {
            if (label.PrintCount == 0)
            {
                await _labels.PrintAsync(label, CancellationToken.None);
                SetLabel(await _labels.RegisterPrintedAsync(label.Id, CancellationToken.None));
            }
            else
            {
                if (!_reprintCounted)
                {
                    label = await _labels.CountReprintAsync(label.Id, approverAccessToken!, CancellationToken.None);
                    SetLabel(label);
                    _reprintCounted = true;
                }

                await _labels.PrintAsync(label, CancellationToken.None);
                _reprintCounted = false;
            }

            return new TesterReprintOutcome(TesterReprintOutcomeKind.Done);
        }
        catch (Exception ex)
        {
            _log.Warn($"In tem hàng mẫu số {label.SequenceDisplay} thất bại: {ex.Message}");
            return new TesterReprintOutcome(TesterReprintOutcomeKind.Failed, $"In tem lỗi: {ex.Message}");
        }
        finally
        {
            SetBusy(false);
        }
    }

    internal static string SavedText(string sequenceDisplay)
    {
        var saved = $"ĐÃ LƯU HÀNG MẪU {sequenceDisplay} — không tính vào số lượng.";
        return int.TryParse(sequenceDisplay, NumberStyles.None, CultureInfo.InvariantCulture, out var sequence)
            ? $"{saved} Sợi tiếp theo là {sequence + 1:D4}."
            : saved;
    }

    private static Task<FirstArticleOutcome> NotAllowed()
        => Task.FromResult(new FirstArticleOutcome(false, "Lúc này không thao tác được trên hàng mẫu (trạng thái đã thay đổi)."));

    private async Task<FirstArticleOutcome> RunAsync(Func<Task<FirstArticleState>> action)
    {
        SetBusy(true);
        try
        {
            Apply(await action());
            return new FirstArticleOutcome(true);
        }
        catch (Exception ex)
        {
            _log.Warn($"Thao tác hàng mẫu thất bại: {ex.Message}");
            return new FirstArticleOutcome(false, ex.Message);
        }
        finally
        {
            SetBusy(false);
        }
    }

    private async Task RecordMismatchAsync(string tagCode, TesterLabel label)
    {
        try
        {
            await _api.RecordEventAsync(
                new TesterEvent(TesterEventType.LabelMismatch, tagCode, Detail: $"Quét '{tagCode}' thay vì tem hàng mẫu số {label.SequenceDisplay}."),
                CancellationToken.None);
        }
        catch (Exception ex)
        {
            _log.Warn($"Không ghi được event quét sai tem hàng mẫu: {ex.Message}");
        }
    }

    private void SetLabel(TesterLabel label) => Apply(_state with { Label = label });

    private void SetBusy(bool busy)
    {
        IsBusy = busy;
        Changed?.Invoke();
    }

    private void Apply(FirstArticleState state)
    {
        if (!string.Equals(state.Label?.TagCode, _state.Label?.TagCode, StringComparison.Ordinal))
        {
            _reprintCounted = false;
        }

        _version++;
        _state = state;
        _log.Info($"Hàng mẫu: {state.Phase} tem={state.Label?.SequenceDisplay} trạm={state.StationName}");
        Changed?.Invoke();
    }
}
