using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.Tester;

/// <summary>
/// Gọi <c>api/v1/tester</c> (US-11, US-14 AC12): đọc trạng thái + ghi event log bằng API Key trạm; đổi công tắc bằng
/// Bearer Tổ trưởng.
/// </summary>
public interface ITesterApiClient
{
    /// <summary>US-11 AC10: trạng thái máy thông điện (UseArduino + công tắc) CỦA CHÍNH trạm này (theo API key).</summary>
    Task<TesterStationStateDto> GetStationStateAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// US-11 AC4: đổi công tắc kèm lý do. <paramref name="supervisorAccessToken"/> là access token đã đăng nhập RIÊNG cho
    /// thao tác này (permission <c>TesterMode.Change</c>), gắn tường minh vào header như <c>IScanApiClient.CreateNgAsync</c>.
    /// </summary>
    Task<TesterStationStateDto> SetEnabledAsync(bool enabled, string reason, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-14 AC12: ghi 1 event log sự kiện máy (API Key trạm).</summary>
    Task RecordEventAsync(RecordTesterEventRequest request, CancellationToken cancellationToken = default);

    /// <summary>US-34 AC3: đẩy mẫu chuẩn (GM chưa có trên server) lên server (API Key trạm).</summary>
    Task SaveGoldenAsync(SaveTesterGoldenRequest request, CancellationToken cancellationToken = default);

    /// <summary>US-34 AC1/AC2: ghi 1 dòng log thông điện NG/REJECTED (API Key trạm).</summary>
    Task RecordTestLogAsync(RecordTesterTestLogRequest request, CancellationToken cancellationToken = default);

    /// <summary>US-35: xác nhận mẫu chuẩn còn hiệu lực của trạm cho kế hoạch đang Running (API Key trạm).</summary>
    Task<TesterGoldenConfirmationStateDto> GetGoldenConfirmationAsync(CancellationToken cancellationToken = default);

    /// <summary>US-35 AC1: lưu xác nhận mẫu chuẩn — Bearer Tổ trưởng của lần đăng nhập này (permission <c>TesterGolden.Confirm</c>).</summary>
    Task ConfirmGoldenAsync(string goldenCrc, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>
    /// US-37 AC6: Tổ trưởng "Bỏ qua quét tem NG" — ghi dòng NG không tem, Bearer Tổ trưởng của lần đăng nhập này (permission <c>Scan.ConfirmReject</c>);
    /// người duyệt lấy từ token ở server.
    /// </summary>
    Task SkipNgTagAsync(RecordTesterTestLogRequest request, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-37 AC8: đã có dòng log cho (BootId, Seq) chưa (API Key trạm).</summary>
    Task<TesterTestLogLookupDto> LookupTestLogAsync(string bootId, int seq, CancellationToken cancellationToken = default);

    /// <summary>US-46: trạng thái hàng mẫu của kế hoạch đang chạy (API Key trạm).</summary>
    Task<FirstArticleStateDto> GetFirstArticleAsync(CancellationToken cancellationToken = default);

    /// <summary>US-46: QC xác nhận sợi đầu tiên OK — Bearer của lần đăng nhập này (permission <c>FirstArticle.Confirm</c>).</summary>
    Task<FirstArticleStateDto> ConfirmFirstArticleAsync(string tagCode, string qcAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-46: sợi đầu tiên NG, thông điện lại (API Key trạm).</summary>
    Task<FirstArticleStateDto> MarkFirstArticleNgAsync(string tagCode, CancellationToken cancellationToken = default);

    /// <summary>US-46: lưu hàng mẫu sau khi quét đúng tem (API Key trạm).</summary>
    Task<FirstArticleStateDto> SaveFirstArticleAsync(string tagCode, CancellationToken cancellationToken = default);
}
