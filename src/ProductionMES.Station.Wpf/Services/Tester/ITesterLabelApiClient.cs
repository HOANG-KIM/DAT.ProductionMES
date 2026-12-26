using ProductionMES.Station.Tester.Station;
using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// Gọi <c>api/v1/tester/labels</c> (US-29). Thao tác của "trạm" dùng StationApiKey (cấp tem, tem chờ dán, tải file in, ghi nhận
/// in); thao tác cần Tổ trưởng (in lại, hủy tem, in tay ở Bypass) nhận <c>supervisorAccessToken</c>
/// tường minh (re-auth từng lần qua LoginDialog, cùng cách <see cref="ITesterApiClient.SetEnabledAsync"/>).
/// </summary>
public interface ITesterLabelApiClient
{
    Task<TesterLabelDto> IssueAsync(TesterLabelIssue issue, CancellationToken cancellationToken = default);

    /// <summary>AC15: tem Chờ dán hiện tại của trạm; null nếu không có.</summary>
    Task<TesterLabelDto?> GetPendingAsync(CancellationToken cancellationToken = default);

    /// <summary>Tải file .xlsx tem đã merge, ghi ra <paramref name="destinationFilePath"/>.</summary>
    Task DownloadFileAsync(int labelId, string destinationFilePath, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC4: loại template + bố cục/khổ tem/chỉnh lệch để trạm tự vẽ và in (loại Excel -> tải file như US-29).</summary>
    Task<TesterLabelPrintSpecDto> GetPrintSpecAsync(int labelId, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: dữ liệu "In thử" (mẫu, không cấp số/không tạo tem).</summary>
    Task<TesterLabelPrintSpecDto> GetTestPrintSpecAsync(CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: chỉnh lệch in tem hiện lưu trên server cho trạm này.</summary>
    Task<TesterLabelCalibrationDto> GetCalibrationAsync(CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: lưu chỉnh lệch (Bearer Tổ trưởng + <c>TesterLabel.Calibrate</c>).</summary>
    Task<TesterLabelCalibrationDto> UpdateCalibrationAsync(decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default);

    Task<TesterLabelDto> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken = default);

    /// <summary>AC13: tính 1 lượt in lại — mọi lần cần Tổ trưởng duyệt.</summary>
    Task<TesterLabelDto> CountReprintAsync(int labelId, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC16: hủy tem Chờ dán (Bearer Tổ trưởng + <c>TesterLabel.Cancel</c>).</summary>
    Task<TesterLabelDto> CancelAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC17: cấp tem in tay ở Bypass (Bearer Tổ trưởng + <c>TesterLabel.ManualPrint</c>, duyệt từng tem).</summary>
    Task<TesterLabelDto> IssueManualAsync(string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-45: tìm tem Đã xác nhận theo mã QR (mọi trạm cấp). Các lệnh US-45 đều cần Bearer Tổ trưởng + <c>TesterLabel.Reprint</c>.</summary>
    Task<ConfirmedLabelDto> FindConfirmedAsync(string tagCode, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC10: tải file .xlsx của tem Đã xác nhận (template Excel).</summary>
    Task DownloadConfirmedFileAsync(int labelId, string destinationFilePath, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC13: ghi nhận đã in lại — gọi SAU khi gửi lệnh in thành công.</summary>
    Task<TesterLabelDto> RecordConfirmedReprintAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC12: ghi nhận đã kiểm tra tem mới.</summary>
    Task VerifyConfirmedReprintAsync(int labelId, string scannedTagCode, bool textConfirmed, string supervisorAccessToken, CancellationToken cancellationToken = default);
}
