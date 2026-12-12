using System.Windows;
using System.Windows.Controls;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.ViewModels;

namespace ProductionMES.Station.Wpf.Views.Pages;

/// <summary>
/// Trang "Canh tem thùng" (US-38/AC7) — Tổ trưởng tại trạm Đóng thùng chỉnh lệch X/Y + xoay 180° của tem thùng mẫu Thiết kế, In thử
/// rồi Lưu. Vào từ Trang chủ qua phiên Tổ trưởng dùng chung (ADR-006, giao diện sáng ADR-007); KHÔNG đặt trên AndonBoardWindow.
/// </summary>
public partial class PackingLabelCalibrationPage : Page
{
    private readonly PackingLabelCalibrationViewModel _viewModel;
    private readonly ISupervisorSessionService _sessionService;

    public PackingLabelCalibrationPage(PackingLabelCalibrationViewModel viewModel, ISupervisorSessionService sessionService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionService = sessionService;
        DataContext = _viewModel;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.LoadCommand.ExecuteAsync(null);
    }

    /// <summary>"← Trang chủ" là tín hiệu "đã xong việc" — clear phiên Tổ trưởng ngay (cùng idiom các trang khác).</summary>
    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        _sessionService.Clear();
        ((MainWindow)Window.GetWindow(this)!).NavigateToHome();
    }
}
