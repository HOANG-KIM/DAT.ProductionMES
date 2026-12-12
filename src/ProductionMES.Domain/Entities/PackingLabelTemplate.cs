namespace ProductionMES.Domain.Entities;

/// <summary>
/// Mẫu tem đóng thùng loại Thiết kế (US-38/AC2) — thư viện dùng chung, nhiều Model chọn chung 1 mẫu
/// (<see cref="PackingModelConfig.PackingLabelTemplateId"/>). Khổ tem + bố cục (<see cref="LayoutJson"/>) lưu trong DB,
/// trạm tự vẽ và in thẳng ra máy in (không Excel/LibreOffice).
/// </summary>
public class PackingLabelTemplate
{
    public int Id { get; set; }

    /// <summary>Tên mẫu — duy nhất (không phân biệt hoa/thường, Service đảm bảo).</summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>false = đã ngừng dùng: không hiện trong danh sách chọn của Model, vẫn xem/kích hoạt lại được.</summary>
    public bool IsActive { get; set; } = true;

    /// <summary>Khổ tem (mm), mặc định 80 x 45.</summary>
    public decimal LabelWidthMm { get; set; } = 80m;

    public decimal LabelHeightMm { get; set; } = 45m;

    /// <summary>JSON danh sách phần tử (chữ/đường kẻ/khung/QR), xem <c>PackingLabelLayoutHelper</c>.</summary>
    public string LayoutJson { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}

/// <summary>Lịch sử sửa mẫu tem đóng thùng (US-38/AC5): người sửa, thời điểm, snapshot trước/sau. Không FK.</summary>
public class PackingLabelTemplateRevision
{
    public int Id { get; set; }

    public int TemplateId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    /// <summary><c>Create</c>/<c>Update</c>/<c>Duplicate</c>/<c>Deactivate</c>.</summary>
    public string Action { get; set; } = string.Empty;

    public string? BeforeJson { get; set; }

    public string AfterJson { get; set; } = string.Empty;
}

/// <summary>Chỉnh lệch in tem đóng thùng theo từng trạm (US-38/AC7): lệch X/Y (mm, có thể âm) + xoay cả tem 180°. Mỗi trạm tối đa 1 dòng, không FK.</summary>
public class PackingLabelStationCalibration
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}

/// <summary>Log mỗi lần đổi chỉnh lệch in tem đóng thùng của trạm (US-38/AC7): người, thời điểm, cũ -> mới.</summary>
public class PackingLabelCalibrationLog
{
    public int Id { get; set; }

    public int WorkStationId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    public decimal OldOffsetXMm { get; set; }

    public decimal OldOffsetYMm { get; set; }

    public bool OldRotate180 { get; set; }

    public decimal NewOffsetXMm { get; set; }

    public decimal NewOffsetYMm { get; set; }

    public bool NewRotate180 { get; set; }
}
