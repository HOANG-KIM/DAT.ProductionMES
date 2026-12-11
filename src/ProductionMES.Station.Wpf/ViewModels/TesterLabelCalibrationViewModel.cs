using System.Globalization;
using System.Net;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.PackingBoxes;
using ProductionMES.Station.Wpf.Services.Tester;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// ViewModel trang "Canh tem QR" (US-31/AC6) trong <c>MainWindow</c>: Tổ trưởng chỉnh Lệch X / Lệch Y (mm, âm được, tối đa ±20) +
/// Xoay cả tem 180°, "In thử" bằng giá trị đang nhập (chưa lưu) rồi "Lưu" lên server theo trạm. Dùng phiên Tổ trưởng dùng chung
/// (<see cref="ISupervisorSessionService"/>); nếu token hết hạn/thiếu quyền <c>TesterLabel.Calibrate</c> thì yêu cầu đăng nhập lại
/// đúng quyền qua <c>LoginDialog</c> (cùng idiom ReworkUnlock). Server vẫn là nơi áp quyền cuối cùng.
/// </summary>
public partial class TesterLabelCalibrationViewModel : ObservableObject, IDisposable
{
    /// <summary>Literal khớp <c>PermissionPolicies.TesterLabelCalibrate</c> phía server.</summary>
    internal const string CalibratePermission = "TesterLabel.Calibrate";

    /// <summary>Giới hạn server: |lệch| tối đa 20 mm.</summary>
    internal const decimal MaxOffsetMm = 20m;

    private readonly ITesterLabelCalibrationService _calibrationService;
    private readonly ITesterApiClient _testerApiClient;
    private readonly ITesterLabelApiClient _labelApiClient;
    private readonly TesterStationController _tester;
    private readonly ISupervisorSessionService _sessionService;
    private readonly IServiceProvider _serviceProvider;

    private bool _hasMachine;
    private bool _isBypass;
    private bool _isActive;
    private TesterLabelDto? _pendingLabel;
    private TesterLabelTemplateType? _templateType;
    private string _templateLoadError = string.Empty;

    [ObservableProperty]
    private string offsetXText = "0.0";

    [ObservableProperty]
    private string offsetYText = "0.0";

    [ObservableProperty]
    private bool rotate180;

    [ObservableProperty]
    private string templateInfoText = "Đang đọc template...";

    [ObservableProperty]
    private string testPrintBlockReason = string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isLoaded;

    public TesterLabelCalibrationViewModel(
        ITesterLabelCalibrationService calibrationService,
        ITesterApiClient testerApiClient,
        ITesterLabelApiClient labelApiClient,
        TesterStationController tester,
        ISupervisorSessionService sessionService,
        IServiceProvider serviceProvider)
    {
        _calibrationService = calibrationService;
        _testerApiClient = testerApiClient;
        _labelApiClient = labelApiClient;
        _tester = tester;
        _sessionService = sessionService;
        _serviceProvider = serviceProvider;
        _tester.Changed += OnTesterChanged;
    }

    public bool HasBlockReason => !string.IsNullOrEmpty(TestPrintBlockReason);

    /// <summary>Có thể In thử: không bận, không có lý do chặn.</summary>
    public bool CanPrintTest => IsLoaded && !IsBusy && !HasBlockReason;

    public bool CanSave => IsLoaded && !IsBusy;

    partial void OnTestPrintBlockReasonChanged(string value)
    {
        OnPropertyChanged(nameof(HasBlockReason));
        OnPropertyChanged(nameof(CanPrintTest));
        PrintTestCommand.NotifyCanExecuteChanged();
    }

    partial void OnIsBusyChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsLoadedChanged(bool value) => NotifyActionStateChanged();

    private void NotifyActionStateChanged()
    {
        OnPropertyChanged(nameof(CanPrintTest));
        OnPropertyChanged(nameof(CanSave));
        PrintTestCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    // ---------------------------------------------------------------------------------------------------------
    // Nạp dữ liệu
    // ---------------------------------------------------------------------------------------------------------

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            var state = await _testerApiClient.GetStationStateAsync();
            _hasMachine = state.UseArduino;
            _isBypass = state.UseArduino && !state.TesterEnabled;
            _isActive = state.UseArduino && state.TesterEnabled;

            if (!_hasMachine)
            {
                IsLoaded = false;
                TemplateInfoText = string.Empty;
                StatusMessage = "Trạm này không có máy thông điện nên không canh tem QR.";
                RefreshBlockReason();
                return;
            }

            var current = await _calibrationService.GetAsync();
            OffsetXText = Format(current.OffsetXMm);
            OffsetYText = Format(current.OffsetYMm);
            Rotate180 = current.Rotate180;

            await LoadTemplateAsync();
            await LoadPendingLabelAsync();
            IsLoaded = true;
            RefreshBlockReason();
        }
        catch (Exception ex) when (ex is InvalidOperationException or ApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            IsLoaded = false;
            StatusMessage = ex switch
            {
                ApiException api => api.Message,
                System.Net.Http.HttpRequestException http => NetworkErrorMessage.ForConnectionFailure(http),
                TaskCanceledException => NetworkErrorMessage.ForTimeout(),
                _ => ex.Message,
            };
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Loại template của kế hoạch đang chạy lấy từ spec "In thử" (không có API riêng trả tên template theo trạm).</summary>
    private async Task LoadTemplateAsync()
    {
        _templateLoadError = string.Empty;
        _templateType = null;
        try
        {
            var spec = await TesterServerApiAdapter.WrapAsync(() => _labelApiClient.GetTestPrintSpecAsync());
            _templateType = spec.TemplateType;
            TemplateInfoText = spec.TemplateType == TesterLabelTemplateType.Designed
                ? "Template đang dùng: loại Thiết kế (in trực tiếp từ bố cục)."
                : "Template đang dùng: loại Excel (in qua file .xlsx).";
        }
        catch (InvalidOperationException ex)
        {
            _templateLoadError = ex.Message;
            TemplateInfoText = $"Chưa xác định được template của kế hoạch đang chạy: {ex.Message}";
        }
    }

    private async Task LoadPendingLabelAsync()
    {
        try
        {
            _pendingLabel = await _labelApiClient.GetPendingAsync();
        }
        catch (Exception ex) when (ex is ApiException or System.Net.Http.HttpRequestException or TaskCanceledException)
        {
            // Giữ giá trị cũ — server vẫn kiểm tra khi cần.
        }
    }

    private void OnTesterChanged()
    {
        // TesterStationController có thể bắn từ luồng khác (serial) — đẩy về UI thread.
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            RefreshBlockReason();
        }
        else
        {
            dispatcher.BeginInvoke(RefreshBlockReason);
        }
    }

    /// <summary>
    /// Quy tắc "In thử" (US-31/AC6): máy BẬT thì phải ở Ready (không giữ OK / không chờ quét); Bypass thì không còn tem chờ dán —
    /// tránh nhầm tem in thử với tem thật. Chỉ template Thiết kế mới In thử được.
    /// </summary>
    internal void RefreshBlockReason()
    {
        TestPrintBlockReason = ComputeBlockReason();
    }

    private string ComputeBlockReason()
    {
        if (!_hasMachine)
        {
            return "Trạm này không có máy thông điện.";
        }

        if (_isActive)
        {
            switch (_tester.State)
            {
                case TesterState.Ready:
                    break;
                case TesterState.WaitScan:
                    return "Trạm đang chờ quét tem — quét xong mới In thử được.";
                case TesterState.Printing:
                    return "Trạm đang in tem thật — chờ in xong mới In thử được.";
                case TesterState.Binding:
                case TesterState.Saving:
                    return "Trạm đang xử lý kết quả thông điện — chờ xong mới In thử được.";
                default:
                    return "Máy thông điện chưa sẵn sàng (mất kết nối/đang dừng) — chờ trạm về trạng thái sẵn sàng mới In thử được.";
            }
        }

        if ((_isBypass || _isActive) && _pendingLabel is not null)
        {
            return $"Còn tem chờ dán số {_pendingLabel.SequenceDisplay} — dán và quét (hoặc Hủy tem trên Andon board) rồi mới In thử được.";
        }

        if (_templateType == TesterLabelTemplateType.Excel)
        {
            return "Template đang dùng là loại Excel — In thử chỉ hỗ trợ template Thiết kế. Vẫn có thể Lưu lệch/xoay cho các lần in sau.";
        }

        if (_templateType is null)
        {
            return string.IsNullOrEmpty(_templateLoadError)
                ? "Chưa xác định được template của kế hoạch đang chạy."
                : $"Chưa In thử được: {_templateLoadError}";
        }

        return string.Empty;
    }

    // ---------------------------------------------------------------------------------------------------------
    // Thao tác
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>Bước 0.1 mm cho nút +/-; tham số dạng chuỗi "X:0.1" / "Y:-0.1".</summary>
    [RelayCommand]
    private void Nudge(string parameter)
    {
        var parts = parameter.Split(':');
        if (parts.Length != 2 || !TryParse(parts[1], out var delta))
        {
            return;
        }

        if (parts[0] == "X")
        {
            OffsetXText = Format(ClampAfterNudge(OffsetXText, delta));
        }
        else
        {
            OffsetYText = Format(ClampAfterNudge(OffsetYText, delta));
        }
    }

    private static decimal ClampAfterNudge(string current, decimal delta)
    {
        TryParse(current, out var value);
        return Math.Clamp(Math.Round(value + delta, 1), -MaxOffsetMm, MaxOffsetMm);
    }

    [RelayCommand(CanExecute = nameof(CanPrintTest))]
    private async Task PrintTestAsync()
    {
        RefreshBlockReason();
        if (HasBlockReason)
        {
            StatusMessage = TestPrintBlockReason;
            return;
        }

        if (!TryReadValues(out var x, out var y))
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Đang in thử...";
        try
        {
            // In với giá trị đang nhập (chưa cần Lưu); KHÔNG cấp số, KHÔNG tạo bản ghi tem.
            await _calibrationService.PrintTestAsync(x, y, Rotate180);
            StatusMessage = "✓ Đã gửi tem in thử (dữ liệu mẫu). Kiểm tra tem rồi chỉnh tiếp hoặc bấm \"Lưu\".";
        }
        catch (Exception ex) when (ex is InvalidOperationException or PackingLabelPrintException)
        {
            StatusMessage = $"In thử lỗi: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanSave))]
    private async Task SaveAsync()
    {
        if (!TryReadValues(out var x, out var y))
        {
            return;
        }

        var token = _sessionService.AccessToken;
        if (string.IsNullOrEmpty(token))
        {
            token = RequestCalibrateLogin();
            if (token is null)
            {
                StatusMessage = "Chưa lưu: cần đăng nhập Tổ trưởng có quyền canh tem (TesterLabel.Calibrate).";
                return;
            }
        }

        IsBusy = true;
        StatusMessage = "Đang lưu...";
        try
        {
            TesterLabelCalibrationDto saved;
            try
            {
                saved = await _calibrationService.SaveAsync(x, y, Rotate180, token);
            }
            catch (InvalidOperationException ex) when (ex.InnerException is ApiException { StatusCode: HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden })
            {
                // Phiên chung hết hạn hoặc tài khoản không có TesterLabel.Calibrate -> đăng nhập lại đúng quyền, thử 1 lần nữa.
                var retryToken = RequestCalibrateLogin();
                if (retryToken is null)
                {
                    StatusMessage = "Chưa lưu: tài khoản không có quyền canh tem (TesterLabel.Calibrate) hoặc phiên đã hết hạn — đăng nhập lại bằng tài khoản có quyền.";
                    return;
                }

                saved = await _calibrationService.SaveAsync(x, y, Rotate180, retryToken);
            }

            OffsetXText = Format(saved.OffsetXMm);
            OffsetYText = Format(saved.OffsetYMm);
            Rotate180 = saved.Rotate180;
            StatusMessage = "✓ Đã lưu chỉnh lệch cho trạm này (áp dụng cho các lần in sau).";
        }
        catch (InvalidOperationException ex)
        {
            StatusMessage = ex.Message;
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>Đăng nhập lại có kiểm tra quyền <see cref="CalibratePermission"/> (dialog tự báo thiếu quyền tại popup).</summary>
    private string? RequestCalibrateLogin()
    {
        var dialog = _serviceProvider.GetRequiredService<Views.LoginDialog>();
        dialog.ViewModel.RequiredPermission = CalibratePermission;
        dialog.Owner = Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault();
        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var token = dialog.ViewModel.NgConfirmationLoginResult?.AccessToken;
        return string.IsNullOrEmpty(token) ? null : token;
    }

    private bool TryReadValues(out decimal x, out decimal y)
    {
        y = 0m;
        if (!TryParse(OffsetXText, out x) || !TryParse(OffsetYText, out y))
        {
            StatusMessage = "Lệch X / Lệch Y phải là số (mm), vd -1.5 hoặc 0.8.";
            return false;
        }

        if (Math.Abs(x) > MaxOffsetMm || Math.Abs(y) > MaxOffsetMm)
        {
            StatusMessage = $"Lệch X / Lệch Y chỉ được trong khoảng ±{MaxOffsetMm:0} mm.";
            return false;
        }

        return true;
    }

    internal static bool TryParse(string? text, out decimal value)
        => decimal.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    internal static string Format(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    public void Dispose() => _tester.Changed -= OnTesterChanged;
}
