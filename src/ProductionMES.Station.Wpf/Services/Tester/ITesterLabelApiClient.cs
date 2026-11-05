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

    Task<TesterLabelDto> RegisterPrintedAsync(int labelId, CancellationToken cancellationToken = default);

    /// <summary>AC13: tính 1 lượt in lại. <paramref name="supervisorAccessToken"/> = null -> lần in lại thứ 1 (StationApiKey).</summary>
    Task<TesterLabelDto> CountReprintAsync(int labelId, string? supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC16: hủy tem Chờ dán (Bearer Tổ trưởng + <c>TesterLabel.Cancel</c>).</summary>
    Task<TesterLabelDto> CancelAsync(int labelId, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>AC17: cấp tem in tay ở Bypass (Bearer Tổ trưởng + <c>TesterLabel.ManualPrint</c>, duyệt từng tem).</summary>
    Task<TesterLabelDto> IssueManualAsync(string supervisorAccessToken, CancellationToken cancellationToken = default);
}
