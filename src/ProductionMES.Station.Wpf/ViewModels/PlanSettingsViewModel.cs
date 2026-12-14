using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.Globalization;
using System.Windows.Data;
using System.Net;
using System.Net.Http;
using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.LineStageSequences;
using ProductionMES.Station.Wpf.Services.Lines;
using ProductionMES.Station.Wpf.Services.ProductionPlans;
using ProductionMES.Station.Wpf.Services.Reports;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// ViewModel màn "Cài đặt kế hoạch sản xuất" (US-05). Không tự khoá trước các trường Khách hàng/Model/Lot/
/// Revision khi kế hoạch đã có scan (AC6) — vì <see cref="ProductionPlanDto"/> không mang cờ đó — mà dựa vào
/// chính lỗi 409 server trả về (kèm giải thích rõ) để báo cho Tổ trưởng, đúng nguồn sự thật duy nhất là
/// <c>ProductionPlanService.UpdateAsync</c>. Tương tự AC5 (xác nhận sửa Số lượng/Takt time khi đang chạy dở):
/// lưu thử với <c>Confirm=false</c> trước, nếu server từ chối (409) thì hỏi lại rồi gửi lại với <c>Confirm=true</c>.
/// </summary>
/// <remarks>
/// Sửa lại 17/08/2026 (US-03): đã bỏ hẳn khu vực "Công đoạn của kế hoạch" — trình tự công đoạn không còn là cấu
/// hình riêng theo từng kế hoạch mà là cấu hình của Line, thiết lập 1 lần, dùng chung cho mọi kế hoạch chạy trên
/// Line đó. Xem màn hình mới <c>LineStageSequencePage</c>/<c>LineStageSequenceViewModel</c>.
/// </remarks>
/// <remarks>
/// Sửa lại 17/08/2026 (US-05 AC1a/AC1b/AC1c): ô "Line áp dụng" đổi từ gõ tay số Id sang chọn theo tên qua
/// <see cref="SelectedLine"/> (combobox), theo đúng cách <c>LineStageSequenceViewModel</c> đã làm với Công đoạn.
/// <see cref="LineId"/> vẫn giữ lại làm giá trị nội bộ gửi API (không đổi payload) — được đồng bộ tự động mỗi khi
/// <see cref="SelectedLine"/> đổi. Không cho đổi Line khi đang sửa kế hoạch cũ (<c>UpdateProductionPlanRequest</c>
/// không có trường LineId — server không hỗ trợ đổi Line sau khi tạo), combobox bị khoá (<see cref="CanEditLine"/>)
/// trong trường hợp này nhưng vẫn hiển thị đúng tên Line hiện tại.
/// </remarks>
/// <remarks>
/// Sửa lại 17/08/2026 (US-05 AC1d/AC1e): "Thời gian bắt đầu" tách thành 2 ô nhập độc lập —
/// <see cref="StartDate"/> (DatePicker, chỉ Ngày) và <see cref="StartTimeOfDay"/> (TextBox, chuỗi "HH:mm") — ghép
/// lại thành <c>DateTime</c> đầy đủ chỉ lúc Lưu (<see cref="TryParseStartTime"/>), không giữ property
/// <c>StartTime</c> trung gian để tránh nhầm lẫn giữa giá trị đang gõ dở và giá trị đã ghép hợp lệ. "Takt time"
/// đổi từ nhập số giây thô sang <see cref="TaktTimeDisplay"/> (chuỗi "m:ss") — <see cref="TaktTimeSeconds"/> vẫn
/// giữ làm giá trị gửi API, tự đồng bộ 1 chiều khi gõ hợp lệ (<see cref="OnTaktTimeDisplayChanged"/>) để
/// <see cref="StandardQuantityPerHour"/> cập nhật ngay (AC3), nhưng giá trị AUTHORITATIVE thật sự gửi API luôn
/// được parse lại từ đầu lúc Lưu (<see cref="TaktTimeFormat.TryParse"/>) — nhập sai định dạng thì từ chối lưu qua
/// <see cref="StatusMessage"/>, không tự sửa ngầm (theo đúng yêu cầu AC1e).
/// </remarks>
public partial class PlanSettingsViewModel : ObservableObject
{
    private readonly IProductionPlanApiClient _apiClient;
    private readonly ILineApiClient _lineApiClient;
    private readonly ILotReportApiClient _lotReportApiClient;
    private readonly ILineStageSequenceApiClient _lineStageSequenceApiClient;

    /// <summary>US-39: công đoạn cố định của trạm (<see cref="StationOptions.StageId"/>) — chỉ đọc/ghi người vận hành của công đoạn này.</summary>
    private readonly int _stageId;

    /// <summary>Cache trình tự công đoạn theo Line (US-39 AC3/AC12) — để biết công đoạn của trạm có thuộc Line đang chọn không.</summary>
    private readonly Dictionary<int, HashSet<int>> _lineStageIdsCache = new();

    [ObservableProperty]
    private ObservableCollection<ProductionPlanDto> plans = new();

    [ObservableProperty]
    private ProductionPlanDto? selectedPlan;

    /// <summary>US-40 AC4: ô tìm kiếm — lọc ngay trên client theo Khách hàng / Model / Lot (xem <see cref="PlanSearchFilter"/>).</summary>
    [ObservableProperty]
    private string searchText = string.Empty;

    /// <summary>US-40 AC1: mặc định server ẩn kế hoạch đã Hoàn thành/Đã đóng tại công đoạn của trạm; bật để xem lại.</summary>
    [ObservableProperty]
    private bool includeClosed;

    /// <summary>US-40 AC6: "Hiển thị X / Y kế hoạch" — X sau khi lọc tìm kiếm, Y = số kế hoạch đã nạp từ server.</summary>
    [ObservableProperty]
    private string planCountText = string.Empty;

    /// <summary>US-40: trạm có cấu hình công đoạn (<see cref="StationOptions.StageId"/>) thì mới có trạng thái để lọc/hiển thị.</summary>
    public bool HasStationStage => _stageId > 0;

    [ObservableProperty]
    private string formTitle = "Tạo kế hoạch mới";

    [ObservableProperty]
    private int? editingId;

    /// <summary>Giá trị Line thật sự gửi lên API — đồng bộ tự động theo <see cref="SelectedLine"/>, không còn bind trực tiếp lên UI (AC1a).</summary>
    [ObservableProperty]
    private int lineId;

    /// <summary>Toàn bộ danh mục Line (kể cả đã vô hiệu hóa) — nạp 1 lần lúc vào trang, dùng làm nguồn tra cứu tên cho AC1b/AC1c.</summary>
    [ObservableProperty]
    private ObservableCollection<LineDto> allLines = new();

    /// <summary>Danh sách hiển thị trong combobox chọn Line (AC1a) — chỉ gồm Line đang hoạt động, cộng thêm Line
    /// đang gán cho <see cref="SelectedPlan"/> hiện tại dù đã vô hiệu hóa (AC1b), tính lại mỗi khi <see cref="AllLines"/>
    /// hoặc <see cref="SelectedPlan"/> đổi.</summary>
    [ObservableProperty]
    private ObservableCollection<LineDto> availableLines = new();

    /// <summary>Line đang chọn trong combobox (AC1a) — thay cho việc gõ tay <see cref="LineId"/> trước đây.</summary>
    [ObservableProperty]
    private LineDto? selectedLine;

    /// <summary>Chỉ cho chọn/đổi Line khi đang tạo kế hoạch mới — kế hoạch đã tồn tại không cho đổi Line (server không hỗ trợ, xem class remarks).</summary>
    public bool CanEditLine => EditingId is null;

    partial void OnEditingIdChanged(int? value) => OnPropertyChanged(nameof(CanEditLine));

    partial void OnSelectedLineChanged(LineDto? value)
    {
        LineId = value?.Id ?? default;
        _ = RefreshOperatorNamesApplicabilityAsync(value?.Id);
    }

    /// <summary>Nhãn ô nhập người vận hành, ghi rõ công đoạn của trạm (US-39 AC2).</summary>
    public string OperatorNamesLabel =>
        string.IsNullOrWhiteSpace(_stageName)
            ? "Người vận hành (phân tách bằng dấu phẩy)"
            : $"Người vận hành — công đoạn {_stageName} (phân tách bằng dấu phẩy)";

    /// <summary>
    /// US-39 AC3/AC12: false khi công đoạn của trạm KHÔNG thuộc trình tự công đoạn của Line đang chọn — ô người vận hành bị
    /// vô hiệu hóa (server cũng từ chối nếu vẫn gửi tên). Mặc định true (kể cả khi chưa tải được trình tự — server validate lại).
    /// </summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(OperatorNamesNote))]
    private bool isOperatorNamesEnabled = true;

    public string OperatorNamesNote => IsOperatorNamesEnabled
        ? string.Empty
        : "Công đoạn của trạm này không thuộc Line đã chọn — người vận hành sẽ được khai báo tại trạm của từng công đoạn.";

    private async Task RefreshOperatorNamesApplicabilityAsync(int? lineId)
    {
        if (lineId is null || _stageId <= 0)
        {
            IsOperatorNamesEnabled = true;
            return;
        }

        try
        {
            if (!_lineStageIdsCache.TryGetValue(lineId.Value, out var stageIds))
            {
                var sequence = await _lineStageSequenceApiClient.GetByLineAsync(lineId.Value);
                stageIds = sequence.Select(x => x.StageId).ToHashSet();
                _lineStageIdsCache[lineId.Value] = stageIds;
            }

            // Bỏ qua kết quả trễ nếu người dùng đã chọn Line khác trong lúc chờ.
            if (SelectedLine?.Id == lineId)
            {
                IsOperatorNamesEnabled = stageIds.Contains(_stageId);
            }
        }
        catch (ApiException)
        {
            IsOperatorNamesEnabled = true; // không chặn nhập liệu vì lỗi tải trình tự — server vẫn validate (AC12)
        }
        catch (HttpRequestException)
        {
            IsOperatorNamesEnabled = true;
        }
        catch (TaskCanceledException)
        {
            IsOperatorNamesEnabled = true;
        }
    }

    [ObservableProperty]
    private string customer = string.Empty;

    [ObservableProperty]
    private string model = string.Empty;

    [ObservableProperty]
    private string lot = string.Empty;

    [ObservableProperty]
    private string revision = string.Empty;

    [ObservableProperty]
    private int plannedQuantity;

    /// <summary>Giá trị giây gửi API — nguồn xác thực thật sự chỉ được cập nhật lúc Lưu (đã parse hợp lệ từ
    /// <see cref="TaktTimeDisplay"/>); trong lúc gõ dở được đồng bộ tạm ngay khi hợp lệ (<see cref="OnTaktTimeDisplayChanged"/>)
    /// chỉ để <see cref="StandardQuantityPerHour"/> cập nhật realtime (AC3).</summary>
    [ObservableProperty]
    private decimal taktTimeSeconds;

    /// <summary>Chuỗi hiển thị/nhập Takt time dạng "m:ss" (US-05 AC1e) — thay cho nhập số giây thô.</summary>
    [ObservableProperty]
    private string taktTimeDisplay = "0:00";

    partial void OnTaktTimeDisplayChanged(string value)
    {
        // Chỉ đồng bộ tạm khi hợp lệ để preview StandardQuantityPerHour cập nhật realtime (AC3); giá trị gửi API
        // thật sự luôn được parse lại từ đầu lúc Lưu (TryParseTaktTime) — không dựa vào giá trị tạm này.
        if (TaktTimeFormat.TryParse(value, out var seconds, out _))
        {
            TaktTimeSeconds = seconds;
        }
    }

    /// <summary>US-30/AC3: true khi Model đang nhập chưa từng có takt time ghi nhớ — hiện cảnh báo "Model mới — nhập takt time".</summary>
    [ObservableProperty]
    private bool isModelTaktNew;

    /// <summary>Model đã tra cứu takt gần nhất (đã trim/upper) — chỉ tra lại + tự điền khi Model THỰC SỰ đổi, để mở
    /// kế hoạch cũ rồi focus/blur ô Model không ghi đè takt time của kế hoạch đó.</summary>
    private string _lastTaktLookupModel = string.Empty;

    private static string NormalizeModel(string? model) => (model ?? string.Empty).Trim().ToUpperInvariant();

    /// <summary>
    /// US-30/AC2-AC3: gọi khi rời ô Model (LostFocus). Model đã có takt ghi nhớ -> tự điền ô Takt time (vẫn sửa
    /// được); chưa có -> để trống (0:00), bật cảnh báo, vẫn bắt buộc nhập &gt; 0 mới lưu được (validator server).
    /// Lỗi mạng KHÔNG chặn nhập liệu.
    /// </summary>
    [RelayCommand]
    private async Task LoadModelTaktTimeAsync()
    {
        var normalized = NormalizeModel(Model);
        if (normalized.Length == 0)
        {
            IsModelTaktNew = false;
            _lastTaktLookupModel = string.Empty;
            return;
        }

        if (normalized == _lastTaktLookupModel)
        {
            return;
        }

        try
        {
            var remembered = await _apiClient.GetModelTaktTimeAsync(Model.Trim());
            _lastTaktLookupModel = normalized;
            if (remembered is null)
            {
                IsModelTaktNew = true;
                TaktTimeSeconds = 0;
                TaktTimeDisplay = TaktTimeFormat.ToDisplay(0);
                return;
            }

            IsModelTaktNew = false;
            TaktTimeSeconds = remembered.TaktTimeSeconds;
            TaktTimeDisplay = TaktTimeFormat.ToDisplay(remembered.TaktTimeSeconds);
        }
        catch (ApiException)
        {
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
    }

    /// <summary>Ô chọn Ngày bắt đầu (US-05 AC1d) — ghép với <see cref="StartTimeOfDay"/> thành DateTime đầy đủ lúc Lưu.</summary>
    [ObservableProperty]
    private DateTime? startDate = DateTime.Today;

    /// <summary>Ô nhập Giờ:Phút bắt đầu, định dạng 24h "HH:mm" (US-05 AC1d).</summary>
    [ObservableProperty]
    private string startTimeOfDay = "00:00";

    [ObservableProperty]
    private string operatorNames = string.Empty;

    /// <summary>
    /// US-05 AC7 (=US-21a AC1) — "Tổng số lượng Lot", nhập tay, dùng chung 1 nguồn duy nhất cho mọi kế hoạch cùng
    /// Lot. <c>null</c> = chưa nhập/chưa xác định. Tự động điền lại khi gõ/chọn 1 Lot đã tồn tại (AC2/AC9, xem
    /// <see cref="LoadLotInfoAsync"/>) — vẫn sửa được tự do.
    /// </summary>
    [ObservableProperty]
    private int? lotTotalQuantity;

    /// <summary>AC7: true khi Lot đang gõ HOÀN TOÀN MỚI (chưa từng có kế hoạch nào trước đó) — hiển thị hint bắt buộc nhập <see cref="LotTotalQuantity"/>.</summary>
    [ObservableProperty]
    private bool isLotNew;

    /// <summary>AC9: breakdown "đã chạy OK theo từng (Line, Công đoạn)" của Lot đang gõ/chọn — rỗng nếu Lot mới hoặc chưa tra cứu.</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLotBreakdownRows))]
    private ObservableCollection<LotStageRowDto> lotBreakdownRows = new();

    public bool HasLotBreakdownRows => LotBreakdownRows.Count > 0;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    /// <summary>Sản lượng chuẩn/giờ = 3600 / Takt time (FR-06) — chỉ để hiển thị ngay khi nhập, giá trị thật do server tính lúc lưu.</summary>
    public decimal StandardQuantityPerHour => TaktTimeSeconds > 0 ? Math.Round(3600m / TaktTimeSeconds, 2) : 0;

    partial void OnTaktTimeSecondsChanged(decimal value) => OnPropertyChanged(nameof(StandardQuantityPerHour));

    private readonly int _defaultLineId;
    private readonly string _stageName;

    public PlanSettingsViewModel(
        IProductionPlanApiClient apiClient, ILineApiClient lineApiClient, ILotReportApiClient lotReportApiClient,
        ILineStageSequenceApiClient lineStageSequenceApiClient, StationOptions options)
    {
        _apiClient = apiClient;
        _lineApiClient = lineApiClient;
        _lotReportApiClient = lotReportApiClient;
        _lineStageSequenceApiClient = lineStageSequenceApiClient;
        _defaultLineId = options.LineId;
        _stageId = options.StageId;
        _stageName = options.StageName;
        LineId = options.LineId;
    }

    /// <summary>Nạp danh mục Line (US-01) cho combobox "Line áp dụng" (AC1a) — gọi 1 lần lúc vào trang. KHÔNG lọc
    /// theo <c>IsActive</c> ở đây (AC1b) — việc lọc chỉ áp dụng khi tính <see cref="AvailableLines"/>.</summary>
    [RelayCommand]
    private async Task LoadLinesAsync()
    {
        StatusMessage = string.Empty;
        try
        {
            var items = await _lineApiClient.GetAllAsync();
            AllLines = new ObservableCollection<LineDto>(items);
            RecomputeAvailableLines();

            if (EditingId is not null && SelectedPlan is not null)
            {
                SelectedLine = AllLines.FirstOrDefault(l => l.Id == SelectedPlan.LineId);
            }
            else if (SelectedLine is null)
            {
                // Mặc định chọn sẵn Line của trạm đang đăng nhập khi vào trang lần đầu (giữ hành vi cũ trước AC1a,
                // lúc đó LineId luôn khởi tạo = options.LineId).
                SelectedLine = AllLines.FirstOrDefault(l => l.Id == _defaultLineId);
            }
        }
        catch (ApiException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (HttpRequestException ex)
        {
            StatusMessage = NetworkErrorMessage.ForConnectionFailure(ex);
        }
        catch (TaskCanceledException)
        {
            StatusMessage = NetworkErrorMessage.ForTimeout();
        }
    }

    /// <summary>Tính lại danh sách hiển thị trong combobox (AC1a): chỉ Line đang hoạt động, cộng thêm Line đang
    /// gán cho <see cref="SelectedPlan"/> hiện tại dù đã vô hiệu hóa (AC1b) để không mất tên hiển thị.</summary>
    private void RecomputeAvailableLines()
    {
        var currentPlanLineId = SelectedPlan?.LineId;
        var items = AllLines
            .Where(l => l.IsActive || l.Id == currentPlanLineId)
            .OrderBy(l => l.Name);
        AvailableLines = new ObservableCollection<LineDto>(items);
    }

    /// <summary>US-40 AC4: gắn bộ lọc tìm kiếm vào view mặc định của danh sách mới (DataGrid bind cùng view này).</summary>
    partial void OnPlansChanged(ObservableCollection<ProductionPlanDto>? oldValue, ObservableCollection<ProductionPlanDto> newValue)
    {
        if (oldValue is not null)
        {
            oldValue.CollectionChanged -= OnPlansCollectionChanged;
        }

        newValue.CollectionChanged += OnPlansCollectionChanged;
        CollectionViewSource.GetDefaultView(newValue).Filter = item =>
            item is ProductionPlanDto p && PlanSearchFilter.Matches(SearchText, p.Customer, p.Model, p.Lot);
        UpdatePlanCountText();
    }

    private void OnPlansCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => UpdatePlanCountText();

    partial void OnSearchTextChanged(string value)
    {
        CollectionViewSource.GetDefaultView(Plans).Refresh();
        UpdatePlanCountText();
    }

    partial void OnIncludeClosedChanged(bool value) => _ = LoadAsync();

    private void UpdatePlanCountText()
    {
        var visible = CollectionViewSource.GetDefaultView(Plans).Cast<object>().Count();
        PlanCountText = $"Hiển thị {visible} / {Plans.Count} kế hoạch";
    }

    [RelayCommand]
    private async Task LoadAsync()
    {
        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            // US-39 AC2: kèm stageId của trạm để mỗi kế hoạch mang người vận hành của ĐÚNG công đoạn này.
            // US-40: server đã lọc (ẩn kế hoạch đã kết thúc tại công đoạn trạm) và sắp xếp (Running → Paused → mới nhất).
            var items = await _apiClient.GetAllAsync(_stageId > 0 ? _stageId : null, IncludeClosed);
            Plans = new ObservableCollection<ProductionPlanDto>(items);
        }
        catch (ApiException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (HttpRequestException ex)
        {
            StatusMessage = NetworkErrorMessage.ForConnectionFailure(ex);
        }
        catch (TaskCanceledException)
        {
            StatusMessage = NetworkErrorMessage.ForTimeout();
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void New()
    {
        SelectedPlan = null;
        EditingId = null;
        FormTitle = "Tạo kế hoạch mới";
        SelectedLine = null;
        RecomputeAvailableLines();
        Customer = string.Empty;
        Model = string.Empty;
        Lot = string.Empty;
        Revision = string.Empty;
        PlannedQuantity = 0;
        TaktTimeSeconds = 0;
        TaktTimeDisplay = "0:00";
        IsModelTaktNew = false;
        _lastTaktLookupModel = string.Empty;
        StartDate = DateTime.Today;
        StartTimeOfDay = "00:00";
        OperatorNames = string.Empty;
        LotTotalQuantity = null;
        IsLotNew = false;
        LotBreakdownRows = new ObservableCollection<LotStageRowDto>();
        StatusMessage = string.Empty;
    }

    partial void OnSelectedPlanChanged(ProductionPlanDto? value)
    {
        if (value is null)
        {
            return;
        }

        EditingId = value.Id;
        FormTitle = $"Sửa kế hoạch: {value.Lot}";
        LineId = value.LineId;
        RecomputeAvailableLines();
        SelectedLine = AllLines.FirstOrDefault(l => l.Id == value.LineId);
        Customer = value.Customer;
        Model = value.Model;
        Lot = value.Lot;
        Revision = value.Revision ?? string.Empty;
        PlannedQuantity = value.PlannedQuantity;
        TaktTimeSeconds = value.TaktTimeSeconds;
        TaktTimeDisplay = TaktTimeFormat.ToDisplay(value.TaktTimeSeconds);
        IsModelTaktNew = false;
        _lastTaktLookupModel = NormalizeModel(value.Model);
        StartDate = value.StartTime.Date;
        StartTimeOfDay = value.StartTime.ToString("HH:mm", CultureInfo.InvariantCulture);
        OperatorNames = value.OperatorNames;
        // AC2 (US-21a): hiển thị lại tự động "Tổng số lượng Lot" hiện có của kế hoạch đang mở để sửa.
        LotTotalQuantity = value.LotTotalQuantity;
        IsLotNew = false;
        _ = LoadLotInfoAsync();
        StatusMessage = string.Empty;
    }

    /// <summary>
    /// US-05 AC9 (=US-21a AC4/AC9): gọi khi Tổ trưởng rời khỏi ô "Lot" (LostFocus) hoặc khi mở kế hoạch cũ để
    /// sửa — tra cứu Lot qua báo cáo Lot-centric (tái dùng <c>GET api/v1/reports/lots/{lot}</c>, KHÔNG gọi API
    /// mới): Lot chưa từng tồn tại (404) -> <see cref="IsLotNew"/> = true (bắt buộc nhập AC7); Lot đã tồn tại ->
    /// điền lại "Tổng số lượng Lot" hiện có (AC2, không ép nhập lại) + breakdown đã chạy OK (AC9). Lỗi mạng/server
    /// tạm thời KHÔNG chặn nhập liệu (cùng idiom gợi ý lý do NG, US-18 AC4) — chỉ bỏ qua âm thầm.
    /// </summary>
    [RelayCommand]
    private async Task LoadLotInfoAsync()
    {
        var lotCode = Lot?.Trim();
        LotBreakdownRows = new ObservableCollection<LotStageRowDto>();

        if (string.IsNullOrWhiteSpace(lotCode))
        {
            IsLotNew = false;
            return;
        }

        try
        {
            var summary = await _lotReportApiClient.GetSummaryAsync(lotCode);
            if (summary is null)
            {
                // AC7: Lot hoàn toàn mới -> bắt buộc nhập "Tổng số lượng Lot".
                IsLotNew = true;
                return;
            }

            IsLotNew = false;
            LotTotalQuantity = summary.LotTotalQuantity;
            LotBreakdownRows = new ObservableCollection<LotStageRowDto>(summary.Rows);
        }
        catch (ApiException)
        {
            // Không chặn nhập liệu vì lỗi tải gợi ý — Tổ trưởng vẫn có thể tự nhập/lưu, server vẫn validate lại.
        }
        catch (HttpRequestException)
        {
        }
        catch (TaskCanceledException)
        {
        }
    }

    /// <summary>Parse <see cref="StartDate"/> + <see cref="StartTimeOfDay"/> thành DateTime đầy đủ (US-05 AC1d) —
    /// gọi lúc Lưu, KHÔNG tự sửa ngầm nếu Giờ:Phút nhập sai định dạng.</summary>
    private bool TryParseStartTime(out DateTime value, out string? error)
    {
        value = default;
        error = null;

        if (StartDate is null)
        {
            error = "Vui lòng chọn Ngày bắt đầu.";
            return false;
        }

        if (!DateTime.TryParseExact(StartTimeOfDay?.Trim(), "HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out var timeOfDay))
        {
            error = "Giờ bắt đầu không hợp lệ, nhập theo định dạng HH:mm (24h), ví dụ \"07:30\".";
            return false;
        }

        value = StartDate.Value.Date + timeOfDay.TimeOfDay;
        return true;
    }

    [RelayCommand]
    private async Task SaveAsync()
    {
        StatusMessage = string.Empty;

        // Validate format Takt time (AC1e) và Thời gian bắt đầu (AC1d) TRƯỚC khi gọi API — nhập sai thì từ chối
        // lưu, báo lỗi rõ ràng qua StatusMessage, không tự sửa ngầm giá trị.
        if (!TaktTimeFormat.TryParse(TaktTimeDisplay, out var taktTimeSecondsValue, out var taktTimeError))
        {
            StatusMessage = taktTimeError!;
            return;
        }

        if (!TryParseStartTime(out var startTimeValue, out var startTimeError))
        {
            StatusMessage = startTimeError!;
            return;
        }

        // US-32 AC1: Revision bắt buộc — chặn sớm phía client, server vẫn validate lại.
        if (string.IsNullOrWhiteSpace(Revision))
        {
            StatusMessage = "Vui lòng nhập Revision (bắt buộc).";
            return;
        }

        // US-39 AC3: người vận hành bắt buộc khi công đoạn của trạm thuộc trình tự của Line đã chọn.
        if (IsOperatorNamesEnabled && _stageId > 0 && string.IsNullOrWhiteSpace(OperatorNames))
        {
            StatusMessage = "Vui lòng nhập Người vận hành (bắt buộc).";
            return;
        }

        // US-05 AC7 (=US-21a AC1): chặn sớm phía client khi Lot HOÀN TOÀN MỚI (IsLotNew — cập nhật qua
        // LoadLotInfoAsync, LostFocus ô Lot) mà chưa nhập "Tổng số lượng Lot" — tránh gọi API rồi hiện nhầm popup
        // "Xác nhận lưu thay đổi?" (dành cho AC8 soft-confirm, KHÔNG áp dụng cho rule bắt buộc này — AC7 không có
        // đường Confirm để bỏ qua). Server vẫn validate lại (409) nếu IsLotNew chưa kịp cập nhật (vd Lưu ngay sau
        // khi gõ Lot mà chưa rời ô).
        if (IsLotNew && LotTotalQuantity is null)
        {
            StatusMessage = $"Lot \"{Lot}\" hoàn toàn mới — bắt buộc nhập \"Tổng số lượng Lot\" trước khi lưu kế hoạch.";
            return;
        }

        TaktTimeSeconds = taktTimeSecondsValue;

        IsBusy = true;
        try
        {
            if (EditingId is null)
            {
                await CreateWithConfirmRetryAsync(taktTimeSecondsValue, startTimeValue, confirm: false);
            }
            else
            {
                await UpdateWithConfirmRetryAsync(EditingId.Value, taktTimeSecondsValue, startTimeValue, confirm: false);
            }
        }
        catch (ApiException ex)
        {
            StatusMessage = ex.Message;
        }
        catch (HttpRequestException ex)
        {
            StatusMessage = NetworkErrorMessage.ForConnectionFailure(ex);
        }
        catch (TaskCanceledException)
        {
            StatusMessage = NetworkErrorMessage.ForTimeout();
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    /// US-05 AC7/AC8 (=US-21a AC1/AC3): tạo kế hoạch mới, kèm "Tổng số lượng Lot" — server có thể từ chối 409 khi
    /// (a) Lot hoàn toàn mới mà thiếu <see cref="LotTotalQuantity"/> (AC7 — KHÔNG có đường Confirm để bỏ qua,
    /// chỉ có thể sửa bằng cách nhập giá trị), hoặc (b) Lot đã tồn tại nhưng giảm "Tổng số lượng Lot" xuống dưới
    /// thực tế đã chạy (AC8 — soft-confirm, cùng UX 409-retry đã có ở <see cref="UpdateWithConfirmRetryAsync"/>).
    /// </summary>
    private async Task CreateWithConfirmRetryAsync(decimal taktTimeSecondsValue, DateTime startTimeValue, bool confirm)
    {
        var request = new CreateProductionPlanRequest
        {
            LineId = LineId,
            Customer = Customer,
            Model = Model,
            Lot = Lot,
            Revision = Revision.Trim(),
            PlannedQuantity = PlannedQuantity,
            TaktTimeSeconds = taktTimeSecondsValue,
            StartTime = startTimeValue,
            // US-39: chỉ ghi người vận hành cho công đoạn của trạm; ô bị vô hiệu hóa (AC3) -> gửi rỗng.
            OperatorNames = IsOperatorNamesEnabled ? OperatorNames.Trim() : string.Empty,
            StageId = _stageId > 0 ? _stageId : null,
            LotTotalQuantity = LotTotalQuantity,
            Confirm = confirm,
        };

        try
        {
            var created = await _apiClient.CreateAsync(request);
            Plans.Insert(0, created); // US-40: kế hoạch vừa tạo hiện ngay đầu danh sách (danh sách sắp mới nhất trước).
            StatusMessage = $"✓ Đã tạo kế hoạch {created.Lot}.";
            New();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict && !confirm)
        {
            var proceed = MessageBox.Show(
                ex.Message + "\n\nXác nhận lưu thay đổi?",
                "Cần xác nhận",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;

            if (proceed)
            {
                await CreateWithConfirmRetryAsync(taktTimeSecondsValue, startTimeValue, confirm: true);
            }
        }
    }

    private async Task UpdateWithConfirmRetryAsync(int id, decimal taktTimeSecondsValue, DateTime startTimeValue, bool confirm)
    {
        var request = new UpdateProductionPlanRequest
        {
            Customer = Customer,
            Model = Model,
            Lot = Lot,
            Revision = Revision.Trim(),
            PlannedQuantity = PlannedQuantity,
            TaktTimeSeconds = taktTimeSecondsValue,
            StartTime = startTimeValue,
            OperatorNames = IsOperatorNamesEnabled ? OperatorNames.Trim() : string.Empty,
            StageId = _stageId > 0 ? _stageId : null,
            LotTotalQuantity = LotTotalQuantity,
            Confirm = confirm,
        };

        try
        {
            var updated = await _apiClient.UpdateAsync(id, request);
            var index = Plans.ToList().FindIndex(p => p.Id == id);
            if (index >= 0)
            {
                Plans[index] = updated;
            }

            StatusMessage = $"✓ Đã lưu kế hoạch {updated.Lot}.";
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict && !confirm)
        {
            var proceed = MessageBox.Show(
                ex.Message + "\n\nXác nhận lưu thay đổi?",
                "Cần xác nhận",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;

            if (proceed)
            {
                await UpdateWithConfirmRetryAsync(id, taktTimeSecondsValue, startTimeValue, confirm: true);
            }
        }
    }
}
