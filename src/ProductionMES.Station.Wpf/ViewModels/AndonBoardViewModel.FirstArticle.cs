using System.Windows;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Tester.Station;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>
/// Phần "QC xác nhận sợi đầu tiên — hàng mẫu" (US-46) của <see cref="AndonBoardViewModel"/>. Quy tắc nằm ở <see cref="FirstArticleGate"/>
/// (test được); phần này chỉ phản chiếu ra banner/nút và mở hộp đăng nhập.
/// </summary>
public partial class AndonBoardViewModel
{
    /// <summary>Literal khớp <c>PermissionPolicies.FirstArticleConfirm</c> phía server (Station.Wpf KHÔNG reference backend).</summary>
    internal const string FirstArticleConfirmPermission = "FirstArticle.Confirm";

    [ObservableProperty]
    private bool isFirstArticleBannerVisible;

    [ObservableProperty]
    private string firstArticleTitle = string.Empty;

    [ObservableProperty]
    private string firstArticleHint = string.Empty;

    [ObservableProperty]
    private string firstArticleOldLabelHint = string.Empty;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ConfirmFirstArticleCommand))]
    [NotifyCanExecuteChangedFor(nameof(RejectFirstArticleCommand))]
    private bool canDecideFirstArticle;

    [ObservableProperty]
    [NotifyCanExecuteChangedFor(nameof(ReprintFirstArticleCommand))]
    private bool canReprintFirstArticle;

    /// <summary>Hàng mẫu chỉ có ở Thông điện 1. Chưa xác nhận mẫu chuẩn (US-35) thì banner mẫu chuẩn hiện trước.</summary>
    private bool IsFirstArticleApplicable => HasTesterMachine && !IsTesterSecondRound && !(IsTesterActive && _tester.AwaitingGoldenConfirmation);

    private bool IsFirstArticleBlocking => IsFirstArticleApplicable && _firstArticle.IsBlocking;

    private Task RefreshFirstArticleAsync()
        => HasTesterMachine && !IsTesterSecondRound ? _firstArticle.RefreshAsync() : Task.CompletedTask;

    private void SyncFirstArticleState()
    {
        var applicable = IsFirstArticleApplicable;
        IsFirstArticleBannerVisible = applicable && _firstArticle.Phase != FirstArticlePhase.NotRequired;
        FirstArticleTitle = IsFirstArticleBannerVisible ? _firstArticle.Title : string.Empty;
        FirstArticleHint = IsFirstArticleBannerVisible ? _firstArticle.Hint : string.Empty;
        FirstArticleOldLabelHint = applicable ? _firstArticle.OldLabelHint : string.Empty;
        CanDecideFirstArticle = applicable && _firstArticle.CanDecide;
        CanReprintFirstArticle = applicable && _firstArticle.CanReprint;

        if (IsTesterActive && _tester.IsConnected && IsFirstArticleBlocking)
        {
            TesterStatusText = _firstArticle.StatusText;
            TesterStatusBrush = FreezeBrush(_firstArticle.Phase == FirstArticlePhase.QcOk ? "#4CAF50" : "#FFC107");
        }
    }

    /// <summary>"OK — QC ĐĂNG NHẬP XÁC NHẬN": LUÔN mở hộp đăng nhập; hủy/sai quyền thì không đổi gì.</summary>
    [RelayCommand(CanExecute = nameof(CanDecideFirstArticle))]
    private async Task ConfirmFirstArticleAsync()
    {
        var dialog = _serviceProvider.GetRequiredService<Views.LoginDialog>();
        dialog.ViewModel.RequiredPermission = FirstArticleConfirmPermission;
        dialog.ViewModel.Heading = "QC XÁC NHẬN SỢI ĐẦU TIÊN OK";
        dialog.ViewModel.SubmitText = "XÁC NHẬN";
        dialog.Owner = Application.Current?.MainWindow;

        if (dialog.ShowDialog() != true || dialog.ViewModel.NgConfirmationLoginResult?.AccessToken is not { Length: > 0 } token)
        {
            return;
        }

        ShowFirstArticleError(await _firstArticle.ConfirmOkAsync(token));
    }

    /// <summary>"NG — LÀM LẠI": không đăng nhập, không lý do.</summary>
    [RelayCommand(CanExecute = nameof(CanDecideFirstArticle))]
    private async Task RejectFirstArticleAsync() => ShowFirstArticleError(await _firstArticle.MarkNgAsync());

    [RelayCommand(CanExecute = nameof(CanReprintFirstArticle))]
    private async Task ReprintFirstArticleAsync()
    {
        ClearTesterNotice();
        var outcome = await _firstArticle.ReprintAsync();
        if (outcome.Kind == TesterReprintOutcomeKind.NeedsApproval)
        {
            var token = RequestSupervisorApproval(TesterLabelReprintPermission, out _);
            if (token is null)
            {
                return;
            }

            outcome = await _firstArticle.ReprintAsync(token);
        }

        ShowReprintOutcome(outcome, "Đã in lại tem. Bỏ tem hỏng trước khi dùng tem mới.");
    }

    private void ShowReprintOutcome(TesterReprintOutcome outcome, string? doneMessage)
    {
        if (outcome.Kind != TesterReprintOutcomeKind.Done)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, string.IsNullOrEmpty(outcome.Message) ? "Không in được tem lúc này." : outcome.Message);
        }
        else if (doneMessage is not null)
        {
            ShowTesterNotice(TesterNoticeSeverity.Info, doneMessage);
        }
    }

    private void ShowFirstArticleError(FirstArticleOutcome outcome)
    {
        if (outcome.Success)
        {
            ClearTesterNotice();
        }
        else
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, outcome.Message);
        }
    }

    private async Task HandleFirstArticleScanAsync(string tagCode)
    {
        await _scanLock.WaitAsync();
        try
        {
            var outcome = await _firstArticle.ScanAsync(tagCode);
            ShowTesterNotice(outcome.Success ? TesterNoticeSeverity.Success : TesterNoticeSeverity.Error, outcome.Message);
        }
        finally
        {
            _scanLock.Release();
        }
    }
}
