using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// Gọi <c>api/v1/tester/labels</c> (US-29). Thao tác của "trạm" dùng StationApiKey (cấp tem, tem chờ dán, tải file in, ghi nhận
/// in, in lại lần 1); thao tác cần Tổ trưởng (in lại từ lần 2, hủy tem, in tay ở Bypass) nhận <c>supervisorAccessToken</c>
/// tường minh (re-auth từng lần qua LoginDialog, cùng cách <see cref="ITesterApiClient.SetEnabledAsync"/>).
/// </summary>
public interface ITesterLabelApiClient
{
    Task<TesterLabelDto> IssueAsync(string bootId, int seq, DateTime? startedAt, DateTime endedAt, CancellationToken cancellationToken = default);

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

    /// <summary>AC13: tính 1 lượt in lại. <paramref name="supervisorAccessToken"/> = null -> lần in lại thứ 1 (StationApiKey).</summary>
    Task<TesterLabelDto> CountReprintAsync(int labelId, string? supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC16: hủy tem Chờ dán (Bearer Tổ trưởng + <c>TesterLabel.Cancel</c>).</summary>
    Task<TesterLabelDto> CancelAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC17: cấp tem in tay ở Bypass (Bearer Tổ trưởng + <c>TesterLabel.ManualPrint</c>, duyệt từng tem).</summary>
    Task<TesterLabelDto> IssueManualAsync(string supervisorAccessToken, CancellationToken cancellationToken = default);
}
