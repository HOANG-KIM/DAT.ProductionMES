using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// Tem QR đã cấp tại trạm thông điện (US-29/FR-29, AC19). Không dùng khoá ngoại (CLAUDE.md) — các cột Id chỉ là
/// tham chiếu, tính toàn vẹn do Service đảm bảo. Idempotent theo (<see cref="WorkStationId"/>, <see cref="TesterBootId"/>,
/// <see cref="TesterSeq"/>) gần nhất; một tem Pending được gắn sang bộ khoá mới khi dùng lại (AC14).
/// </summary>
public class GeneratedTag
{
    public int Id { get; set; }

    /// <summary>Toàn bộ chuỗi QR (AC6) — cũng là <c>Scan.TagCode</c> khi các trạm sau quét tem.</summary>
    public string TagCode { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    /// <summary>Model nguyên văn của kế hoạch tại thời điểm cấp (mã sản phẩm trong QR là bản bỏ dấu <c>-</c>).</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>
    /// US-32 AC5/AC6: Revision của kế hoạch tại thời điểm cấp (snapshot) — in nối liền sau mã sản phẩm ở chữ Model trên
    /// tem; in lại dùng đúng giá trị này để tem in lại giống hệt tem gốc. KHÔNG nằm trong <see cref="TagCode"/> (QR).
    /// null với tem cấp trước US-32.
    /// </summary>
    public string? Revision { get; set; }

    public int SequenceNumber { get; set; }

    public int ProductionPlanId { get; set; }

    public int LineId { get; set; }

    public int WorkStationId { get; set; }

    /// <summary>Template tem (thư viện chung) đã chọn khi áp dụng kế hoạch (AC9).</summary>
    public int TemplateId { get; set; }

    public GeneratedTagStatus Status { get; set; } = GeneratedTagStatus.Pending;

    /// <summary>true khi in tay ở Bypass (AC17) — chỉ lưu ở bản ghi, không đánh dấu trên tem.</summary>
    public bool IsManualPrint { get; set; }

    public string? ManualPrintApprovedBy { get; set; }

    /// <summary><c>BOOT</c> của máy ở lần gắn gần nhất — null với tem in tay.</summary>
    public string? TesterBootId { get; set; }

    public int? TesterSeq { get; set; }

    /// <summary>Giờ local (cùng quy ước <c>Scan.ScannedAtUtc</c>).</summary>
    public DateTime TestStartedAt { get; set; }

    public DateTime TestEndedAt { get; set; }

    /// <summary>true khi thời điểm bắt đầu được tính = kết thúc − takt time (AC5/AC17), không đo được thật.</summary>
    public bool TestStartEstimated { get; set; }

    /// <summary>Số lần đã in (lần in đầu thành công = 1; mỗi lần in lại tăng 1).</summary>
    public int PrintCount { get; set; }

    public DateTime CreatedAt { get; set; }

    public DateTime? ConfirmedAt { get; set; }

    public DateTime? CancelledAt { get; set; }

    public string? CancelledBy { get; set; }

    public string? CancelReason { get; set; }
}
