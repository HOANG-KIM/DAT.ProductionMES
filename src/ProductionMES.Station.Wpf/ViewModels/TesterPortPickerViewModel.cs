using System.Collections.ObjectModel;
using System.IO;
using System.Text.Json;
using System.Text.Json.Nodes;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ProductionMES.Station.Tester;
using ProductionMES.Station.Tester.Serial;
using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// US-43: chọn cổng COM máy thông điện ngay trên Trang chủ (MainWindow) — trạm cắm sẵn nhiều máy (ESP32, bộ chuyển đổi Arduino...),
/// đổi máy chỉ cần chọn cổng rồi Áp dụng: đổi NGAY qua <see cref="TesterStationController.ChangePort"/> (không khởi động lại App),
/// chặn khi trạm đang giữ kết quả, rồi ghi <c>Tester.PortName</c> xuống file để mở lại App vẫn dùng cổng này.
/// Đăng nhập Tổ trưởng trước khi Áp dụng do <c>HomePage</c> kiểm tra (cùng cách các tile khác).
/// </summary>
public partial class TesterPortPickerViewModel : ObservableObject
{
    private readonly TesterStationController _tester;
    private readonly TesterOptions _testerOptions;

    /// <summary>Cổng đang có + cổng đã đặt tên (<c>Tester.Ports</c>) + cổng đang dùng.</summary>
    [ObservableProperty]
    private ObservableCollection<TesterPortEntry> ports = new();

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(IsSelectionChanged))]
    private TesterPortEntry? selectedPort;

    /// <summary>Cổng đang dùng, vd "COM10 — Máy thương mại 256 pin".</summary>
    [ObservableProperty]
    private string currentPortText = string.Empty;

    [ObservableProperty]
    private string message = string.Empty;

    public TesterPortPickerViewModel(TesterStationController tester, TesterOptions testerOptions)
    {
        _tester = tester;
        _testerOptions = testerOptions;
        Refresh();
    }

    /// <summary>Đã chọn cổng khác cổng đang dùng — chỉ khi đó nút Áp dụng mới cần bấm.</summary>
    public bool IsSelectionChanged => SelectedPort is { } p && !string.Equals(p.Port, _tester.PortName, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Nạp lại danh sách cổng (gọi khi mở Trang chủ và mỗi lần mở danh sách — cắm/rút board xong không cần bấm gì thêm). Cập nhật tại
    /// chỗ (không thay collection) để danh sách đang mở không bị đóng; giữ cổng người dùng vừa chọn nếu còn, không thì chọn cổng đang dùng.
    /// </summary>
    [RelayCommand]
    public void Refresh()
    {
        var keep = SelectedPort?.Port ?? _tester.PortName;
        var entries = TesterPortCatalog.Build(TesterPortCatalog.GetSystemPortNames(), _testerOptions);
        Ports.Clear();
        foreach (var entry in entries)
        {
            Ports.Add(entry);
        }

        SelectedPort = Ports.FirstOrDefault(p => string.Equals(p.Port, keep, StringComparison.OrdinalIgnoreCase))
            ?? Ports.FirstOrDefault(p => string.Equals(p.Port, _tester.PortName, StringComparison.OrdinalIgnoreCase));
        UpdateCurrentPortText();
    }

    /// <summary>Kiểm tra trước khi hỏi đăng nhập: null = áp dụng được, khác null = lý do không áp dụng (đã hiện lên <see cref="Message"/>).</summary>
    public string? ValidateBeforeApply()
    {
        Message = string.Empty;
        if (SelectedPort is null)
        {
            Message = "Chọn cổng COM của máy thông điện.";
        }
        else if (!IsSelectionChanged)
        {
            Message = $"Đang dùng {SelectedPort.Port} rồi.";
        }
        else if (!_tester.CanChangePort)
        {
            Message = "Trạm đang xử lý kết quả thông điện — quét tem hoặc hủy kết quả trước khi đổi máy.";
        }

        return Message.Length == 0 ? null : Message;
    }

    /// <summary>Đổi cổng ngay rồi lưu vào file cấu hình. Gọi sau khi <see cref="ValidateBeforeApply"/> trả null và đã đăng nhập Tổ trưởng.</summary>
    public async Task ApplyAsync()
    {
        if (ValidateBeforeApply() is not null)
        {
            return;
        }

        var selected = SelectedPort!;
        if (!_tester.ChangePort(selected.Port))
        {
            Message = "Trạm đang xử lý kết quả thông điện — quét tem hoặc hủy kết quả trước khi đổi máy.";
            return;
        }

        UpdateCurrentPortText();
        OnPropertyChanged(nameof(IsSelectionChanged));
        try
        {
            await SavePortAsync(selected.Port);
            Message = selected.IsPresent
                ? $"✓ Đã chuyển sang {selected.Port}."
                : $"✓ Đã chuyển sang {selected.Port} — cổng này hiện không thấy trên máy tính, kiểm tra cáp USB.";
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidOperationException or JsonException)
        {
            Message = $"Đã chuyển sang {selected.Port} nhưng không lưu được vào file cấu hình ({ex.Message}) — mở lại App sẽ dùng cổng cũ.";
        }
    }

    private void UpdateCurrentPortText()
    {
        var port = _tester.PortName;
        CurrentPortText = string.IsNullOrWhiteSpace(port)
            ? "(chưa chọn)"
            : _tester.PortLabel is { } label ? $"{port} — {label}" : port;
    }

    /// <summary>
    /// US-43 AC5: ghi <c>Tester.PortName</c> vào <c>appsettings.json</c> (giữ mọi key khác), và vào <c>appsettings.local.json</c> nếu file
    /// này đang đè <c>Tester.PortName</c> (file local nạp sau, không sửa thì mở lại App sẽ lấy cổng cũ).
    /// </summary>
    private static async Task SavePortAsync(string port)
    {
        var options = new JsonSerializerOptions { WriteIndented = true };

        var mainPath = Path.Combine(AppContext.BaseDirectory, "appsettings.json");
        var main = JsonNode.Parse(await File.ReadAllTextAsync(mainPath))?.AsObject()
            ?? throw new InvalidOperationException("Không đọc được appsettings.json hiện tại.");
        if (main["Tester"] is not JsonObject mainTester)
        {
            mainTester = new JsonObject();
            main["Tester"] = mainTester;
        }

        mainTester["PortName"] = port;
        await File.WriteAllTextAsync(mainPath, main.ToJsonString(options));

        var localPath = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        if (!File.Exists(localPath))
        {
            return;
        }

        var local = JsonNode.Parse(await File.ReadAllTextAsync(localPath))?.AsObject();
        if (local?["Tester"] is JsonObject localTester && localTester.ContainsKey("PortName"))
        {
            localTester["PortName"] = port;
            await File.WriteAllTextAsync(localPath, local.ToJsonString(options));
        }
    }
}
