using CommunityToolkit.Mvvm.ComponentModel;
using ProductionMES.Station.Wpf.Configuration;
using ProductionMES.Station.Wpf.Services.Tester;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>ViewModel cho Trang chủ (Main Screen) — hiển thị thông tin trạm; điều hướng xử lý ở code-behind (HomePage).</summary>
public partial class HomeViewModel : ObservableObject
{
    private readonly ITesterApiClient _testerApiClient;

    public string WorkStationName { get; }

    public string LineName { get; }

    public string StageName { get; }

    /// <summary>Trạm có máy thông điện (<c>UseArduino</c>, đọc từ server) — chỉ khi đó mới hiện tile "Canh tem QR" (US-31/AC6).</summary>
    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(HasLabelTiles))]
    private bool hasTesterMachine;

    public HomeViewModel(StationOptions options, ITesterApiClient testerApiClient)
    {
        _testerApiClient = testerApiClient;
        WorkStationName = options.WorkStationName;
        LineName = options.LineName;
        StageName = options.StageName;
        IsPackingStage = options.IsPackingStage;
    }

    /// <summary>Trạm Đóng thùng (cấu hình cục bộ <c>IsPackingStage</c>) — chỉ khi đó mới hiện tile "Canh tem thùng" (US-38/AC7).</summary>
    public bool IsPackingStage { get; }

    /// <summary>Hàng tile canh tem hiện khi trạm có ít nhất 1 loại tem để canh.</summary>
    public bool HasLabelTiles => HasTesterMachine || IsPackingStage;

    /// <summary>Đọc <c>UseArduino</c> của trạm; lỗi mạng/API -> giữ ẩn tile (không chặn các tile khác).</summary>
    public async Task RefreshTesterMachineAsync()
    {
        try
        {
            var state = await _testerApiClient.GetStationStateAsync();
            HasTesterMachine = state.UseArduino;
        }
        catch (Exception)
        {
            HasTesterMachine = false;
        }
    }
}
