using System.Collections.ObjectModel;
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

/// <summary>
/// ViewModel trang "In lại tem thùng" (US-42) trong <c>MainWindow</c>, chỉ ở trạm Đóng thùng: Tổ trưởng nhập Model + Lot + Số thùng (có gợi ý),
/// "Tìm" thùng đã đóng xong, xem trước, chọn số bản (1..5) + lý do rồi "In". In theo snapshot của thùng, lệch + máy in của trạm đang thao tác
/// (dùng lại <see cref="IPackingLabelPrintService"/>); in xong mới ghi log (AC10/AC11). Phiên Tổ trưởng dùng chung — thiếu quyền
/// <c>PackingLabel.Reprint</c> / hết phiên thì đăng nhập lại đúng quyền rồi thử lại 1 lần, không mất thông tin đã nhập (AC12).
/// </summary>
public partial class PackingLabelReprintViewModel : ObservableObject
{
    /// <summary>Literal khớp <c>PermissionPolicies.PackingLabelReprint</c> phía server (Station.Wpf KHÔNG reference backend).</summary>
    internal const string ReprintPermission = "PackingLabel.Reprint";

    internal const int MaxCopies = 5;

    private static readonly TimeSpan SuggestionDelay = TimeSpan.FromMilliseconds(300);

    private readonly IPackingBoxApiClient _apiClient;
    private readonly IPackingLabelPrintService _printService;
    private readonly ISupervisorSessionService _sessionService;
    private readonly IServiceProvider _serviceProvider;
    private readonly StationOptions _options;

    /// <summary>Gợi ý Lot đầy đủ của Model hiện tại — <see cref="LotSuggestions"/> là bản đã lọc theo ô Lot.</summary>
    private List<PackingReprintLotSuggestionDto> _allLotSuggestions = new();
    private string _lotSuggestionsModelKey = string.Empty;
    private CancellationTokenSource? _modelSuggestionCts;
    private CancellationTokenSource? _lotSuggestionCts;

    /// <summary>true khi đang gán Text từ code (chọn gợi ý / điền sẵn) — không mở lại gợi ý.</summary>
    private bool _isApplyingSuggestion;

    private string? _reprintAccessToken;

    [ObservableProperty]
    private string modelText = string.Empty;

    [ObservableProperty]
    private string lotText = string.Empty;

    [ObservableProperty]
    private string boxNoText = string.Empty;

    [ObservableProperty]
    private string boxNoHint = string.Empty;

    [ObservableProperty]
    private bool isModelSuggestionsOpen;

    [ObservableProperty]
    private bool isLotSuggestionsOpen;

    [ObservableProperty]
    private PackingReprintBoxDto? preview;

    [ObservableProperty]
    private string copiesText = "1";

    [ObservableProperty]
    private string reason = string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isError;

    [ObservableProperty]
    private bool isBusy;

    [ObservableProperty]
    private bool isAvailable;

    public PackingLabelReprintViewModel(
        IPackingBoxApiClient apiClient,
        IPackingLabelPrintService printService,
        ISupervisorSessionService sessionService,
        IServiceProvider serviceProvider,
        StationOptions options)
    {
        _apiClient = apiClient;
        _printService = printService;
        _sessionService = sessionService;
        _serviceProvider = serviceProvider;
        _options = options;
    }

    public ObservableCollection<string> ModelSuggestions { get; } = new();

    public ObservableCollection<PackingReprintLotSuggestionDto> LotSuggestions { get; } = new();

    /// <summary>AC9: chọn nhanh lý do (hoặc nhập tự do).</summary>
    public IReadOnlyList<string> ReasonOptions { get; } = new[] { "Hết giấy", "Kẹt giấy", "Tem hỏng", "Dán nhầm", "Khác" };

    public string StationText => $"Trạm {_options.WorkStationName} — in lại bằng máy in và lệch in của trạm này; nội dung tem theo dữ liệu đã lưu của thùng.";

    public bool HasPreview => Preview is not null;

    public bool CanAct => IsAvailable && !IsBusy;

    public string PreviewPackedAtText => Preview?.PackedAt is { } at ? at.ToString("dd/MM/yyyy HH:mm") : "—";

    public string PreviewWeekText => Preview?.Week is { } week ? week.ToString("00") : "—";

    public string PreviewPlanText => Preview is null
        ? string.Empty
        : $"#{Preview.ProductionPlanId}" + (Preview.PlanStatus is { } status ? $" ({PlanStatusText(status)})" : string.Empty);

    partial void OnIsBusyChanged(bool value) => NotifyActionStateChanged();

    partial void OnIsAvailableChanged(bool value) => NotifyActionStateChanged();

    partial void OnPreviewChanged(PackingReprintBoxDto? value)
    {
        OnPropertyChanged(nameof(HasPreview));
        OnPropertyChanged(nameof(PreviewPackedAtText));
        OnPropertyChanged(nameof(PreviewWeekText));
        OnPropertyChanged(nameof(PreviewPlanText));
        PrintCommand.NotifyCanExecuteChanged();
    }

    private void NotifyActionStateChanged()
    {
        OnPropertyChanged(nameof(CanAct));
        FindCommand.NotifyCanExecuteChanged();
        PrintCommand.NotifyCanExecuteChanged();
    }

    // Đổi bất kỳ ô tìm kiếm nào -> phần xem trước cũ không còn đúng, tắt nút "In" (AC4/AC5).
    partial void OnModelTextChanged(string value)
    {
        Preview = null;
        if (_isApplyingSuggestion)
        {
            return;
        }

        _ = RefreshModelSuggestionsAsync(value);
        _ = RefreshLotSuggestionsAsync(value);
    }

    partial void OnLotTextChanged(string value)
    {
        Preview = null;
        ApplyLotFilter(openPopup: !_isApplyingSuggestion);
        UpdateBoxNoHint();
    }

    partial void OnBoxNoTextChanged(string value) => Preview = null;

    [RelayCommand]
    private async Task LoadAsync()
    {
        StatusMessage = string.Empty;
        IsError = false;
        if (!_options.IsPackingStage)
        {
            IsAvailable = false;
            SetStatus("Trạm này không phải công đoạn Đóng thùng nên không in lại tem thùng.", isError: true);
            return;
        }

        IsAvailable = true;

        // AC2: điền sẵn Model + Lot theo kế hoạch đang Running của trạm (nếu có) — lỗi thì bỏ qua, vẫn nhập tay được.
        if (string.IsNullOrWhiteSpace(ModelText))
        {
            try
            {
                var state = await _apiClient.GetStateAsync();
                var model = state.HasRunningPlan ? state.Model : state.LastCompletedBox?.Model;
                if (!string.IsNullOrWhiteSpace(model))
                {
                    ApplyText(() => ModelText = model.Trim());
                    if (state.HasRunningPlan && !string.IsNullOrWhiteSpace(state.Lot))
                    {
                        ApplyText(() => LotText = state.Lot.Trim());
                    }
                }
            }
            catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
            {
            }
        }

        await RefreshLotSuggestionsAsync(ModelText, delay: false);
    }

    /// <summary>Chọn 1 Model từ danh sách gợi ý.</summary>
    public void SelectModelSuggestion(string model)
    {
        IsModelSuggestionsOpen = false;
        if (string.Equals(ModelText, model, StringComparison.Ordinal))
        {
            return;
        }

        ApplyText(() => ModelText = model);
        _ = RefreshLotSuggestionsAsync(model, delay: false);
    }

    /// <summary>Chọn 1 Lot từ danh sách gợi ý.</summary>
    public void SelectLotSuggestion(PackingReprintLotSuggestionDto suggestion)
    {
        IsLotSuggestionsOpen = false;
        ApplyText(() => LotText = suggestion.Lot);
    }

    /// <summary>Ô Model nhận focus -> hiện gợi ý (nạp lần đầu nếu chưa có).</summary>
    public void ShowModelSuggestions()
    {
        if (ModelSuggestions.Count > 0)
        {
            IsModelSuggestionsOpen = true;
            return;
        }

        _ = RefreshModelSuggestionsAsync(ModelText, delay: false);
    }

    public void ShowLotSuggestions() => ApplyLotFilter(openPopup: true, showAll: true);

    private void ApplyText(Action assign)
    {
        _isApplyingSuggestion = true;
        try
        {
            assign();
        }
        finally
        {
            _isApplyingSuggestion = false;
        }
    }

    private async Task RefreshModelSuggestionsAsync(string keyword, bool delay = true)
    {
        _modelSuggestionCts?.Cancel();
        var cts = _modelSuggestionCts = new CancellationTokenSource();
        try
        {
            if (delay)
            {
                await Task.Delay(SuggestionDelay, cts.Token);
            }

            var token = CurrentToken;
            if (string.IsNullOrEmpty(token))
            {
                return;
            }

            var models = await _apiClient.GetReprintModelSuggestionsAsync(keyword, token, cts.Token);
            if (cts.IsCancellationRequested)
            {
                return;
            }

            ModelSuggestions.Clear();
            foreach (var model in models.Where(m => !string.Equals(m, keyword.Trim(), StringComparison.OrdinalIgnoreCase)))
            {
                ModelSuggestions.Add(model);
            }

            IsModelSuggestionsOpen = ModelSuggestions.Count > 0;
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
            // Gợi ý chỉ để nhập nhanh — lỗi (kể cả hết phiên/thiếu quyền) không chặn nhập tay; "Tìm" sẽ hỏi đăng nhập lại.
        }
    }

    private async Task RefreshLotSuggestionsAsync(string model, bool delay = true)
    {
        _lotSuggestionCts?.Cancel();
        var cts = _lotSuggestionCts = new CancellationTokenSource();
        var modelKey = model.Trim().ToUpperInvariant();
        try
        {
            if (delay)
            {
                await Task.Delay(SuggestionDelay, cts.Token);
            }

            var token = CurrentToken;
            if (string.IsNullOrEmpty(modelKey) || string.IsNullOrEmpty(token))
            {
                SetLotSuggestions(modelKey, new List<PackingReprintLotSuggestionDto>());
                return;
            }

            var lots = await _apiClient.GetReprintLotSuggestionsAsync(model, token, cts.Token);
            if (!cts.IsCancellationRequested)
            {
                SetLotSuggestions(modelKey, lots.ToList());
            }
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException)
        {
        }
    }

    private void SetLotSuggestions(string modelKey, List<PackingReprintLotSuggestionDto> lots)
    {
        _lotSuggestionsModelKey = modelKey;
        _allLotSuggestions = lots;
        ApplyLotFilter(openPopup: false);
        UpdateBoxNoHint();
    }

    private void ApplyLotFilter(bool openPopup, bool showAll = false)
    {
        var keyword = LotText.Trim();
        var exact = _allLotSuggestions.Any(l => string.Equals(l.Lot, keyword, StringComparison.OrdinalIgnoreCase));
        var filtered = showAll || exact || keyword.Length == 0
            ? _allLotSuggestions
            : _allLotSuggestions.Where(l => l.Lot.Contains(keyword, StringComparison.OrdinalIgnoreCase)).ToList();

        LotSuggestions.Clear();
        foreach (var lot in filtered)
        {
            LotSuggestions.Add(lot);
        }

        if (openPopup)
        {
            IsLotSuggestionsOpen = LotSuggestions.Count > 0;
        }
        else if (LotSuggestions.Count == 0)
        {
            IsLotSuggestionsOpen = false;
        }
    }

    /// <summary>Gợi ý ô Số thùng theo Lot đã nhập (khoảng số đã đóng xong).</summary>
    private void UpdateBoxNoHint()
    {
        var lot = _allLotSuggestions.FirstOrDefault(l => string.Equals(l.Lot, LotText.Trim(), StringComparison.OrdinalIgnoreCase));
        if (lot is not null)
        {
            BoxNoHint = $"Đã đóng xong: thùng {lot.MinBoxNo} → {lot.MaxBoxNo} ({lot.CompletedBoxCount} thùng)";
        }
        else if (!string.IsNullOrWhiteSpace(LotText) && _lotSuggestionsModelKey == ModelText.Trim().ToUpperInvariant() && _lotSuggestionsModelKey.Length > 0)
        {
            BoxNoHint = "Lot này chưa có thùng nào đóng xong của Model đã nhập.";
        }
        else
        {
            BoxNoHint = string.Empty;
        }
    }

    [RelayCommand(CanExecute = nameof(CanAct))]
    private async Task FindAsync()
    {
        IsModelSuggestionsOpen = false;
        IsLotSuggestionsOpen = false;

        // AC2: 3 ô bắt buộc, Số thùng nguyên > 0.
        if (string.IsNullOrWhiteSpace(ModelText) || string.IsNullOrWhiteSpace(LotText))
        {
            SetStatus("Vui lòng nhập đủ Model và Lot.", isError: true);
            return;
        }

        if (!int.TryParse(BoxNoText.Trim(), out var boxNo) || boxNo <= 0)
        {
            SetStatus("Số thùng phải là số nguyên lớn hơn 0.", isError: true);
            return;
        }

        IsBusy = true;
        SetStatus("Đang tìm thùng...", isError: false);
        try
        {
            var found = await CallWithReprintAuthAsync(token => _apiClient.FindReprintBoxAsync(ModelText, LotText, boxNo, token));
            if (found is null)
            {
                return;
            }

            Preview = found;
            CopiesText = "1";
            SetStatus("Đã tìm thấy thùng — kiểm tra thông tin rồi bấm \"In\".", isError: false);
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            // AC5: 404 không tìm thấy / 409 thùng đang đóng dở — server đã trả câu báo rõ ràng.
            Preview = null;
            SetStatus(ToMessage(ex), isError: true);
        }
        finally
        {
            IsBusy = false;
        }
    }

    private bool CanPrint() => CanAct && Preview is not null;

    [RelayCommand(CanExecute = nameof(CanPrint))]
    private async Task PrintAsync()
    {
        var box = Preview;
        if (box is null)
        {
            return;
        }

        // AC8: số bản 1..5.
        if (!int.TryParse(CopiesText.Trim(), out var copies) || copies < 1 || copies > MaxCopies)
        {
            SetStatus($"Số bản phải từ 1 đến {MaxCopies}.", isError: true);
            return;
        }

        // AC12: kiểm tra phiên/quyền TRƯỚC khi in (tìm lại đúng thùng) — hết phiên thì đăng nhập lại, không in.
        IsBusy = true;
        try
        {
            var confirmed = await CallWithReprintAuthAsync(token => _apiClient.FindReprintBoxAsync(box.Model, box.Lot, box.BoxNo, token));
            if (confirmed is null)
            {
                return;
            }

            var printed = 0;
            try
            {
                for (; printed < copies; printed++)
                {
                    SetStatus($"Đang in bản {printed + 1}/{copies}...", isError: false);
                    await _printService.PrintAsync(confirmed.BoxId);
                }
            }
            catch (PackingLabelPrintException ex)
            {
                // AC11: báo lỗi, giữ nguyên thông tin; chỉ ghi log các bản đã gửi lệnh in thành công.
                SetStatus($"In lỗi: {ex.Message}" + (printed > 0 ? $" (đã in được {printed}/{copies} bản)" : string.Empty), isError: true);
                if (printed > 0)
                {
                    await TryRecordAsync(confirmed, printed);
                }

                return;
            }

            var recorded = await TryRecordAsync(confirmed, copies);
            if (recorded)
            {
                SetStatus($"✓ Đã gửi lệnh in lại {copies} bản tem thùng số {confirmed.BoxNo} (Model {confirmed.Model} / Lot {confirmed.Lot}).", isError: false);
            }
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

    /// <summary>AC10: ghi log sau khi in — lỗi ghi log không làm hỏng lần in (tem đã ra), chỉ báo để Tổ trưởng biết.</summary>
    private async Task<bool> TryRecordAsync(PackingReprintBoxDto box, int copies)
    {
        try
        {
            var body = new CreatePackingLabelReprintRequest
            {
                PackingBoxId = box.BoxId,
                WorkStationId = _options.WorkStationId,
                Copies = copies,
                Reason = string.IsNullOrWhiteSpace(Reason) ? null : Reason.Trim(),
            };
            var result = await CallWithReprintAuthAsync(token => _apiClient.RecordReprintAsync(body, token));
            if (result is null)
            {
                SetStatus($"Đã in {copies} bản nhưng CHƯA ghi được lịch sử in lại (chưa đăng nhập lại).", isError: true);
                return false;
            }

            box.ReprintCount = result.ReprintCount;
            Preview = null;
            Preview = box;
            return true;
        }
        catch (Exception ex) when (ex is ApiException or HttpRequestException or TaskCanceledException)
        {
            SetStatus($"Đã in {copies} bản nhưng chưa ghi được lịch sử in lại: {ToMessage(ex)}", isError: true);
            return false;
        }
    }

    /// <summary>
    /// Gọi API cần <c>PackingLabel.Reprint</c> bằng phiên Tổ trưởng dùng chung; chưa có phiên / 401 / 403 -> đăng nhập lại đúng quyền rồi
    /// thử 1 lần nữa. Trả <c>null</c> nếu người dùng hủy đăng nhập (đã đặt <see cref="StatusMessage"/>).
    /// </summary>
    private async Task<T?> CallWithReprintAuthAsync<T>(Func<string, Task<T>> call) where T : class
    {
        var token = CurrentToken;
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
            SetStatus("Cần đăng nhập Tổ trưởng có quyền in lại tem thùng (PackingLabel.Reprint) hoặc phiên đã hết hạn.", isError: true);
            return null;
        }

        // Giữ token vừa đăng nhập cho các lần gọi sau trên trang này (phiên dùng chung có thể là tài khoản không có quyền).
        _reprintAccessToken = retryToken;
        return await call(retryToken);
    }

    /// <summary>Token của lần đăng nhập lại đúng quyền trên trang này (nếu có), không thì phiên Tổ trưởng dùng chung.</summary>
    private string? CurrentToken => _reprintAccessToken ?? _sessionService.AccessToken;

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

    private static string PlanStatusText(PlanStatus status) => status switch
    {
        PlanStatus.Draft => "Nháp",
        PlanStatus.Running => "Đang chạy",
        PlanStatus.Paused => "Tạm dừng",
        PlanStatus.Completed => "Đã hoàn thành",
        PlanStatus.Cancelled => "Đã hủy",
        _ => status.ToString(),
    };

    private static string ToMessage(Exception ex) => ex switch
    {
        HttpRequestException http => NetworkErrorMessage.ForConnectionFailure(http),
        TaskCanceledException => NetworkErrorMessage.ForTimeout(),
        _ => ex.Message,
    };
}
