using ProductionMES.Application.DTOs.Testers;

namespace ProductionMES.Application.Services.Testers;

/// <summary>
/// Cấp mã + quản lý vòng đời tem QR tại trạm thông điện (US-29/FR-29): cấp tem khi máy báo OK, tem chờ dán dùng lại,
/// in lại, hủy, in tay ở Bypass và xác nhận khi quét đúng mã.
/// </summary>
public interface ITesterLabelService
{
    /// <summary>
    /// AC10/AC14: máy báo OK -> cấp tem mới (số thứ tự theo Lot, nguyên tử) hoặc, nếu trạm còn tem Chờ dán, gắn tem đó
    /// sang <c>(BootId, Seq)</c> mới (<see cref="TesterLabelDto.IsReused"/> = true). Idempotent theo
    /// <c>(trạm, BootId, Seq)</c>.
    /// </summary>
    Task<TesterLabelDto> IssueAsync(int workStationId, IssueTesterLabelRequest request, CancellationToken cancellationToken = default);

    /// <summary>AC15: tem Chờ dán hiện tại của trạm (tối đa 1) — null nếu không có.</summary>
    Task<TesterLabelDto?> GetPendingAsync(int workStationId, CancellationToken cancellationToken = default);

    /// <summary>AC17: in tay ở Bypass, đã có Tổ trưởng duyệt cho đúng tem này. Cấp tem mới với cờ In tay; thời gian = takt time.</summary>
    Task<TesterLabelDto> IssueManualAsync(int workStationId, string approvedByUserName, CancellationToken cancellationToken = default);

    /// <summary>Ghi nhận in thành công lần đầu (PrintCount 0 -> 1, event LABEL_PRINTED). Idempotent.</summary>
    Task<TesterLabelDto> RegisterPrintedAsync(int workStationId, int labelId, CancellationToken cancellationToken = default);

    /// <summary>
    /// AC13: ghi nhận 1 lần in lại (tăng PrintCount, event LABEL_REPRINTED). Mọi lần in lại bắt buộc có người duyệt
    /// (<paramref name="approvedByUserName"/>), thiếu thì từ chối; riêng tem in lần đầu bị lỗi (PrintCount = 0) vẫn là lần in đầu, không cần duyệt.
    /// </summary>
    Task<TesterLabelDto> ReprintAsync(int workStationId, int labelId, string? approvedByUserName, CancellationToken cancellationToken = default);

    /// <summary>AC16: Tổ trưởng hủy tem Chờ dán (kèm lý do) — số thứ tự bị bỏ trống, ghi event LABEL_CANCELLED.</summary>
    Task<TesterLabelDto> CancelAsync(int workStationId, int labelId, string reason, string cancelledByUserName, CancellationToken cancellationToken = default);

    /// <summary>File .xlsx tem đã merge (Model bỏ dấu <c>-</c> + QR) để Station in.</summary>
    Task<(byte[] Content, string FileName)> RenderAsync(int workStationId, int labelId, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC4: dữ liệu để trạm in tem này (loại template; với loại Thiết kế: khổ tem, bố cục, chữ/QR, chỉnh lệch của trạm).</summary>
    Task<TesterLabelPrintSpecDto> GetPrintSpecAsync(int workStationId, int labelId, CancellationToken cancellationToken = default);

    /// <summary>US-31/AC6: dữ liệu "In thử" — mẫu theo template của kế hoạch đang chạy + chỉnh lệch hiện tại; KHÔNG cấp số, KHÔNG tạo bản ghi tem.</summary>
    Task<TesterLabelPrintSpecDto> GetTestPrintSpecAsync(int workStationId, CancellationToken cancellationToken = default);

    /// <summary>AC12/AC18: quét đúng mã và đã lưu Scan -> tem Chờ dán của trạm chuyển Đã xác nhận. Không có tem khớp thì bỏ qua.</summary>
    Task ConfirmByTagCodeAsync(int workStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC3-AC5: tìm tem Đã xác nhận theo nguyên mã QR trên toàn hệ thống (không giới hạn trạm cấp). Tem Chờ dán/Đã hủy bị từ chối.</summary>
    Task<ConfirmedLabelDto> FindConfirmedAsync(int printWorkStationId, string tagCode, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC10: file .xlsx của tem Đã xác nhận (template loại Excel).</summary>
    Task<(byte[] Content, string FileName)> RenderConfirmedAsync(int labelId, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC13: ghi nhận đã in lại (tăng PrintCount + event). KHÔNG đổi trạng thái tem, không đụng Scan.</summary>
    Task<TesterLabelDto> RecordConfirmedReprintAsync(int printWorkStationId, int labelId, string reason, string printedByUserName, CancellationToken cancellationToken = default);

    /// <summary>US-45/AC12: ghi nhận đã kiểm tra tem mới (mã quét khớp + chữ in rõ).</summary>
    Task VerifyConfirmedReprintAsync(int printWorkStationId, int labelId, string scannedTagCode, bool textConfirmed, string verifiedByUserName, CancellationToken cancellationToken = default);
}
