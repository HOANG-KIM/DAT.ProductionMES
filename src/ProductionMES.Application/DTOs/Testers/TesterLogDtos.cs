using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.Testers;

/// <summary>
/// Lưu mẫu chuẩn lấy từ máy (US-34 AC3) — <c>POST api/v1/tester/golden</c>, StationApiKey. Idempotent theo
/// <see cref="GoldenCrc"/>: GM đã có thì giữ bản cũ (mỗi GM lưu đúng 1 lần, dùng chung mọi trạm).
/// </summary>
public class SaveTesterGoldenRequest
{
    /// <summary>Field cấp cao để đối chiếu chống giả danh ở tầng xác thực (ADR-005 AC6).</summary>
    public int WorkStationId { get; set; }

    /// <summary>GM — 4 ký tự hex.</summary>
    public string GoldenCrc { get; set; } = string.Empty;

    public int Pins { get; set; }

    /// <summary><c>NETS</c> của mẫu (spec-firmware-app-link.md mục 4.5); rỗng nếu không pin nào thông nhau.</summary>
    public string Nets { get; set; } = string.Empty;

    public string? FirmwareVersion { get; set; }

    public string? BootId { get; set; }
}

/// <summary>
/// Ghi 1 dòng log thông điện NG / REJECTED (US-34 AC1/AC2) — <c>POST api/v1/tester/test-logs</c>, StationApiKey.
/// Dòng OK KHÔNG đi qua đây: server tự ghi cùng giao dịch với <c>Scan</c> (<c>POST api/v1/scans/tester</c>).
/// Idempotent theo (trạm, <see cref="TesterBootId"/>, <see cref="TesterSeq"/>). Kế hoạch/nhân viên/lỗi do server tự snapshot/tính.
/// </summary>
public class RecordTesterTestLogRequest
{
    /// <summary>Field cấp cao để đối chiếu chống giả danh ở tầng xác thực (ADR-005 AC6).</summary>
    public int WorkStationId { get; set; }

    /// <summary>Chỉ <see cref="TesterTestResult.Ng"/> hoặc <see cref="TesterTestResult.Rejected"/>.</summary>
    public TesterTestResult Result { get; set; }

    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    public string GoldenCrc { get; set; } = string.Empty;

    /// <summary><c>NETS</c> đo được; null = firmware cũ không gửi.</summary>
    public string? Nets { get; set; }

    public string? FirmwareVersion { get; set; }

    /// <summary>Lúc thấy máy TESTING (giờ local). null -> server tính = <see cref="EndedAt"/> − takt time (cùng cách US-29).</summary>
    public DateTime? StartedAt { get; set; }

    /// <summary>Lúc nhận <c>#RESULT</c> (giờ local PC trạm).</summary>
    public DateTime EndedAt { get; set; }

    /// <summary>Mã tem nếu REJECTED sau khi đã quét.</summary>
    public string? TagCode { get; set; }

    /// <summary>Lý do — bắt buộc với REJECTED.</summary>
    public string? RejectReason { get; set; }

    /// <summary>
    /// US-37 AC10: lý do NG không có mã tem. Trạm chỉ gửi <see cref="TesterNoTagReason.LinkLostOrReset"/> (hoặc bỏ trống — server tự đặt
    /// <see cref="TesterNoTagReason.FirstRoundNoLabel"/> cho trạm Lần 1); <see cref="TesterNoTagReason.SkippedBySupervisor"/> chỉ đi qua
    /// endpoint Tổ trưởng (<c>POST api/v1/tester/test-logs/ng-skip</c>).
    /// </summary>
    public TesterNoTagReason? NoTagReason { get; set; }
}

/// <summary>
/// US-37 AC8: trạm hỏi dòng log NG đã có cho (BOOT, SEQ) chưa — trước khi mở lại popup "Chờ quét tem NG" cho kết quả máy gửi lại
/// (<c>GET api/v1/tester/test-logs/lookup</c>).
/// </summary>
public class TesterTestLogLookupDto
{
    public bool Exists { get; set; }

    /// <summary>US-44 AC12: dòng này đã được ghi nhưng sau đó bị xoá (chỉ còn ở bảng lưu trữ) — vẫn <see cref="Exists"/> = true để trạm không tạo lại.</summary>
    public bool Deleted { get; set; }

    public TesterTestResult? Result { get; set; }

    public string? TagCode { get; set; }

    public TesterNoTagReason? NoTagReason { get; set; }
}

/// <summary>1 dòng log thông điện (danh sách + chi tiết) — US-34 AC6.</summary>
public class TesterTestLogDto
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public string WorkStationName { get; set; } = string.Empty;

    public int StageId { get; set; }

    public int LineId { get; set; }

    public int TestRound { get; set; }

    public int ProductionPlanId { get; set; }

    public string Customer { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public string? Revision { get; set; }

    public string OperatorNames { get; set; } = string.Empty;

    public string? TagCode { get; set; }

    public TesterTestResult Result { get; set; }

    public string? RejectReason { get; set; }

    /// <summary>US-37 AC10: lý do NG không có mã tem (null nếu có tem / không phải NG / NG từ firmware cũ ở TĐ2).</summary>
    public TesterNoTagReason? NoTagReason { get; set; }

    /// <summary>US-37 AC6: người duyệt "Bỏ qua quét tem".</summary>
    public string? NoTagApprovedByUserName { get; set; }

    public string GoldenCrc { get; set; } = string.Empty;

    /// <summary>NETS đo được; null = firmware cũ không gửi.</summary>
    public string? Nets { get; set; }

    /// <summary>Chuỗi lỗi HỞ/CHẬP; null khi OK/không tính được.</summary>
    public string? DefectText { get; set; }

    public string? FirmwareVersion { get; set; }

    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    public DateTime StartedAtUtc { get; set; }

    public DateTime EndedAtUtc { get; set; }

    public int? ScanId { get; set; }

    /// <summary>US-46: hàng mẫu — không tính số lượng.</summary>
    public bool IsSample { get; set; }
}

/// <summary>Chi tiết 1 dòng log: kèm mẫu chuẩn để đặt cạnh NETS đo được (US-34 AC6).</summary>
public class TesterTestLogDetailDto : TesterTestLogDto
{
    /// <summary>NETS của mẫu chuẩn theo GM của dòng log; null nếu server chưa có mẫu của GM đó.</summary>
    public string? GoldenNets { get; set; }

    public int? GoldenPins { get; set; }

    /// <summary>US-46/AC11: QC đã xác nhận hàng mẫu này OK; null nếu dòng không phải hàng mẫu.</summary>
    public string? QcConfirmedByUserName { get; set; }

    public DateTime? QcConfirmedAtUtc { get; set; }
}

/// <summary>Bộ lọc danh sách log thông điện (US-34 AC6) — mọi field tùy chọn, kết hợp AND.</summary>
public class TesterTestLogQuery
{
    public string? Lot { get; set; }

    public string? Model { get; set; }

    public int? WorkStationId { get; set; }

    /// <summary>Lần thông điện 1/2.</summary>
    public int? TestRound { get; set; }

    public TesterTestResult? Result { get; set; }

    public string? TagCode { get; set; }

    /// <summary>Cận dưới (bao gồm) của <c>EndedAtUtc</c> (giờ local).</summary>
    public DateTime? FromUtc { get; set; }

    /// <summary>Cận trên (bao gồm) của <c>EndedAtUtc</c> (giờ local).</summary>
    public DateTime? ToUtc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
