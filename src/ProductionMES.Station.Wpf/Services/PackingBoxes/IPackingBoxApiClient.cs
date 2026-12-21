using ProductionMES.Station.Wpf.Models;

namespace ProductionMES.Station.Wpf.Services.PackingBoxes;

/// <summary>
/// Gọi <c>api/v1/packing-boxes*</c> (US-25) — <see cref="GetStateAsync"/>/<see cref="SetStartingBoxNoAsync"/>/
/// <see cref="DownloadLabelAsync"/> dùng scheme "StationApiKey" (ADR-005, không cần đăng nhập Supervisor, cùng
/// <c>IScanApiClient</c>); <see cref="UpdateCurrentBoxNoAsync"/> cần Bearer Tổ trưởng dùng RIÊNG cho 1 thao tác
/// (re-auth mỗi lần, cùng cách <c>IScanApiClient.CreateNgAsync</c> nhận <c>supervisorAccessToken</c> tường minh,
/// KHÔNG dùng <c>SupervisorAuthHandler</c>/phiên dùng chung).
/// </summary>
public interface IPackingBoxApiClient
{
    /// <summary>AC5/AC6/AC9: trạng thái đóng thùng hiện tại của trạm.</summary>
    Task<PackingBoxStateDto> GetStateAsync(CancellationToken cancellationToken = default);

    /// <summary>AC5: nhập số thùng bắt đầu.</summary>
    Task<PackingBoxDto> SetStartingBoxNoAsync(int startingBoxNo, CancellationToken cancellationToken = default);

    /// <summary>AC7: sửa số thùng hiện tại — cần <paramref name="supervisorAccessToken"/> (đã re-auth, permission <c>PackingBox.Update</c>).</summary>
    Task<PackingBoxDto> UpdateCurrentBoxNoAsync(int workStationId, int newBoxNo, string supervisorAccessToken, CancellationToken cancellationToken = default);

    // US-27 (25/08/2026): ConfirmDuplicateAsync (US-25 AC8) đã bị XÓA — SUPERSEDED bởi
    // IScanApiClient.ConfirmRejectedScanAsync (áp dụng đồng nhất cho mọi ScanResult từ chối tự động, xem US-27 AC12).

    /// <summary>AC4/AC13: tải file tem thùng đã merge dữ liệu (xlsx), ghi ra <paramref name="destinationFilePath"/> — dùng cho in tự động lẫn "In lại" thủ công.</summary>
    Task DownloadLabelAsync(int boxId, string destinationFilePath, CancellationToken cancellationToken = default);

    /// <summary>US-38/AC6: dữ liệu in tem của thùng — loại Excel (tải file qua <see cref="DownloadLabelAsync"/>) hoặc Thiết kế (trạm tự vẽ).</summary>
    Task<PackingLabelPrintSpecDto> GetPrintSpecAsync(int boxId, CancellationToken cancellationToken = default);

    /// <summary>US-38/AC7: dữ liệu In thử (mẫu chỉ định, hoặc null = mẫu của Model đang chạy). Không tạo thùng.</summary>
    Task<PackingLabelPrintSpecDto> GetTestPrintSpecAsync(int? templateId, CancellationToken cancellationToken = default);

    /// <summary>US-38/AC7: lệch in tem thùng hiện tại của trạm.</summary>
    Task<PackingLabelCalibrationDto> GetLabelCalibrationAsync(CancellationToken cancellationToken = default);

    /// <summary>US-38/AC7: mẫu tem Thiết kế đang dùng (chọn mẫu để In thử).</summary>
    Task<IReadOnlyList<PackingLabelTemplateSummaryDto>> GetLabelTemplatesAsync(CancellationToken cancellationToken = default);

    /// <summary>US-38/AC7: lưu lệch in của trạm — Bearer Tổ trưởng có <c>PackingLabel.Calibrate</c>.</summary>
    Task<PackingLabelCalibrationDto> UpdateLabelCalibrationAsync(
        int workStationId, decimal offsetXMm, decimal offsetYMm, bool rotate180, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-42: gợi ý ô Model — Bearer Tổ trưởng có <c>PackingLabel.Reprint</c>.</summary>
    Task<IReadOnlyList<string>> GetReprintModelSuggestionsAsync(string? keyword, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-42: gợi ý ô Lot của 1 Model (kèm khoảng số thùng) — Bearer Tổ trưởng có <c>PackingLabel.Reprint</c>.</summary>
    Task<IReadOnlyList<PackingReprintLotSuggestionDto>> GetReprintLotSuggestionsAsync(string model, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-42 AC3/AC4/AC5: tìm thùng đã đóng xong theo Model + Lot + Số thùng (404 không có, 409 đang đóng dở).</summary>
    Task<PackingReprintBoxDto> FindReprintBoxAsync(string model, string lot, int boxNo, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-42 AC10: ghi log sau khi đã gửi lệnh in lại thành công từ trang "In lại tem thùng".</summary>
    Task<PackingLabelReprintResultDto> RecordReprintAsync(CreatePackingLabelReprintRequest body, string supervisorAccessToken, CancellationToken cancellationToken = default);

    /// <summary>US-42 AC10/AC13: ghi log cho nút "IN LẠI" nhanh ở Andon (StationApiKey, không đăng nhập).</summary>
    Task RecordQuickReprintAsync(int boxId, CancellationToken cancellationToken = default);
}
