using CommunityToolkit.Mvvm.Input;
using Microsoft.Extensions.DependencyInjection;
using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Services.Tester;
using ProductionMES.Station.Wpf.Views;

namespace ProductionMES.Station.Wpf.ViewModels;

/// <summary>Phần "canh tem tại trạm" (US-31/AC6) của <see cref="AndonBoardViewModel"/>: chỉnh lệch X/Y + xoay 180° và "In thử".</summary>
public partial class AndonBoardViewModel
{
    /// <summary>Literal khớp <c>PermissionPolicies.TesterLabelCalibrate</c> phía server.</summary>
    internal const string TesterLabelCalibratePermission = "TesterLabel.Calibrate";

    /// <summary>
    /// Chỉ canh/In thử khi trạm không giữ kết quả OK và không chờ quét: máy BẬT thì phải ở Ready; Bypass thì không còn tem chờ dán —
    /// tránh nhầm tem in thử với tem thật.
    /// </summary>
    public bool CanCalibrateLabel => HasTesterMachine && !IsLabelBusy && PendingLabel is null
        && (IsTesterBypass || (IsTesterActive && _tester.State == TesterState.Ready));

    [RelayCommand]
    private void CalibrateTesterLabel()
    {
        if (!CanCalibrateLabel)
        {
            ShowTesterNotice(TesterNoticeSeverity.Error, "Không canh tem được lúc này: trạm đang giữ kết quả OK / chờ quét tem.");
            return;
        }

        var token = RequestSupervisorApproval(TesterLabelCalibratePermission, out _);
        if (token is null)
        {
            return;
        }

        var dialog = new TesterLabelCalibrationDialog(
            _serviceProvider.GetRequiredService<ITesterLabelCalibrationService>(), token, () => CanCalibrateLabel)
        {
            Owner = System.Windows.Application.Current?.MainWindow,
        };
        dialog.ShowDialog();
    }
}
