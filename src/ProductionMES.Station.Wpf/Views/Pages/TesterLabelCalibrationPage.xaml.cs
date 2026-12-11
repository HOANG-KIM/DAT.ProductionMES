using System.Windows;
using System.Windows.Controls;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.ViewModels;

namespace ProductionMES.Station.Wpf.Views.Pages;

/// <summary>
/// Trang "Canh tem QR" (US-31/AC6) — Tổ trưởng nâng quyền tại trạm có máy thông điện chỉnh lệch X/Y + xoay 180° của tem QR,
/// In thử rồi Lưu. Vào từ Trang chủ qua phiên Tổ trưởng dùng chung (cùng idiom PackingModelConfigPage); nút Lưu cần quyền
/// <c>TesterLabel.Calibrate</c> (server áp cuối cùng, client yêu cầu đăng nhập lại đúng quyền nếu thiếu).
/// </summary>
public partial class TesterLabelCalibrationPage : Page
{
    private readonly TesterLabelCalibrationViewModel _viewModel;
    private readonly ISupervisorSessionService _sessionService;

    public TesterLabelCalibrationPage(TesterLabelCalibrationViewModel viewModel, ISupervisorSessionService sessionService)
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

    private void Page_Unloaded(object sender, RoutedEventArgs e)
    {
        _viewModel.Dispose();
    }

    /// <summary>"← Trang chủ" là tín hiệu "đã xong việc" — clear phiên Tổ trưởng ngay (cùng idiom các trang khác).</summary>
    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        _sessionService.Clear();
        ((MainWindow)Window.GetWindow(this)!).NavigateToHome();
    }
}
