using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using ProductionMES.Station.Wpf.Models;
using ProductionMES.Station.Wpf.Services.Auth;
using ProductionMES.Station.Wpf.ViewModels;

namespace ProductionMES.Station.Wpf.Views.Pages;

/// <summary>
/// Trang "In lại tem thùng" (US-42) — Tổ trưởng tại trạm Đóng thùng nhập Model + Lot + Số thùng (có gợi ý), tìm thùng đã đóng xong, xem trước
/// rồi in lại. Vào từ Trang chủ qua phiên Tổ trưởng dùng chung (ADR-006, giao diện sáng ADR-007); KHÔNG đặt trên AndonBoardWindow — nút
/// "IN LẠI" nhanh ở Andon giữ nguyên (AC13). Code-behind chỉ xử lý bàn phím/chuột cho danh sách gợi ý (TextBox + Popup), logic ở ViewModel.
/// </summary>
public partial class PackingLabelReprintPage : Page
{
    private readonly PackingLabelReprintViewModel _viewModel;
    private readonly ISupervisorSessionService _sessionService;

    public PackingLabelReprintPage(PackingLabelReprintViewModel viewModel, ISupervisorSessionService sessionService)
    {
        InitializeComponent();
        _viewModel = viewModel;
        _sessionService = sessionService;
        DataContext = _viewModel;
    }

    private async void Page_Loaded(object sender, RoutedEventArgs e)
    {
        await _viewModel.LoadCommand.ExecuteAsync(null);
        if (string.IsNullOrWhiteSpace(_viewModel.LotText))
        {
            ModelTextBox.Focus();
        }
        else
        {
            BoxNoTextBox.Focus();
        }
    }

    /// <summary>"← Trang chủ" là tín hiệu "đã xong việc" — clear phiên Tổ trưởng ngay (cùng idiom các trang khác).</summary>
    private void HomeButton_Click(object sender, RoutedEventArgs e)
    {
        _sessionService.Clear();
        ((MainWindow)Window.GetWindow(this)!).NavigateToHome();
    }

    private void ModelTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        // Quay lại từ danh sách gợi ý (đã chọn) thì không mở lại.
        if (e.OldFocus is not ListBoxItem && e.OldFocus != ModelSuggestionList)
        {
            _viewModel.ShowModelSuggestions();
        }
    }

    private void LotTextBox_GotKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e)
    {
        if (e.OldFocus is not ListBoxItem && e.OldFocus != LotSuggestionList)
        {
            _viewModel.ShowLotSuggestions();
        }
    }

    private void ModelTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        => HandleTextBoxKey(e, ModelSuggestionList, _viewModel.IsModelSuggestionsOpen, () => _viewModel.IsModelSuggestionsOpen = false, LotTextBox);

    private void LotTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        => HandleTextBoxKey(e, LotSuggestionList, _viewModel.IsLotSuggestionsOpen, () => _viewModel.IsLotSuggestionsOpen = false, BoxNoTextBox);

    /// <summary>↓ vào danh sách gợi ý; Esc đóng gợi ý trước (ADR-006); Enter sang ô kế tiếp.</summary>
    private static void HandleTextBoxKey(KeyEventArgs e, ListBox list, bool isOpen, Action close, Control next)
    {
        switch (e.Key)
        {
            case Key.Down when isOpen && list.Items.Count > 0:
                list.SelectedIndex = 0;
                list.UpdateLayout();
                (list.ItemContainerGenerator.ContainerFromIndex(0) as ListBoxItem)?.Focus();
                e.Handled = true;
                break;
            case Key.Escape when isOpen:
                close();
                e.Handled = true;
                break;
            case Key.Enter:
                close();
                next.Focus();
                e.Handled = true;
                break;
        }
    }

    private void ModelSuggestionList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ItemUnderMouse(sender, e) is string model)
        {
            PickModel(model);
        }
    }

    private void ModelSuggestionList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && ModelSuggestionList.SelectedItem is string model)
        {
            PickModel(model);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _viewModel.IsModelSuggestionsOpen = false;
            ModelTextBox.Focus();
            e.Handled = true;
        }
    }

    private void LotSuggestionList_PreviewMouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (ItemUnderMouse(sender, e) is PackingReprintLotSuggestionDto lot)
        {
            PickLot(lot);
        }
    }

    private void LotSuggestionList_PreviewKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && LotSuggestionList.SelectedItem is PackingReprintLotSuggestionDto lot)
        {
            PickLot(lot);
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            _viewModel.IsLotSuggestionsOpen = false;
            LotTextBox.Focus();
            e.Handled = true;
        }
    }

    private void PickModel(string model)
    {
        _viewModel.SelectModelSuggestion(model);
        LotTextBox.Focus();
    }

    private void PickLot(PackingReprintLotSuggestionDto lot)
    {
        _viewModel.SelectLotSuggestion(lot);
        BoxNoTextBox.Focus();
    }

    private void BoxNoTextBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && _viewModel.FindCommand.CanExecute(null))
        {
            _viewModel.FindCommand.Execute(null);
            e.Handled = true;
        }
    }

    private static object? ItemUnderMouse(object sender, MouseButtonEventArgs e)
        => (e.OriginalSource as DependencyObject) is { } source
            ? ItemsControl.ContainerFromElement((ListBox)sender, source) is ListBoxItem item ? item.DataContext : null
            : null;
}
