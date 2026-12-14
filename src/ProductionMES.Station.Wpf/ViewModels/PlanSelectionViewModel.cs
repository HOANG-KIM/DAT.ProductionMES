using System.Collections.ObjectModel;
using System.Net;
using System.Net.Http;
using System.Windows;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Http;
using ProductionMES.Station.Wpf.Services.LineStageSequences;
using ProductionMES.Station.Wpf.Services.Lines;
using ProductionMES.Station.Wpf.Services.ProductionPlanStages;
using ProductionMES.Station.Wpf.Services.QrLabels;
using ProductionMES.Station.Wpf.Services.Stages;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// ViewModel màn "Chọn kế hoạch" (US-05b). Combobox "Công đoạn" liệt kê MỌI công đoạn đã cấu hình trong trình tự
/// của Line (<see cref="ILineStageSequenceApiClient.GetByLineAsync"/>, US-03) — không giới hạn theo công đoạn vật
/// lý của trạm đang đứng, cho phép Tổ trưởng cấu hình kế hoạch cho công đoạn khác từ xa (AC1).
/// </summary>
/// <remarks>
/// Sửa lại 17/08/2026: bỏ dòng chữ hardcode cứng "Line 1 (theo trạm đang đăng nhập)" — <see cref="LineName"/>
/// tra tên Line thật của trạm (<see cref="StationOptions.LineId"/>) qua <see cref="ILineApiClient"/> (US-01),
/// nạp 1 lần lúc vào trang.
/// </remarks>
/// <remarks>
/// Sửa lại 17/08/2026 (đóng gap AC1): <c>StageId</c>/<c>StageName</c> (get-only, cố định theo trạm) đổi thành
/// <see cref="AvailableStages"/>/<see cref="SelectedStage"/> — nạp bằng cách join <see cref="LineStageSequenceDto"/>
/// (trình tự của Line, US-03) với danh mục Công đoạn (<see cref="IStageApiClient"/>, US-02) để lấy tên, giống hệt
/// cách <c>LineStageSequenceViewModel.MapToRows</c> đã làm. Mặc định chọn công đoạn vật lý của trạm
/// (<see cref="StationOptions.StageId"/>) nếu công đoạn đó có trong trình tự của Line, để giữ hành vi cũ.
/// </remarks>
public partial class PlanSelectionViewModel : ObservableObject
{
    private readonly IProductionPlanStageApiClient _apiClient;
    private readonly ILineApiClient _lineApiClient;
    private readonly ILineStageSequenceApiClient _lineStageSequenceApiClient;
    private readonly IStageApiClient _stageApiClient;
    private readonly IQrLabelTemplateApiClient _templateApiClient;
    private readonly int _lineId;
    private readonly int _defaultStageId;

    [ObservableProperty]
    private ObservableCollection<ProductionPlanStageSelectionDto> plans = new();

    [ObservableProperty]
    private ProductionPlanStageSelectionDto? selectedPlan;

    [ObservableProperty]
    private bool includeClosed;

    /// <summary>US-40 AC4: ô tìm kiếm — lọc ngay trên client theo Khách hàng / Model / Lot (xem <see cref="PlanSearchFilter"/>).</summary>
    [ObservableProperty]
    private string searchText = string.Empty;

    /// <summary>US-40 AC6: "Hiển thị X / Y kế hoạch" — X sau khi lọc tìm kiếm, Y = số kế hoạch đã nạp từ server.</summary>
    [ObservableProperty]
    private string planCountText = string.Empty;

    [ObservableProperty]
    private string statusMessage = string.Empty;

    [ObservableProperty]
    private bool isBusy;

    /// <summary>Tên Line thật của trạm — thay cho chữ hardcode "Line 1" trước đây.</summary>
    [ObservableProperty]
    private string lineName = string.Empty;

    /// <summary>Mọi công đoạn đã cấu hình trong trình tự của Line này (US-03), sắp theo SequenceNumber — nạp 1
    /// lần lúc vào trang (AC1: KHÔNG giới hạn theo công đoạn vật lý của trạm).</summary>
    [ObservableProperty]
    private ObservableCollection<StageDto> availableStages = new();

    /// <summary>Công đoạn đang chọn để xem/áp dụng kế hoạch — mặc định là công đoạn vật lý của trạm nếu có trong
    /// trình tự của Line, cho phép đổi sang công đoạn khác (AC1: cấu hình từ xa).</summary>
    [ObservableProperty]
    private StageDto? selectedStage;

    public PlanSelectionViewModel(
        IProductionPlanStageApiClient apiClient,
        ILineApiClient lineApiClient,
        ILineStageSequenceApiClient lineStageSequenceApiClient,
        IStageApiClient stageApiClient,
        IQrLabelTemplateApiClient templateApiClient,
        StationOptions options)
    {
        _apiClient = apiClient;
        _lineApiClient = lineApiClient;
        _lineStageSequenceApiClient = lineStageSequenceApiClient;
        _stageApiClient = stageApiClient;
        _templateApiClient = templateApiClient;
        _lineId = options.LineId;
        _defaultStageId = options.StageId;
    }

    /// <summary>US-29 AC8/AC9: thư viện template tem QR trạm thông điện (chỉ template đang dùng).</summary>
    [ObservableProperty]
    private ObservableCollection<TesterLabelTemplateDto> templates = new();

    /// <summary>
    /// Template chọn khi "Áp dụng" — BẮT BUỘC với công đoạn có trạm thông điện (server từ chối kèm thông báo nếu thiếu); công đoạn
    /// khác bỏ trống. Lựa chọn lưu trên server nên lần "Áp dụng" lại sau Tạm dừng không cần chọn lại.
    /// </summary>
    [ObservableProperty]
    private TesterLabelTemplateDto? selectedTemplate;

    /// <summary>Nạp danh sách template tem QR (US-29 AC9) — gọi 1 lần lúc vào trang; lỗi không chặn các chức năng khác.</summary>
    [RelayCommand]
    private async Task LoadTemplatesAsync()
    {
        try
        {
            var items = await _templateApiClient.GetActiveTemplatesAsync();
            Templates = new ObservableCollection<TesterLabelTemplateDto>(items);
        }
        catch (ApiException)
        {
            // Tổ trưởng chưa có quyền xem cấu hình tem QR -> danh sách trống; server vẫn kiểm tra khi Áp dụng.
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

    /// <summary>Nạp tên Line thật của trạm (bug hardcode "Line 1") — gọi 1 lần lúc vào trang.</summary>
    [RelayCommand]
    private async Task LoadLineInfoAsync()
    {
        try
        {
            var items = await _lineApiClient.GetAllAsync();
            LineName = items.FirstOrDefault(l => l.Id == _lineId)?.Name ?? $"#{_lineId}";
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

    /// <summary>Nạp danh sách công đoạn cho combobox (AC1) — join trình tự của Line (US-03) với danh mục Công
    /// đoạn (US-02) để lấy tên, giống hệt cách <c>LineStageSequenceViewModel.MapToRows</c> làm. Mặc định chọn
    /// công đoạn vật lý của trạm nếu có trong trình tự, nếu không thì chọn phần tử đầu tiên.</summary>
    [RelayCommand]
    private async Task LoadStagesAsync()
    {
        try
        {
            var sequence = await _lineStageSequenceApiClient.GetByLineAsync(_lineId);
            var catalog = await _stageApiClient.GetAllAsync();

            var stages = sequence
                .OrderBy(x => x.SequenceNumber)
                .Select(x => catalog.FirstOrDefault(s => s.Id == x.StageId)
                    ?? new StageDto { Id = x.StageId, Name = $"#{x.StageId}", IsActive = false })
                .ToList();

            AvailableStages = new ObservableCollection<StageDto>(stages);
            SelectedStage = AvailableStages.FirstOrDefault(s => s.Id == _defaultStageId) ?? AvailableStages.FirstOrDefault();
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

    [RelayCommand]
    private async Task LoadAsync()
    {
        if (SelectedStage is null)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = string.Empty;
        SelectedPlan = null;
        try
        {
            var items = await _apiClient.GetByLineAndStageAsync(_lineId, SelectedStage.Id, IncludeClosed);
            Plans = new ObservableCollection<ProductionPlanStageSelectionDto>(items);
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
    private async Task ApplyAsync()
    {
        if (SelectedPlan is null || SelectedStage is null)
        {
            return;
        }

        // US-39 AC10: cảnh báo mềm (không chặn cứng) khi công đoạn này chưa khai báo người vận hành.
        if (string.IsNullOrWhiteSpace(SelectedPlan.OperatorNames))
        {
            var proceed = MessageBox.Show(
                "Công đoạn này chưa khai báo người vận hành — các lượt scan sẽ lưu tên trống. Vào Cài đặt kế hoạch để nhập.\n\nTiếp tục áp dụng?",
                "Chưa khai báo người vận hành",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;
            if (!proceed)
            {
                return;
            }
        }

        // US-05b AC6: công đoạn đang chạy kế hoạch KHÁC -> hỏi xác nhận chuyển ngay tại trạm (danh sách đã có trạng thái,
        // không cần gọi server). Đồng ý thì server tự Tạm dừng kế hoạch đó và chạy kế hoạch này trong 1 lần lưu.
        // Duyệt Plans (danh sách gốc), không phải view đã lọc tìm kiếm, để không bỏ sót kế hoạch đang chạy bị ẩn.
        var selected = SelectedPlan;
        var stage = SelectedStage;
        var currentRunning = Plans.FirstOrDefault(p =>
            p.PlanStatus == PlanStatus.Running && p.ProductionPlanId != selected.ProductionPlanId);
        if (currentRunning is not null)
        {
            var confirmSwitch = MessageBox.Show(
                $"Công đoạn {stage.Name} đang chạy kế hoạch Lot {currentRunning.Lot} " +
                $"(đã chạy {currentRunning.RunCount}/{currentRunning.PlannedQuantity}).\n\n" +
                $"Áp dụng Lot {selected.Lot} sẽ chuyển Lot {currentRunning.Lot} sang Tạm dừng " +
                "(giữ nguyên tiến độ, có thể Áp dụng lại sau).\n\nTiếp tục?",
                "Chuyển kế hoạch",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question) == MessageBoxResult.Yes;
            if (!confirmSwitch)
            {
                return;
            }
        }

        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            await _apiClient.ApplyAsync(
                selected.ProductionPlanId, stage.Id, SelectedTemplate?.Id, pauseCurrentRunning: currentRunning is not null);
            StatusMessage = currentRunning is null
                ? $"✓ Đã áp dụng {selected.Lot} cho {stage.Name}."
                : $"✓ Đã chuyển {stage.Name} sang {selected.Lot} (Lot {currentRunning.Lot} đã Tạm dừng).";
            await LoadAsync();
        }
        catch (ApiException ex)
        {
            // Bị chặn (thiếu Revision/template, còn tem chờ dán, không có quyền Tạm dừng, hoặc danh sách cũ chưa thấy
            // kế hoạch đang chạy) -> server không đổi gì, kế hoạch cũ vẫn chạy. Tải lại để thấy trạng thái mới nhất và
            // giữ nguyên dòng đang chọn để Tổ trưởng bấm Áp dụng lại được ngay.
            MessageBox.Show(ex.Message, "Không thể áp dụng", MessageBoxButton.OK, MessageBoxImage.Warning);
            await LoadAsync();
            SelectedPlan = Plans.FirstOrDefault(p => p.ProductionPlanId == selected.ProductionPlanId);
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
    private async Task PauseAsync()
    {
        if (SelectedPlan is null || SelectedStage is null)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            await _apiClient.PauseAsync(SelectedPlan.ProductionPlanId, SelectedStage.Id);
            StatusMessage = $"✓ Đã tạm dừng {SelectedPlan.Lot}.";
            await LoadAsync();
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
    private async Task CloseAsync()
    {
        if (SelectedPlan is null)
        {
            return;
        }

        await CloseWithConfirmRetryAsync(SelectedPlan.ProductionPlanId, confirm: false);
    }

    private async Task CloseWithConfirmRetryAsync(int productionPlanId, bool confirm)
    {
        if (SelectedStage is null)
        {
            return;
        }

        IsBusy = true;
        StatusMessage = string.Empty;
        try
        {
            await _apiClient.CloseAsync(productionPlanId, SelectedStage.Id, confirm);
            StatusMessage = "✓ Đã đóng kế hoạch.";
            await LoadAsync();
        }
        catch (ApiException ex) when (ex.StatusCode == HttpStatusCode.Conflict && !confirm)
        {
            var proceed = MessageBox.Show(
                ex.Message + "\n\nXác nhận đóng sớm?",
                "Cần xác nhận",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning) == MessageBoxResult.Yes;

            if (proceed)
            {
                await CloseWithConfirmRetryAsync(productionPlanId, confirm: true);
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

    partial void OnIncludeClosedChanged(bool value) => _ = LoadAsync();

    /// <summary>US-40 AC4: gắn bộ lọc tìm kiếm vào view mặc định của danh sách mới (DataGrid bind cùng view này).
    /// Thứ tự (Running → Paused → mới nhất) do server sắp sẵn.</summary>
    partial void OnPlansChanged(ObservableCollection<ProductionPlanStageSelectionDto> value)
    {
        CollectionViewSource.GetDefaultView(value).Filter = item =>
            item is ProductionPlanStageSelectionDto p && PlanSearchFilter.Matches(SearchText, p.Customer, p.Model, p.Lot);
        UpdatePlanCountText();
    }

    partial void OnSearchTextChanged(string value)
    {
        CollectionViewSource.GetDefaultView(Plans).Refresh();
        UpdatePlanCountText();
    }

    private void UpdatePlanCountText()
    {
        var visible = CollectionViewSource.GetDefaultView(Plans).Cast<object>().Count();
        PlanCountText = $"Hiển thị {visible} / {Plans.Count} kế hoạch";
    }

    /// <summary>Đổi công đoạn (AC1) thì tự tải lại danh sách kế hoạch của (Line, công đoạn mới) — gọi sau khi
    /// <see cref="LoadStagesAsync"/> gán giá trị mặc định lần đầu, và mỗi khi người dùng chọn lại trên combobox.</summary>
    partial void OnSelectedStageChanged(StageDto? value) => _ = LoadAsync();
}
