using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.Testers;

/// <summary>
/// US-44 AC3/AC5: xoá 1 hoặc nhiều dòng log thông điện — <c>POST api/v1/tester/test-logs/delete</c>. Tất cả dòng xử lý trong 1 giao dịch
/// với cùng 1 lý do (all-or-nothing).
/// </summary>
public class DeleteTesterLogsRequest
{
    /// <summary>Id các dòng <c>TesterTestLog</c> cần xoá.</summary>
    public List<int> Ids { get; set; } = new();

    /// <summary>Lý do — bắt buộc, nhập tự do, tối đa 200 ký tự (AC6).</summary>
    public string Reason { get; set; } = string.Empty;
}

/// <summary>Kết quả 1 lần xoá (US-44).</summary>
public class DeleteTesterLogsResultDto
{
    /// <summary>Mã lần xoá (GUID) — dùng để đối chiếu ở trang lịch sử.</summary>
    public string BatchId { get; set; } = string.Empty;

    public int DeletedLogCount { get; set; }

    /// <summary>Số mã tem khác nhau có trong các dòng đã xoá.</summary>
    public int DeletedTagCount { get; set; }

    /// <summary>Số <c>Scan</c> đã xoá cùng.</summary>
    public int DeletedScanCount { get; set; }

    /// <summary>Số <c>GeneratedTag</c> đã chuyển <c>Cancelled</c> (AC7).</summary>
    public int CancelledGeneratedTagCount { get; set; }
}

/// <summary>1 dòng lịch sử xoá (US-44 AC15) — chỉ đọc.</summary>
public class TesterLogDeletionDto
{
    public int Id { get; set; }

    public string BatchId { get; set; } = string.Empty;

    public int TesterTestLogId { get; set; }

    public DateTime DeletedAtUtc { get; set; }

    public int DeletedByUserId { get; set; }

    public string DeletedByUserName { get; set; } = string.Empty;

    public string Reason { get; set; } = string.Empty;

    public TesterTestResult Result { get; set; }

    public int StageId { get; set; }

    public string StageName { get; set; } = string.Empty;

    public int LineId { get; set; }

    public int WorkStationId { get; set; }

    public string WorkStationName { get; set; } = string.Empty;

    public int TestRound { get; set; }

    public string? TagCode { get; set; }

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    public int? ScanId { get; set; }

    public bool GeneratedTagCancelled { get; set; }
}

/// <summary>Chi tiết 1 dòng lịch sử xoá: kèm snapshot JSON của dòng log và Scan trước khi xoá.</summary>
public class TesterLogDeletionDetailDto : TesterLogDeletionDto
{
    public string LogSnapshotJson { get; set; } = string.Empty;

    public string? ScanSnapshotJson { get; set; }
}

/// <summary>Bộ lọc lịch sử xoá (US-44 AC15) — mọi field tùy chọn, kết hợp AND.</summary>
public class TesterLogDeletionQuery
{
    public string? Lot { get; set; }

    public string? Model { get; set; }

    public string? TagCode { get; set; }

    /// <summary>Tên người xoá (khớp một phần, không phân biệt hoa thường).</summary>
    public string? DeletedBy { get; set; }

    /// <summary>Cận dưới (bao gồm) của <c>DeletedAtUtc</c> (giờ local).</summary>
    public DateTime? FromUtc { get; set; }

    /// <summary>Cận trên (bao gồm) của <c>DeletedAtUtc</c> (giờ local).</summary>
    public DateTime? ToUtc { get; set; }

    public int Page { get; set; } = 1;

    public int PageSize { get; set; } = 20;
}
