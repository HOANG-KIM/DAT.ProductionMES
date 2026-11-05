using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using ProductionMES.Station.Wpf.Services.PackingBoxes;
using ProductionMES.Station.Wpf.Services.Tester;

namespace ProductionMES.Station.Wpf.Views;

/// <summary>
/// Canh tem tại trạm (US-31/AC6): Tổ trưởng chỉnh Lệch X / Lệch Y (mm, có thể âm) + Xoay cả tem 180°, bấm "In thử" để xem kết quả
/// rồi "Lưu" lên server (theo trạm). Dialog dựng bằng code vì chỉ có vài ô nhập; token Tổ trưởng lấy từ LoginDialog (TesterLabel.Calibrate).
/// </summary>
public sealed class TesterLabelCalibrationDialog : Window
{
    private readonly ITesterLabelCalibrationService _service;
    private readonly string _supervisorAccessToken;
    private readonly Func<bool> _canPrintTest;
    private readonly TextBox _offsetXBox = new() { MinWidth = 90 };
    private readonly TextBox _offsetYBox = new() { MinWidth = 90 };
    private readonly CheckBox _rotateBox = new() { Content = "Xoay cả tem 180°" };
    private readonly TextBlock _statusText = new() { TextWrapping = TextWrapping.Wrap, MaxWidth = 380 };
    private readonly Button _saveButton = new() { Content = "Lưu", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _testButton = new() { Content = "In thử", MinWidth = 90, Margin = new Thickness(0, 0, 8, 0) };
    private readonly Button _closeButton = new() { Content = "Đóng", MinWidth = 90, IsCancel = true };

    public TesterLabelCalibrationDialog(ITesterLabelCalibrationService service, string supervisorAccessToken, Func<bool> canPrintTest)
    {
        _service = service;
        _supervisorAccessToken = supervisorAccessToken;
        _canPrintTest = canPrintTest;

        Title = "Canh tem QR (lệch theo trạm)";
        SizeToContent = SizeToContent.WidthAndHeight;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        ResizeMode = ResizeMode.NoResize;

        var grid = new Grid { Margin = new Thickness(20) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        for (var i = 0; i < 5; i++)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        }

        AddRow(grid, 0, "Lệch X (mm, âm = sang trái):", _offsetXBox);
        AddRow(grid, 1, "Lệch Y (mm, âm = lên trên):", _offsetYBox);
        Grid.SetRow(_rotateBox, 2);
        Grid.SetColumnSpan(_rotateBox, 2);
        _rotateBox.Margin = new Thickness(0, 6, 0, 6);
        grid.Children.Add(_rotateBox);

        Grid.SetRow(_statusText, 3);
        Grid.SetColumnSpan(_statusText, 2);
        _statusText.Margin = new Thickness(0, 4, 0, 10);
        grid.Children.Add(_statusText);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(_testButton);
        buttons.Children.Add(_saveButton);
        buttons.Children.Add(_closeButton);
        Grid.SetRow(buttons, 4);
        Grid.SetColumnSpan(buttons, 2);
        grid.Children.Add(buttons);
        Content = grid;

        _saveButton.Click += async (_, _) => await SaveAsync();
        _testButton.Click += async (_, _) => await PrintTestAsync();
        Loaded += async (_, _) => await LoadAsync();
    }

    private static void AddRow(Grid grid, int row, string label, TextBox box)
    {
        var text = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 12, 4) };
        Grid.SetRow(text, row);
        Grid.SetRow(box, row);
        Grid.SetColumn(box, 1);
        box.Margin = new Thickness(0, 4, 0, 4);
        grid.Children.Add(text);
        grid.Children.Add(box);
    }

    private async Task LoadAsync()
    {
        SetBusy(true, "Đang đọc chỉnh lệch hiện tại...");
        try
        {
            var current = await _service.GetAsync();
            _offsetXBox.Text = Format(current.OffsetXMm);
            _offsetYBox.Text = Format(current.OffsetYMm);
            _rotateBox.IsChecked = current.Rotate180;
            SetBusy(false, "Chỉnh số rồi bấm \"In thử\" để xem tem thật; hài lòng thì bấm \"Lưu\" (áp dụng cho các lần in sau của trạm này).");
        }
        catch (InvalidOperationException ex)
        {
            SetBusy(false, ex.Message);
            _saveButton.IsEnabled = false;
            _testButton.IsEnabled = false;
        }
    }

    private async Task SaveAsync()
    {
        if (!TryReadValues(out var x, out var y))
        {
            return;
        }

        SetBusy(true, "Đang lưu...");
        try
        {
            var saved = await _service.SaveAsync(x, y, _rotateBox.IsChecked == true, _supervisorAccessToken);
            _offsetXBox.Text = Format(saved.OffsetXMm);
            _offsetYBox.Text = Format(saved.OffsetYMm);
            SetBusy(false, "Đã lưu chỉnh lệch cho trạm này.");
        }
        catch (InvalidOperationException ex)
        {
            SetBusy(false, ex.Message);
        }
    }

    private async Task PrintTestAsync()
    {
        if (!_canPrintTest())
        {
            _statusText.Text = "Không In thử được lúc này: trạm đang giữ kết quả OK / chờ quét tem — hoàn tất tem hiện tại trước.";
            return;
        }

        if (!TryReadValues(out var x, out var y))
        {
            return;
        }

        SetBusy(true, "Đang in thử...");
        try
        {
            // In với giá trị đang nhập (chưa cần Lưu) để thử nhanh; KHÔNG cấp số, KHÔNG tạo bản ghi tem.
            await _service.PrintTestAsync(x, y, _rotateBox.IsChecked == true);
            SetBusy(false, "Đã gửi tem in thử (dữ liệu mẫu). Kiểm tra tem rồi chỉnh tiếp hoặc bấm \"Lưu\".");
        }
        catch (Exception ex) when (ex is InvalidOperationException or PackingLabelPrintException)
        {
            SetBusy(false, $"In thử lỗi: {ex.Message}");
        }
    }

    private bool TryReadValues(out decimal x, out decimal y)
    {
        y = 0m;
        if (TryParse(_offsetXBox.Text, out x) && TryParse(_offsetYBox.Text, out y))
        {
            return true;
        }

        _statusText.Text = "Lệch X / Lệch Y phải là số (mm), vd -1.5 hoặc 0.8.";
        return false;
    }

    private static bool TryParse(string text, out decimal value)
        => decimal.TryParse(text.Trim().Replace(',', '.'), NumberStyles.Number, CultureInfo.InvariantCulture, out value);

    private static string Format(decimal value) => value.ToString("0.0", CultureInfo.InvariantCulture);

    private void SetBusy(bool busy, string message)
    {
        _statusText.Text = message;
        _saveButton.IsEnabled = !busy;
        _testButton.IsEnabled = !busy;
    }
}
