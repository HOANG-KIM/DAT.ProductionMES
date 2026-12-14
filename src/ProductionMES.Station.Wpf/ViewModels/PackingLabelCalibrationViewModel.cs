using System.Collections.ObjectModel;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.PackingBoxes;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>1 lựa chọn mẫu để In thử — <see cref="TemplateId"/> null = mẫu Thiết kế của Model kế hoạch đang chạy tại trạm.</summary>
public sealed record PackingLabelTestTemplateOption(int? TemplateId, string DisplayName);

/// <summary>
/// ViewModel trang "Canh tem thùng" (US-38/AC7) trong <c>MainWindow</c>: Tổ trưởng chỉnh Lệch X / Lệch Y (mm, âm được, tối đa ±20) + Xoay cả
/// tem 180°, "In thử" với giá trị đang nhập (chưa lưu, không tạo thùng, không cấp số) rồi "Lưu" lên server theo trạm. Cùng idiom trang
/// "Canh tem QR" (US-31): phiên Tổ trưởng dùng chung; thiếu quyền <c>PackingLabel.Calibrate</c> / hết phiên thì đăng nhập lại đúng quyền.
/// Chỉ chỉnh lệch — bố cục mẫu sửa trên web-admin.
/// </summary>
public partial class PackingLabelCalibrationViewModel : ObservableObject
{
    /// <summary>Literal khớp <c>PermissionPolicies.PackingLabelCalibrate</c> phía server.</summary>
    internal const string CalibratePermission = "PackingLabel.Calibrate";

    internal const decimal MaxOffsetMm = 20m;

    private readonly IPackingBoxApiClient _apiClient;
    private readonly IPackingDesignedLabelPrinter _printer;
    private readonly ISupervisorSessionService _sessionService;
    private readonly IServiceProvider _serviceProvider;
    private readonly StationOptions _options;

    [ObservableProperty]
    private string offsetXText = "0.0";

    [ObservableProperty]
    private string offsetYText = "0.0";

    [ObservableProperty]
    private bool rotate180;

    [ObservableProperty]
    private PackingLabelTestTemplateOption? selectedTemplate;

    [ObservableProperty]
    private string lastUpdateText = string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isLoaded;

    public PackingLabelCalibrationViewModel(
        IPackingBoxApiClient apiClient,
        IPackingDesignedLabelPrinter printer,
        ISupervisorSessionService sessionService,
        IServiceProvider serviceProvider,
        StationOptions options)
    {
        _apiClient = apiClient;
        _printer = printer;
        _sessionService = sessionService;
        _serviceProvider = serviceProvider;
        _options = options;
    }

    public ObservableCollection<PackingLabelTestTemplateOption> TemplateOptions { get; } = new();

    public string StationText => $"Trạm {_options.WorkStationName} — chỉ chỉnh lệch in; bố cục mẫu tem sửa trên web-admin (Mẫu tem đóng thùng).";

    public bool CanAct => IsLoaded && !IsBusy;

    partial void OnIsBusyChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsLoadedChanged(bool value) => NotifyActionStateChanged();

    private void NotifyActionStateChanged()
    {
        OnPropertyChanged(nameof(CanAct));
        PrintTestCommand.NotifyCanExecuteChanged();
        SaveCommand.NotifyCanExecuteChanged();
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            if (!_options.IsPackingStage)
            {
                IsLoaded = false;
                StatusMessage = "Trạm này không phải công đoạn Đóng thùng nên không canh tem thùng.";
                return;
            }

            var current = await _apiClient.GetLabelCalibrationAsync();
            ApplyCalibration(current);

            var templates = await _apiClient.GetLabelTemplatesAsync();
            var previous = SelectedTemplate?.TemplateId;
            TemplateOptions.Clear();
            TemplateOptions.Add(new PackingLabelTestTemplateOption(null, "Mẫu của Model đang chạy tại trạm"));
            foreach (var template in templates)
            {
                TemplateOptions.Add(new PackingLabelTestTemplateOption(template.Id, template.DisplayName));
            }

            SelectedTemplate = TemplateOptions.FirstOrDefault(o => o.TemplateId == previous) ?? TemplateOptions[0];
            IsLoaded = true;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            IsLoaded = false;
            StatusMessage = ToMessage(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private void ApplyCalibration(PackingLabelCalibrationDto calibration)
    {
        OffsetXText = Format(calibration.OffsetXMm);
        OffsetYText = Format(calibration.OffsetYMm);
        Rotate180 = calibration.Rotate180;
        LastUpdateText = calibration.UpdatedAtUtc is { } at
            ? $"Sửa lần cuối: {at.ToLocalTime():dd/MM/yyyy HH:mm} bởi {calibration.UpdatedByUserName ?? "?"}"
            : "Chưa chỉnh lệch lần nào (đang dùng 0 / 0).";
    }

    /// <summary>Bước +/-; tham số "X:0.1" / "Y:-1".</summary>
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

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task PrintTestAsync()
    {
        if (!TryReadValues(out var x, out var y))
        {
            return;
        }

        IsBusy = true;
        StatusMessage = "Đang in thử...";
        try
        {
            // In với giá trị đang nhập (chưa lưu); KHÔNG tạo thùng, KHÔNG cấp số thùng, không ảnh hưởng bộ đếm.
            var spec = await _apiClient.GetTestPrintSpecAsync(SelectedTemplate?.TemplateId);
            spec.OffsetXMm = x;
            spec.OffsetYMm = y;
            spec.Rotate180 = Rotate180;
            await _printer.PrintAsync(spec);
            StatusMessage = $"✓ Đã gửi tem in thử \"{spec.TemplateName}\" (dữ liệu mẫu). Kiểm tra tem rồi chỉnh tiếp hoặc bấm \"Lưu\".";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException or PackingLabelPrintException)
        {
            StatusMessage = $"In thử lỗi: {ToMessage(ex)}";
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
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
                StatusMessage = "Chưa lưu: cần đăng nhập Tổ trưởng có quyền canh tem thùng (PackingLabel.Calibrate).";
                return;
            }
        }

        IsBusy = true;
        StatusMessage = "Đang lưu...";
        try
        {
            PackingLabelCalibrationDto saved;
            try
            {
                saved = await _apiClient.UpdateLabelCalibrationAsync(_options.WorkStationId, x, y, Rotate180, token);
            }
            catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                // Phiên chung hết hạn hoặc tài khoản không có PackingLabel.Calibrate -> đăng nhập lại đúng quyền, thử 1 lần nữa.
                var retryToken = RequestCalibrateLogin();
                if (retryToken is null)
                {
                    StatusMessage = "Chưa lưu: tài khoản không có quyền canh tem thùng (PackingLabel.Calibrate) hoặc phiên đã hết hạn.";
                    return;
                }

                saved = await _apiClient.UpdateLabelCalibrationAsync(_options.WorkStationId, x, y, Rotate180, retryToken);
            }

            ApplyCalibration(saved);
            StatusMessage = "✓ Đã lưu lệch in cho trạm này (áp dụng cho các lần in tem thùng sau).";
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            StatusMessage = ToMessage(ex);
        }
        finally
        {
            IsBusy = false;
        }
    }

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

    private static string ToMessage(Exception ex) => ex switch
    {
        HttpRequestException http => NetworkErrorMessage.ForConnectionFailure(http),
        TaskCanceledException => NetworkErrorMessage.ForTimeout(),
        _ => ex.Message,
    };

    internal static bool TryParse(string? text, out decimal value)
        => decimal.TryParse((text ?? string.Empty).Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    internal static string Format(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);
}
