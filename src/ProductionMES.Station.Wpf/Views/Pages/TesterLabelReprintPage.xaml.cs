using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.ViewModels;

namespace ProductionMES.Station.Wpf.Views.Pages;

/// <summary>
/// Trang "In lại tem QR" (US-45), vào từ Trang chủ ở mọi trạm (ADR-006, giao diện sáng ADR-007). Code-behind chỉ lo tiêu điểm ô quét (máy
/// quét gõ mã + Enter) và hỏi lại khi rời trang lúc chưa kiểm tra tem mới; logic ở ViewModel.
/// </summary>
public partial class TesterLabelReprintPage : Page
{
    private readonly TesterLabelReprintViewModel _viewModel;
    private readonly ISupervisorSessionService _sessionService;

    public TesterLabelReprintPage(TesterLabelReprintViewModel viewModel, ISupervisorSessionService sessionService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionService = sessionService;
        DataContext = _viewModel;
        _viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(TesterLabelReprintViewModel.IsBusy) && !_viewModel.IsBusy)
            {
                // Chờ layout cập nhật (ô quét tem mới vừa hiện) rồi mới đặt tiêu điểm.
                Dispatcher.BeginInvoke(FocusScanBox, DispatcherPriority.Input);
            }
        };
    }

    private void Page_Loaded(object sender, RoutedEventArgs e) => FocusScanBox();

    private void FocusScanBox()
    {
        if (_viewModel.IsVerifying)
        {
            VerifyTextBox.Focus();
        }
        else if (!_viewModel.HasPreview)
        {
            TagTextBox.Focus();
            TagTextBox.SelectAll();
        }
    }

    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        if (_viewModel.IsVerifying && MessageBox.Show(
                "Tem vừa in CHƯA được kiểm tra. Thoát bây giờ thì lịch sử chỉ có lần in, không có xác nhận đã kiểm tra.\n\nVẫn thoát?",
                "Chưa kiểm tra tem mới", MessageBoxButton.YesNo, MessageBoxImage.Warning, MessageBoxResult.No) != MessageBoxResult.Yes)
        {
            return;
        }

        _sessionService.Clear();
        ((MainWindow)Window.GetWindow(this)!).NavigateToHome();
    }

    private void TagTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.FindCommand.CanExecute(null))
        {
            _viewModel.FindCommand.Execute(null);
            e.Handled = true;
        }
    }

    private void VerifyTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            _viewModel.CheckScanCommand.Execute(null);
            e.Handled = true;
        }
    }
}
