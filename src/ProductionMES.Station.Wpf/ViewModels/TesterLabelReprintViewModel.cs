using System.Collections.ObjectModel;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.PackingBoxes;
using ProductionMES.Station.Wpf.Services.Tester;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// ViewModel trang "In lại tem QR" (US-45), có ở mọi trạm: quét tem cũ → đối chiếu → chọn khổ giấy + lý do → in lại đúng mã → bắt buộc
/// quét tem mới (khớp mã) và xác nhận chữ in rõ mới hoàn tất. In ra máy in mặc định của Windows. Không tạo <c>Scan</c>. Log in lại ghi
/// ngay sau khi in; dòng "đã kiểm tra" chỉ có khi hoàn tất, nên thoát giữa chừng vẫn truy được là chưa kiểm tra.
/// </summary>
public partial class TesterLabelReprintViewModel : ObservableObject
{
    /// <summary>Literal khớp <c>PermissionPolicies.TesterLabelReprint</c> phía server (Station.Wpf KHÔNG reference backend).</summary>
    internal const string ReprintPermission = "TesterLabel.Reprint";

    private const string OtherReason = "Khác";

    private readonly ITesterLabelApiClient _apiClient;
    private readonly IDesignedLabelPrinter _designedPrinter;
    private readonly ILabelFilePrinter _filePrinter;
    private readonly IReprintCalibrationStore _calibrationStore;
    private readonly TesterStationController _tester;
    private readonly ISupervisorSessionService _sessionService;
    private readonly IServiceProvider _serviceProvider;

    private string? _reprintAccessToken;
    private string _printerName = string.Empty;

    /// <summary>Lý do của lần in đã ra giấy nhưng chưa ghi được log — null khi đã ghi xong.</summary>
    private string? _unrecordedReason;

    [ObservableProperty]
    private string tagText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasPreview), nameof(IsDesigned), nameof(IsExcel), nameof(LabelSizeText), nameof(PrintCountText))]
    private ConfirmedLabelDto? preview;

    [ObservableProperty]
    private string printerText = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(PaperWarning), nameof(HasPaperWarning))]
    private LabelPaperOption? selectedPaper;

    [ObservableProperty]
    private string offsetXText = "0.0";

    [ObservableProperty]
    private string offsetYText = "0.0";

    [ObservableProperty]
    private bool rotate180;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsOtherReason))]
    private string? selectedReason;

    [ObservableProperty]
    private string otherReasonText = string.Empty;

    /// <summary>Đã in, đang chờ kiểm tra tem mới — chưa cho tìm tem khác.</summary>
    [ObservableProperty]
    private bool isVerifying;

    [ObservableProperty]
    private string verifyText = string.Empty;

    [ObservableProperty]
    private bool isCodeMatched;

    [ObservableProperty]
    private bool isCodeMismatched;

    [ObservableProperty]
    private bool isTextConfirmed;

    [ObservableProperty]
    private string statusMessage = "Quét tem QR bị mất chữ để bắt đầu.";

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isBusy;

    public TesterLabelReprintViewModel(
        ITesterLabelApiClient apiClient,
        IDesignedLabelPrinter designedPrinter,
        ILabelFilePrinter filePrinter,
        IReprintCalibrationStore calibrationStore,
        TesterStationController tester,
        ISupervisorSessionService sessionService,
        IServiceProvider serviceProvider,
        StationOptions options)
    {
        _apiClient = apiClient;
        _designedPrinter = designedPrinter;
        _filePrinter = filePrinter;
        _calibrationStore = calibrationStore;
        _tester = tester;
        _sessionService = sessionService;
        _serviceProvider = serviceProvider;
        StationText = $"Trạm {options.WorkStationName} — in ra máy in mặc định của Windows. Nhớ thay cuộn tem đúng khổ trước khi in và lắp lại cuộn cũ sau khi xong.";
    }

    public string StationText { get; }

    public ObservableCollection<LabelPaperOption> Papers { get; } = new();

    public IReadOnlyList<string> ReasonOptions { get; } = new[] { "Mất chữ", "Mờ", "Rách", OtherReason };

    public bool HasPreview => Preview is not null;

    public bool IsDesigned => Preview?.PrintSpec.TemplateType == TesterLabelTemplateType.Designed;

    public bool IsExcel => Preview?.PrintSpec.TemplateType == TesterLabelTemplateType.Excel;

    public bool IsOtherReason => SelectedReason == OtherReason;

    public string LabelSizeText => Preview is { } p && IsDesigned
        ? $"{p.PrintSpec.LabelWidthMm:0.##} × {p.PrintSpec.LabelHeightMm:0.##} mm"
        : "Theo file Excel";

    public string PrintCountText => $"{Preview?.PrintCount ?? 0} lần";

    public string PaperWarning
    {
        get
        {
            if (!IsDesigned || SelectedPaper is { IsMatch: true })
            {
                return string.Empty;
            }

            return SelectedPaper is null
                ? $"Driver máy in chưa có khổ {LabelSizeText}. Tạo khổ này trong Printing Preferences rồi bấm \"Làm mới\", hoặc tự chọn khổ khác."
                : $"Khổ đã chọn KHÔNG khớp khổ tem {LabelSizeText} — có thể in lệch hoặc ra tem trắng.";
        }
    }

    public bool HasPaperWarning => PaperWarning.Length > 0;

    public bool CanFind => !IsBusy && !IsVerifying;

    public bool CanPrint => !IsBusy && HasPreview;

    public bool CanPrintTest => CanPrint && IsDesigned && !IsVerifying;

    public bool CanComplete => !IsBusy && IsVerifying && IsCodeMatched && IsTextConfirmed;

    public string PrintButtonText => IsVerifying ? "🖨 In lại lần nữa" : "🖨 In lại";

    partial void OnIsBusyChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsVerifyingChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsCodeMatchedChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsTextConfirmedChanged(bool value) => NotifyActionStateChanged();

    partial void OnPreviewChanged(ConfirmedLabelDto? value) => NotifyActionStateChanged();

    private void NotifyActionStateChanged()
    {
        OnPropertyChanged(nameof(CanFind));
        OnPropertyChanged(nameof(PrintButtonText));
        FindCommand.NotifyCanExecuteChanged();
        PrintCommand.NotifyCanExecuteChanged();
        PrintTestCommand.NotifyCanExecuteChanged();
        RefreshPapersCommand.NotifyCanExecuteChanged();
        CompleteCommand.NotifyCanExecuteChanged();
    }

    /// <summary>AC8: đổi khổ giấy -> lấy lệch in đã nhớ của (máy in, khổ); chưa có thì theo "Canh tem QR" của trạm đang in.</summary>
    partial void OnSelectedPaperChanged(LabelPaperOption? value)
    {
        if (Preview is null)
        {
            return;
        }

        var saved = value is null ? null : _calibrationStore.Get(_printerName, value.Name);
        OffsetXText = TesterLabelCalibrationViewModel.Format(saved?.OffsetXMm ?? Preview.PrintSpec.OffsetXMm);
        OffsetYText = TesterLabelCalibrationViewModel.Format(saved?.OffsetYMm ?? Preview.PrintSpec.OffsetYMm);
        Rotate180 = saved?.Rotate180 ?? Preview.PrintSpec.Rotate180;
    }

    // ---------------------------------------------------------------------------------------------------------
    // Tìm tem + khổ giấy
    // ---------------------------------------------------------------------------------------------------------

    [RelayCommand(CanExecute = nameof(CanFind))]
    private async Task FindAsync()
    {
        var code = TagText.Trim();
        if (code.Length == 0)
        {
            SetStatus("Chưa quét mã tem.", isError: true);
            return;
        }

        Preview = null;
        await RunAsync(async () =>
        {
            SetStatus("Đang tìm tem...", isError: false);
            var found = await CallWithReprintAuthAsync(token => _apiClient.FindConfirmedAsync(code, token));
            if (found is null)
            {
                return;
            }

            Preview = found;
            SelectedReason = null;
            OtherReasonText = string.Empty;
            SetStatus("Đã tìm thấy tem — đối chiếu với sản phẩm, chọn khổ giấy và lý do rồi bấm \"In lại\".", isError: false);
            await LoadPapersAsync();
        });
    }

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private Task RefreshPapersAsync() => RunAsync(LoadPapersAsync);

    private async Task LoadPapersAsync()
    {
        SelectedPaper = null;
        Papers.Clear();
        _printerName = string.Empty;
        PrinterText = "—";
        var spec = Preview!.PrintSpec;
        var info = await _designedPrinter.GetPrinterInfoAsync(spec.LabelWidthMm, spec.LabelHeightMm);
        _printerName = info.PrinterName;
        PrinterText = info.PrinterName;
        if (!IsDesigned)
        {
            return;
        }

        foreach (var paper in info.Papers.OrderByDescending(p => p.IsMatch))
        {
            Papers.Add(paper);
        }

        SelectedPaper = Papers.FirstOrDefault(p => p.IsMatch);
        if (SelectedPaper is null)
        {
            OnSelectedPaperChanged(null);
        }

        OnPropertyChanged(nameof(PaperWarning));
        OnPropertyChanged(nameof(HasPaperWarning));
    }

    // ---------------------------------------------------------------------------------------------------------
    // In
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>AC8: in thử bằng mã giả cùng độ dài (đầu mã là "TEST") — không ghi log, quét vào đâu cũng không khớp tem thật.</summary>
    [RelayCommand(CanExecute = nameof(CanPrintTest))]
    private Task PrintTestAsync() => RunAsync(async () =>
    {
        if (!TryBuildSpec(out var spec) || !ConfirmPaper() || await IsBlockedByStationAsync())
        {
            return;
        }

        spec.IsTest = true;
        spec.TagCode = "TEST" + (spec.TagCode.Length > 4 ? spec.TagCode[4..] : string.Empty);
        SetStatus("Đang in thử...", isError: false);
        await _designedPrinter.PrintAsync(spec, SelectedPaper!);
        RememberCalibration(spec);
        SetStatus("✓ Đã gửi tem in thử (mã giả, KHÔNG dán lên sản phẩm). Xem vị trí in rồi bấm \"In lại\".", isError: false);
    });

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private Task PrintAsync() => RunAsync(async () =>
    {
        var reason = (IsOtherReason ? OtherReasonText : SelectedReason ?? string.Empty).Trim();
        if (reason.Length == 0)
        {
            SetStatus(IsOtherReason ? "Nhập nội dung lý do in lại." : "Chọn lý do in lại.", isError: true);
            return;
        }

        TesterLabelPrintSpecDto? spec = null;
        if (IsDesigned)
        {
            if (!TryBuildSpec(out spec) || !ConfirmPaper())
            {
                return;
            }
        }

        if (await IsBlockedByStationAsync())
        {
            return;
        }

        // Lần in trước còn nợ log thì ghi bù trước, không để mất.
        if (!await TryRecordAsync())
        {
            return;
        }

        // Kiểm tra phiên/quyền + trạng thái tem ngay TRƯỚC khi in (AC2/AC5).
        var tag = Preview!;
        SetStatus("Đang in...", isError: false);
        if (await CallWithReprintAuthAsync(token => _apiClient.FindConfirmedAsync(tag.TagCode, token)) is null)
        {
            return;
        }

        if (spec is not null)
        {
            await _designedPrinter.PrintAsync(spec, SelectedPaper!);
            RememberCalibration(spec);
        }
        else if (!await PrintExcelAsync(tag.Id))
        {
            return;
        }

        _unrecordedReason = reason;
        VerifyText = string.Empty;
        IsCodeMatched = false;
        IsCodeMismatched = false;
        IsTextConfirmed = false;
        IsVerifying = true;
        if (await TryRecordAsync())
        {
            SetStatus("✓ Đã gửi lệnh in. BÓC BỎ tem cũ, dán tem mới rồi quét tem mới để kiểm tra.", isError: false);
        }
    });

    private async Task<bool> PrintExcelAsync(int labelId)
    {
        var tempFilePath = Path.Combine(Path.GetTempPath(), $"tem-qr-in-lai-{labelId}-{Guid.NewGuid():N}.xlsx");
        try
        {
            var downloaded = await CallWithReprintAuthAsync(async token =>
            {
                await _apiClient.DownloadConfirmedFileAsync(labelId, tempFilePath, token);
                return tempFilePath;
            });
            if (downloaded is null)
            {
                return false;
            }

            await _filePrinter.PrintFileAsync(tempFilePath);
            return true;
        }
        finally
        {
            LabelFilePrinter.TryDeleteFile(tempFilePath);
        }
    }

    /// <summary>AC13: ghi log của lần in đã ra giấy. Lỗi thì giữ lại để ghi bù khi "Hoàn tất"/"In lại lần nữa".</summary>
    private async Task<bool> TryRecordAsync()
    {
        if (_unrecordedReason is null)
        {
            return true;
        }

        try
        {
            var tag = Preview!;
            var result = await CallWithReprintAuthAsync(token => _apiClient.RecordConfirmedReprintAsync(tag.Id, _unrecordedReason, token));
            if (result is null)
            {
                SetStatus("Tem đã in nhưng CHƯA ghi được lịch sử (chưa đăng nhập) — sẽ ghi lại khi bấm \"Hoàn tất\".", isError: true);
                return false;
            }

            _unrecordedReason = null;
            tag.PrintCount = result.PrintCount;
            OnPropertyChanged(nameof(PrintCountText));
            return true;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            SetStatus($"Tem đã in nhưng CHƯA ghi được lịch sử: {ToMessage(ex)} — sẽ ghi lại khi bấm \"Hoàn tất\".", isError: true);
            return false;
        }
    }

    /// <summary>AC11: không in xen vào lúc trạm thông điện đang xử lý tem thật / còn tem chờ dán.</summary>
    private async Task<bool> IsBlockedByStationAsync()
    {
        if (_tester.State is not (TesterState.Stopped or TesterState.Disconnected or TesterState.Ready))
        {
            SetStatus("Trạm đang xử lý tem thật (in/chờ quét/lưu) — xong lượt này mới in lại được.", isError: true);
            return true;
        }

        if (await _apiClient.GetPendingAsync() is { } pending)
        {
            SetStatus($"Trạm còn tem chờ dán số {pending.SequenceDisplay} — dán và quét (hoặc Hủy tem trên Andon) rồi mới in lại được.", isError: true);
            return true;
        }

        return false;
    }

    private bool ConfirmPaper()
    {
        if (SelectedPaper is null)
        {
            SetStatus("Chưa chọn khổ giấy.", isError: true);
            return false;
        }

        return SelectedPaper.IsMatch || MessageBox.Show(
            $"{PaperWarning}\n\nVẫn in với khổ \"{SelectedPaper.Name}\"?", "Khổ giấy không khớp",
            MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) == MessageBoxResult.Yes;
    }

    private bool TryBuildSpec(out TesterLabelPrintSpecDto spec)
    {
        var source = Preview!.PrintSpec;
        spec = new TesterLabelPrintSpecDto
        {
            TemplateType = source.TemplateType,
            TagCode = source.TagCode,
            ModelText = source.ModelText,
            LabelWidthMm = source.LabelWidthMm,
            LabelHeightMm = source.LabelHeightMm,
            Layout = source.Layout,
            Rotate180 = Rotate180,
        };

        const decimal max = TesterLabelCalibrationViewModel.MaxOffsetMm;
        if (!TesterLabelCalibrationViewModel.TryParse(OffsetXText, out var x) || !TesterLabelCalibrationViewModel.TryParse(OffsetYText, out var y)
            || Math.Abs(x) > max || Math.Abs(y) > max)
        {
            SetStatus($"Lệch X / Lệch Y phải là số trong khoảng ±{max:0} mm.", isError: true);
            return false;
        }

        spec.OffsetXMm = x;
        spec.OffsetYMm = y;
        return true;
    }

    private void RememberCalibration(TesterLabelPrintSpecDto spec)
        => _calibrationStore.Save(_printerName, SelectedPaper!.Name, spec.OffsetXMm, spec.OffsetYMm, spec.Rotate180);

    // ---------------------------------------------------------------------------------------------------------
    // Kiểm tra tem mới (AC12)
    // ---------------------------------------------------------------------------------------------------------

    /// <summary>So mã quét từ tem mới với mã quét lúc đầu (khớp nguyên văn).</summary>
    [RelayCommand]
    private void CheckScan()
    {
        var scanned = VerifyText.Trim();
        if (!IsVerifying || scanned.Length == 0)
        {
            return;
        }

        IsCodeMatched = string.Equals(scanned, Preview!.TagCode, StringComparison.Ordinal);
        IsCodeMismatched = !IsCodeMatched;
        if (IsCodeMatched)
        {
            SetStatus("✓ Mã tem mới KHỚP mã ban đầu. So chữ trên tem rồi tích xác nhận và bấm \"Hoàn tất\".", isError: false);
        }
        else
        {
            VerifyText = string.Empty;
            SetStatus("SAI TEM — mã vừa quét không khớp mã ban đầu. Quét lại đúng tem vừa in.", isError: true);
        }
    }

    [RelayCommand(CanExecute = nameof(CanComplete))]
    private Task CompleteAsync() => RunAsync(async () =>
    {
        if (!await TryRecordAsync())
        {
            return;
        }

        var tag = Preview!;
        var done = await CallWithReprintAuthAsync(async token =>
        {
            await _apiClient.VerifyConfirmedReprintAsync(tag.Id, tag.TagCode, IsTextConfirmed, token);
            return tag;
        });
        if (done is null)
        {
            return;
        }

        IsVerifying = false;
        Preview = null;
        TagText = string.Empty;
        VerifyText = string.Empty;
        SetStatus($"✓ Hoàn tất in lại tem số {tag.SequenceDisplay} (Lot {tag.Lot}). Trả sản phẩm về chỗ cũ, KHÔNG quét lại ở Đóng thùng.", isError: false);
    });

    // ---------------------------------------------------------------------------------------------------------

    private async Task RunAsync(Func<Task> action)
    {
        IsBusy = true;
        try
        {
            await action();
        }
        catch (PackingLabelPrintException ex)
        {
            SetStatus($"Lỗi máy in: {ex.Message}", isError: true);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            SetStatus(ToMessage(ex), isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// Gọi API bằng phiên Tổ trưởng dùng chung; chưa có phiên / 401 / 403 -> đăng nhập lại đúng quyền rồi thử 1 lần nữa (cùng cách US-42).
    /// Trả <c>null</c> nếu người dùng hủy đăng nhập.
    /// </summary>
    private async Task<T?> CallWithReprintAuthAsync<T>(Func<string, Task<T>> call) where T : class
    {
        var token = _reprintAccessToken ?? _sessionService.AccessToken;
        if (!string.IsNullOrEmpty(token))
        {
            try
            {
                return await call(token);
            }
            catch (ApiException ex) when (ex.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
            {
                _reprintAccessToken = null;
            }
        }

        var retryToken = RequestReprintLogin();
        if (retryToken is null)
        {
            SetStatus("Cần đăng nhập Tổ trưởng có quyền in lại tem QR (TesterLabel.Reprint) hoặc phiên đã hết hạn.", isError: true);
            return null;
        }

        _reprintAccessToken = retryToken;
        return await call(retryToken);
    }

    private string? RequestReprintLogin()
    {
        var dialog = _serviceProvider.GetRequiredService<Views.LoginDialog>();
        dialog.ViewModel.RequiredPermission = ReprintPermission;
        dialog.Owner = Application.Current?.Windows.OfType<MainWindow>().FirstOrDefault();
        if (dialog.ShowDialog() != true)
        {
            return null;
        }

        var token = dialog.ViewModel.NgConfirmationLoginResult?.AccessToken;
        return string.IsNullOrEmpty(token) ? null : token;
    }

    private void SetStatus(string message, bool isError)
    {
        StatusMessage = message;
        IsError = isError;
    }

    private static string ToMessage(Exception ex) => ex switch
    {
        HttpRequestException http => NetworkErrorMessage.ForConnectionFailure(http),
        TaskCanceledException => NetworkErrorMessage.ForTimeout(),
        _ => ex.Message,
    };
}
