using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// 1 dòng log thông điện = đúng 1 kết quả máy gửi về (US-34 AC4): <see cref="TesterTestResult.Ok"/> (ghi cùng giao dịch
/// lưu <see cref="Scan"/>), <see cref="TesterTestResult.Ng"/> hoặc <see cref="TesterTestResult.Rejected"/> (trạm gửi qua
/// <c>POST api/v1/tester/test-logs</c>). Nguồn cho "LOG DATA" gửi khách SELIM (US-36). Lượt Bypass không ghi.
/// </summary>
/// <remarks>
/// Các field Customer/Model/Lot/Revision/OperatorNames là SNAPSHOT từ kế hoạch đang Running tại thời điểm ghi (cùng cách
/// <see cref="Scan"/>). Không dùng khoá ngoại ở DB. Unique <c>(WorkStationId, TesterBootId, TesterSeq)</c> chống ghi trùng khi retry.
/// </remarks>
public class TesterTestLog
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public int StageId { get; set; }

    public int LineId { get; set; }

    /// <summary>Lần thông điện (1/2) — US-33; trước khi có US-33 mặc định 1.</summary>
    public int TestRound { get; set; } = 1;

    public int ProductionPlanId { get; set; }

    public string Customer { get; set; } = string.Empty;

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public string? Revision { get; set; }

    /// <summary>Snapshot <c>ProductionPlanStage.OperatorNames (theo cặp Kế hoạch-Công đoạn, US-39)</c> (cùng cách <c>Scan.OperatorNames</c>).</summary>
    public string OperatorNames { get; set; } = string.Empty;

    /// <summary>
    /// Mã tem — có khi OK, REJECTED sau khi đã quét, hoặc NG ở thông điện lần 2 đã quét tem dây lỗi (US-37 AC4); NG khác
    /// (TĐ1, bỏ qua quét tem, mất kết nối) null và có <see cref="NoTagReason"/>.
    /// </summary>
    public string? TagCode { get; set; }

    public TesterTestResult Result { get; set; }

    /// <summary>Lý do — chỉ với <see cref="TesterTestResult.Rejected"/>.</summary>
    public string? RejectReason { get; set; }

    /// <summary>GM của mẫu trên máy lúc đo (4 ký tự hex).</summary>
    public string GoldenCrc { get; set; } = string.Empty;

    /// <summary><c>NETS</c> đo được (chuẩn hóa); rỗng = không pin nào thông nhau; <c>null</c> = firmware cũ không gửi (US-34 AC7).</summary>
    public string? Nets { get; set; }

    /// <summary>Chuỗi lỗi HỞ/CHẬP (tiếng Việt) App tính khi so với mẫu; null/rỗng khi OK hoặc không tính được.</summary>
    public string? DefectText { get; set; }

    public string? FirmwareVersion { get; set; }

    /// <summary>BOOT của máy (8 ký tự hex).</summary>
    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    /// <summary>Lúc bắt đầu thông điện (thấy ST=TESTING; không có thì = kết thúc − takt time) — giờ local, tên theo quy ước "...AtUtc".</summary>
    public DateTime StartedAtUtc { get; set; }

    /// <summary>Lúc nhận <c>#RESULT</c> — giờ local PC trạm.</summary>
    public DateTime EndedAtUtc { get; set; }

    /// <summary>Id <see cref="Scan"/> khi <see cref="Result"/> = Ok, hoặc NG đã lưu kèm tem (Scan <c>Result = Ng</c>, US-37 AC4).</summary>
    public int? ScanId { get; set; }

    /// <summary>US-46: hàng mẫu (sợi đầu tiên của kế hoạch) — OK, không có <see cref="ScanId"/>, không tính số lượng, không gửi khách.</summary>
    public bool IsSample { get; set; }

    /// <summary>US-37 AC10: lý do NG không có mã tem; null với OK/REJECTED/NG có tem/NG từ firmware cũ ở TĐ2.</summary>
    public TesterNoTagReason? NoTagReason { get; set; }

    /// <summary>US-37 AC6: người duyệt "Bỏ qua quét tem" (chỉ với <see cref="TesterNoTagReason.SkippedBySupervisor"/>).</summary>
    public int? NoTagApprovedByUserId { get; set; }

    public string? NoTagApprovedByUserName { get; set; }
}
