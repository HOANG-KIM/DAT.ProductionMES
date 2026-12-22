using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// US-44: bản lưu trữ 1 dòng <see cref="TesterTestLog"/> (kèm <see cref="Scan"/> liên kết) đã bị xoá có quyền + lý do. CHỈ để truy vết —
/// KHÔNG được dùng trong bất kỳ truy vấn đếm số lượng, báo cáo, Andon hay xuất Excel (AC13); chỉ thêm, không sửa/xoá, không có API phục hồi.
/// Không khoá ngoại ở DB (CLAUDE.md). Các cột phẳng (Lot/Model/TagCode/...) phục vụ lọc ở trang lịch sử; snapshot đầy đủ ở các cột JSON.
/// </summary>
public class TesterLogDeletion
{
    public int Id { get; set; }

    /// <summary>Mã lần xoá (GUID) — các dòng xoá cùng 1 thao tác chung giá trị này.</summary>
    public string BatchId { get; set; } = string.Empty;

    /// <summary>Id gốc của dòng <see cref="TesterTestLog"/> đã xoá.</summary>
    public int TesterTestLogId { get; set; }

    public int WorkStationId { get; set; }

    public int StageId { get; set; }

    public int LineId { get; set; }

    public int TestRound { get; set; }

    public int ProductionPlanId { get; set; }

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public string? TagCode { get; set; }

    public TesterTestResult Result { get; set; }

    /// <summary>BOOT + SEQ của máy — để <c>test-logs/lookup</c> (idempotent) nhận ra dòng đã xử lý rồi bị xoá (AC12).</summary>
    public string TesterBootId { get; set; } = string.Empty;

    public int TesterSeq { get; set; }

    /// <summary>Id <see cref="Scan"/> đã xoá cùng dòng log (nếu có).</summary>
    public int? ScanId { get; set; }

    /// <summary>JSON snapshot toàn bộ dòng <see cref="TesterTestLog"/> trước khi xoá.</summary>
    public string LogSnapshotJson { get; set; } = string.Empty;

    /// <summary>JSON snapshot <see cref="Scan"/> đã xoá; null nếu dòng log không có Scan (AC4).</summary>
    public string? ScanSnapshotJson { get; set; }

    /// <summary>AC7: <see cref="GeneratedTag"/> của tem đã được chuyển <c>Cancelled</c> trong lần xoá này.</summary>
    public bool GeneratedTagCancelled { get; set; }

    public string Reason { get; set; } = string.Empty;

    public int DeletedByUserId { get; set; }

    public string DeletedByUserName { get; set; } = string.Empty;

    /// <summary>Giờ local hệ thống (tên theo quy ước "...AtUtc", API-Conventions mục 10).</summary>
    public DateTime DeletedAtUtc { get; set; }
}
