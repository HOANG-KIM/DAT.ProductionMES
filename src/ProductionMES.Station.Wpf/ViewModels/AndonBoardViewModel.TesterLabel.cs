using System.Collections.ObjectModel;
using System.IO;
using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.Tester;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// Phần "tem QR trạm thông điện" (US-29) của <see cref="AndonBoardViewModel"/>: nút Thử lại xin mã / In lại / Hủy tem khi máy
/// BẬT; In tem bằng tay có Tổ trưởng duyệt từng tem + đối chiếu mã quét khi công tắc TẮT (Bypass). Quy trình xin mã/in khi máy
/// BẬT nằm ở <see cref="TesterStationController"/> (test được); phần này chỉ điều phối UI + các thao tác cần Tổ trưởng.
/// </summary>
public partial class AndonBoardViewModel
{
    /// <summary>Literal khớp <c>PermissionPolicies.TesterLabelReprint</c> phía server (Station.Wpf KHÔNG reference backend).</summary>
    internal const string TesterLabelReprintPermission = "TesterLabel.Reprint";

    internal const string TesterLabelCancelPermission = "TesterLabel.Cancel";

    internal const string TesterLabelManualPrintPermission = "TesterLabel.ManualPrint";

    private static readonly string[] TesterLabelCancelReasons =
    {
        "Tem hỏng / in sai",
        "Đổi kế hoạch / Lot",
        "Dây không còn dùng",
    };

    private ITesterLabelApiClient _testerLabelApiClient = null!;
    private ITesterLabelGateway _testerLabelGateway = null!;
    private string? _labelCancelAccessToken;
    private bool _pendingLabelRefreshing;

    /// <summary>true khi lần "In lại" tem (Bypass) hiện tại đã tính lượt trên server nhưng in lỗi -> lần kế tiếp không tính nữa.</summary>
    private bool _bypassReprintCounted;

    /// <summary>Tem Chờ dán hiện có trên server (theo trạm) — nguồn cho nút Hủy tem (AC16) và luồng Bypass (AC17/AC18).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPendingLabel))]
    [NotifyPropertyChangedFor(nameof(PendingLabelText))]
    [NotifyPropertyChangedFor(nameof(PendingLabelReadyHint))]
    [NotifyPropertyChangedFor(nameof(CanManualPrintLabel))]
    [NotifyPropertyChangedFor(nameof(CanCancelPendingLabel))]
    [NotifyPropertyChangedFor(nameof(CanReprintBypassLabel))]
    [NotifyCanExecuteChangedFor(nameof(ManualPrintLabelCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelPendingLabelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReprintBypassLabelCommand))]
    private TesterLabelDto? pendingLabel;

    public bool HasPendingLabel => PendingLabel is not null;

    /// <summary>US-46: đang khóa chờ QC / chưa in được tem thì chữ vàng, không dùng màu xanh "làm tiếp".</summary>
    public System.Windows.Media.Brush PendingLabelBrush
        => FreezeBrush(IsFirstArticleBlocking && _firstArticle.Phase != FirstArticlePhase.QcOk ? "#FFC107" : "#4CAF50");

    public string PendingLabelText => IsFirstArticleBlocking ? _firstArticle.StatusText
        : PendingLabel is null ? string.Empty
        : TesterTexts.StickAndScan(PendingLabel.SequenceDisplay);

    /// <summary>AC14/AC16: máy BẬT, đang Ready mà còn tem Chờ dán -> nhắc sẽ dùng lại tem này cho dây OK kế tiếp.</summary>
    public string PendingLabelReadyHint => IsTesterActive && _tester.State == TesterState.Ready && PendingLabel is not null
        ? $"Còn tem chờ dán số {PendingLabel.SequenceDisplay} — thông điện dây kế tiếp để dùng tem này"
        : string.Empty;

    public bool IsTesterBypass => TesterModeKind == TesterModeKind.Bypass;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(RetryTesterLabelCommand))]
    private bool canRetryTesterLabel;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReprintTesterLabelCommand))]
    private bool canReprintTesterLabel;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(CanManualPrintLabel))]
    [NotifyPropertyChangedFor(nameof(CanCancelPendingLabel))]
    [NotifyPropertyChangedFor(nameof(CanReprintBypassLabel))]
    [NotifyCanExecuteChangedFor(nameof(ManualPrintLabelCommand))]
    [NotifyCanExecuteChangedFor(nameof(CancelPendingLabelCommand))]
    [NotifyCanExecuteChangedFor(nameof(ReprintBypassLabelCommand))]
    private bool isLabelBusy;

    /// <summary>AC17: Bypass + chưa có tem chờ dán -> nút "IN TEM" (Tổ trưởng duyệt từng tem).</summary>
    public bool CanManualPrintLabel => IsTesterBypass && !IsTesterSecondRound && PendingLabel is null && !IsLabelBusy && !_firstArticle.IsBlocking;

    /// <summary>AC16: hủy tem Chờ dán khi KHÔNG đang giữ kết quả OK của máy (Ready) hoặc ở Bypass.</summary>
    public bool CanCancelPendingLabel => PendingLabel is not null && !IsLabelBusy
        && (IsTesterBypass || (IsTesterActive && _tester.State is TesterState.Ready));

    /// <summary>AC13/AC18: "In lại" tem chờ dán ở Bypass.</summary>
    public bool CanReprintBypassLabel => IsTesterBypass && PendingLabel is not null && !IsLabelBusy;

    // ---------------------------------------------------------------------------------------------------------
    // Overlay lý do hủy tem (AC16)
    // ---------------------------------------------------------------------------------------------------------

    [ObservableProperty]
    private bool isLabelCancelOverlayVisible;

    [ObservableProperty]
    private string labelCancelReasonText = string.Empty;

    public ObservableCollection<string> LabelCancelReasonSuggestions { get; } = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLabelCancelOverlayError))]
    private string labelCancelOverlayError = string.Empty;

    public bool HasLabelCancelOverlayError => !string.IsNullOrEmpty(LabelCancelOverlayError);

    [ObservableProperty]
    private string labelCancelOverlayHint = string.Empty;

    // ---------------------------------------------------------------------------------------------------------
    // Đồng bộ trạng thái
    // ---------------------------------------------------------------------------------------------------------

    private void SyncTesterLabelState()
    {
        var active = IsTesterActive;
        CanRetryTesterLabel = active && _tester.CanRetryLabel;
        CanReprintTesterLabel = active && _tester.CanReprint;
        OnPropertyChanged(nameof(IsTesterBypass));
        OnPropertyChanged(nameof(PendingLabelText));
        OnPropertyChanged(nameof(PendingLabelBrush));
        OnPropertyChanged(nameof(PendingLabelReadyHint));
        OnPropertyChanged(nameof(CanManualPrintLabel));
        OnPropertyChanged(nameof(CanCancelPendingLabel));
        OnPropertyChanged(nameof(CanReprintBypassLabel));

        // Các Can* trên phụ thuộc trạng thái máy/chế độ (không phải [ObservableProperty]) -> phải báo lại CanExecute cho nút,
        // nếu không nút hiện ra (Visibility cập nhật) nhưng vẫn mờ theo CanExecute cũ (vd HỦY TEM khi máy vừa về Ready).
        ManualPrintLabelCommand.NotifyCanExecuteChanged();
        CancelPendingLabelCommand.NotifyCanExecuteChanged();
        ReprintBypassLabelCommand.NotifyCanExecuteChanged();
    }

    /// <summary>
    /// Đọc tem Chờ dán hiện tại của trạm từ server (AC15). Chỉ có ý nghĩa khi trạm có máy; lỗi mạng giữ nguyên giá trị cũ
    /// (không chặn thao tác — server vẫn kiểm tra khi cần).
    /// </summary>
    public async Task RefreshPendingLabelAsync()
    {
        if (_pendingLabelRefreshing)
        {
            return;
        }

        if (!HasTesterMachine)
        {
            PendingLabel = null;
            return;
        }

        _pendingLabelRefreshing = true;
        try
        {
            var previousId = PendingLabel?.Id;
            var label = await _testerLabelApiClient.GetPendingAsync();
            if (label?.Id != previousId)
            {
                _bypassReprintCounted = false;
            }

            PendingLabel = label;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            // Giữ nguyên PendingLabel hiện có.
        }
        finally
        {
            _pendingLabelRefreshing = false;
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // Máy BẬT: Thử lại xin mã / In lại (AC11/AC13)
    // ---------------------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanRetryTesterLabel))]
    private void RetryTesterLabel()
    {
        ClearTesterNotice();
        _tester.RetryLabel();
    }

    /// <summary>
    /// "In lại": mọi lần in lại yêu cầu Tổ trưởng đăng nhập (<c>TesterLabel.Reprint</c>, đổi 06/11/2026); riêng in lại sau
    /// lỗi in lần đầu thì Operator tự bấm. Luôn in đúng mã cũ.
    /// </summary>
    [RelayCommand(CanExecute = nameof(CanReprintTesterLabel))]
    private async Task ReprintTesterLabelAsync()
    {
        ClearTesterNotice();
        var outcome = await _tester.ReprintAsync();
        if (outcome.Kind == TesterReprintOutcomeKind.NeedsApproval)
        {
            var token = RequestSupervisorApproval(TesterLabelReprintPermission, out _);
            if (token is null)
            {
                return;
            }

            outcome = await _tester.ReprintAsync(token);
        }

        switch (outcome.Kind)
        {
            case TesterReprintOutcomeKind.Failed:
            case TesterReprintOutcomeKind.NotAllowed:
                ShowTesterNotice(TesterNoticeSeverity.Error, string.IsNullOrEmpty(outcome.Message) ? "Không in lại được lúc này." : outcome.Message);
                break;

            case TesterReprintOutcomeKind.Done:
                ShowTesterNotice(TesterNoticeSeverity.Info, "Đã in lại tem.");
                break;
        }
    }

    // ---------------------------------------------------------------------------------------------------------
    // Hủy tem chờ dán (AC16)
    // ---------------------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanCancelPendingLabel))]
    private void CancelPendingLabel()
    {
        if (PendingLabel is null)
        {
            return;
        }

        _labelCancelAccessToken = RequestSupervisorApproval(TesterLabelCancelPermission, out _);
        if (_labelCancelAccessToken is null)
        {
            return;
        }

        LabelCancelOverlayHint = $"Hủy tem số {PendingLabel.SequenceDisplay}: số thứ tự này sẽ bị bỏ trống.";
        LabelCancelReasonSuggestions.Clear();
        foreach (var reason in TesterLabelCancelReasons)
        {
            LabelCancelReasonSuggestions.Add(reason);
        }

        LabelCancelReasonText = string.Empty;
        LabelCancelOverlayError = string.Empty;
        IsLabelCancelOverlayVisible = true;
    }

    [RelayCommand]
    private async Task ConfirmLabelCancelAsync()
    {
        var reason = LabelCancelReasonText.Trim();
        if (reason.Length == 0)
        {
            LabelCancelOverlayError = "Phải chọn hoặc nhập lý do hủy tem.";
            return;
        }

        if (PendingLabel is null || string.IsNullOrEmpty(_labelCancelAccessToken))
        {
            LabelCancelOverlayError = "Thiếu thông tin tem hoặc đăng nhập Tổ trưởng — vui lòng thao tác lại.";
            return;
        }

        IsLabelBusy = true;
        try
        {
            await _testerLabelApiClient.CancelAsync(PendingLabel.Id, reason, _labelCancelAccessToken);
            CloseLabelCancelOverlay();
            PendingLabel = null;
            ShowTesterNotice(TesterNoticeSeverity.Info, "Đã hủy tem chờ dán.");
        }
        catch (ApiException ex)
        {
            LabelCancelOverlayError = ex.Message;
        }
        catch (HttpRequestException ex)
        {
            LabelCancelOverlayError = NetworkErrorMessage.ForConnectionFailure(ex);
        }
        catch (TaskCanceledException)
        {
            LabelCancelOverlayError = NetworkErrorMessage.ForTimeout();
        }
        finally
        {
            IsLabelBusy = false;
        }

        await RefreshPendingLabelAsync();
    }

    [RelayCommand]
    private void CancelLabelCancelOverlay() => CloseLabelCancelOverlay();

    private void CloseLabelCancelOverlay()
    {
        IsLabelCancelOverlayVisible = false;
        _labelCancelAccessToken = null;
        LabelCancelReasonText = string.Empty;
        LabelCancelOverlayError = string.Empty;
    }

    // ---------------------------------------------------------------------------------------------------------
    // Bypass: in tay có Tổ trưởng duyệt từng tem + đối chiếu mã quét (AC17/AC18)
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>AC17: yêu cầu Tổ trưởng đăng nhập CHO TỪNG TEM (<c>TesterLabel.ManualPrint</c>); sai tài khoản/thiếu quyền/Hủy -> không in, không cấp số.</summary>
    [RelayCommand(CanExecute = nameof(CanManualPrintLabel))]
    private async Task ManualPrintLabelAsync()
    {
        var token = RequestSupervisorApproval(TesterLabelManualPrintPermission, out _);
        if (token is null)
        {
            return;
        }

        IsLabelBusy = true;
        try
        {
            var label = await _testerLabelApiClient.IssueManualAsync(token);
            if (label.IsSample)
            {
                // US-46: tem hàng mẫu — khóa trạm chờ QC, in rồi chờ (in lỗi thì bấm IN LẠI, không cần duyệt).
                _firstArticle.Adopt(TesterLabelGateway.ToLabel(label));
                ShowReprintOutcome(await _firstArticle.ReprintAsync(), doneMessage: null);
                return;
            }

            PendingLabel = label;
            _bypassReprintCounted = false;
            await PrintBypassLabelAsync(label);
        }
        catch (ApiException ex)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, NetworkErrorMessage.ForConnectionFailure(ex));
        }
        catch (TaskCanceledException)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, NetworkErrorMessage.ForTimeout());
        }
        finally
        {
            IsLabelBusy = false;
        }

        await RefreshPendingLabelAsync();
    }

    /// <summary>In tem ở Bypass rồi báo server đã in lần đầu. Lỗi in -> tem vẫn Chờ dán, báo "In lại" (không tính lượt in lại — AC11).</summary>
    private async Task PrintBypassLabelAsync(TesterLabelDto label)
    {
        var asLabel = TesterLabelGateway.ToLabel(label);
        try
        {
            await _testerLabelGateway.PrintAsync(asLabel, CancellationToken.None);
            if (label.PrintCount == 0)
            {
                PendingLabel = await _testerLabelApiClient.RegisterPrintedAsync(label.Id);
            }

            ShowTesterNotice(TesterNoticeSeverity.Success, TesterTexts.StickAndScan(label.SequenceDisplay));
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, $"IN LỖI — bấm In lại. {ex.Message}");
        }
    }

    [RelayCommand(CanExecute = nameof(CanReprintBypassLabel))]
    private async Task ReprintBypassLabelAsync()
    {
        var label = PendingLabel;
        if (label is null)
        {
            return;
        }

        IsLabelBusy = true;
        try
        {
            if (label.PrintCount == 0 || _bypassReprintCounted)
            {
                // Lần in đầu bị lỗi / lần in lại trước đã tính lượt mà in lỗi: không tính thêm (AC11).
                await PrintBypassLabelAsync(label);
                return;
            }

            // AC13: mọi lần in lại cần Tổ trưởng duyệt.
            var token = RequestSupervisorApproval(TesterLabelReprintPermission, out _);
            if (token is null)
            {
                return;
            }

            var counted = await _testerLabelApiClient.CountReprintAsync(label.Id, token);
            PendingLabel = counted;
            _bypassReprintCounted = true;
            await PrintBypassLabelAsync(counted);
            _bypassReprintCounted = false;
        }
        catch (ApiException ex)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, ex.Message);
        }
        catch (HttpRequestException ex)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, NetworkErrorMessage.ForConnectionFailure(ex));
        }
        catch (TaskCanceledException)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, NetworkErrorMessage.ForTimeout());
        }
        finally
        {
            IsLabelBusy = false;
        }

        await RefreshPendingLabelAsync();
    }

    /// <summary>
    /// AC18: ở Bypass, chỉ nhận mã quét ĐÚNG tem vừa in (tem Chờ dán của trạm). Chưa có tem -> yêu cầu "IN TEM"; quét mã khác ->
    /// "SAI TEM", không lưu, ghi event LABEL_MISMATCH. Trả true nếu được phép đi tiếp luồng lưu thường.
    /// </summary>
    private async Task<bool> AcceptBypassLabelScanAsync(string tagCode)
    {
        await RefreshPendingLabelAsync();
        var label = PendingLabel;
        if (label is null)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, "Chưa có tem để quét — bấm \"IN TEM\" (Tổ trưởng duyệt) rồi dán và quét tem.");
            return false;
        }

        if (string.Equals(tagCode.Trim(), label.TagCode, StringComparison.Ordinal))
        {
            return true;
        }

        var message = TesterTexts.WrongLabel(label.SequenceDisplay);
        ShowTesterNotice(TesterNoticeSeverity.Error, message);
        _ = RecordLabelMismatchAsync(tagCode, label);
        return false;
    }

    private async Task RecordLabelMismatchAsync(string tagCode, TesterLabelDto label)
    {
        try
        {
            await _testerApiClient.RecordEventAsync(new RecordTesterEventRequest
            {
                EventType = TesterEventType.LabelMismatch,
                TagCode = tagCode,
                Detail = $"Quét '{tagCode}' thay vì tem số {label.SequenceDisplay} (Bypass).",
            });
        }
        catch (Exception)
        {
            // Event log là phụ trợ — không chặn thao tác.
        }
    }

    // ---------------------------------------------------------------------------------------------------------

    /// <summary>Mở LoginDialog yêu cầu permission; trả access token của Tổ trưởng (null nếu Hủy/sai tài khoản/thiếu quyền).</summary>
    private string? RequestSupervisorApproval(string requiredPermission, out string? username)
    {
        username = null;
        var dialog = _serviceProvider.GetRequiredService<Views.LoginDialog>();
        dialog.ViewModel.RequiredPermission = requiredPermission;
        dialog.Owner = Application.Current?.MainWindow;

        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var result = dialog.ViewModel.NgConfirmationLoginResult;
        username = result?.Username;
        return string.IsNullOrEmpty(result?.AccessToken) ? null : result.AccessToken;
    }
}
