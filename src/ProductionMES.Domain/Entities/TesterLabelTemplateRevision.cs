namespace ProductionMES.Domain.Entities;

/// <summary>Lịch sử sửa template tem thiết kế (US-31/AC3): người sửa, thời điểm, snapshot JSON trước và sau. Không FK.</summary>
public class TesterLabelTemplateRevision
{
    public int Id { get; set; }

    public int TemplateId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    /// <summary><c>Create</c>/<c>Update</c>/<c>Duplicate</c>.</summary>
    public string Action { get; set; } = string.Empty;

    /// <summary>Snapshot (tên, khổ, trạng thái, bố cục) trước khi sửa; null khi tạo mới.</summary>
    public string? BeforeJson { get; set; }

    public string AfterJson { get; set; } = string.Empty;
}
