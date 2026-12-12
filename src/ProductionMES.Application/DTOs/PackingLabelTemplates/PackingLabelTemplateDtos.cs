using ProductionMES.Domain.Enums;

namespace ProductionMES.Application.DTOs.PackingLabelTemplates;

/// <summary>Căn chữ theo chiều ngang trong hộp chữ (US-38/AC3).</summary>
public enum PackingLabelHorizontalAlign
{
    Left = 0,
    Center = 1,
    Right = 2,
}

/// <summary>Căn chữ theo chiều dọc trong hộp chữ (US-38/AC3).</summary>
public enum PackingLabelVerticalAlign
{
    Top = 0,
    Middle = 1,
    Bottom = 2,
}

/// <summary>Hướng đường kẻ (US-38/AC3).</summary>
public enum PackingLabelLineOrientation
{
    Horizontal = 0,
    Vertical = 1,
}

/// <summary>
/// 1 phần tử trên mẫu tem đóng thùng (US-38/AC3). Toạ độ/kích thước tính bằng mm từ góc trên-trái tem khi nhìn đúng chiều.
/// Thuộc tính nào dùng cho loại nào:
/// <list type="bullet">
/// <item><see cref="PackingLabelElementKind.Text"/>: X, Y, Width, Height (hộp chữ trên tem), Text (chèn token), FontFamily, FontSizePt, Bold, HorizontalAlign, VerticalAlign, Rotation.</item>
/// <item><see cref="PackingLabelElementKind.Line"/>: X, Y, LengthMm, Orientation, ThicknessMm.</item>
/// <item><see cref="PackingLabelElementKind.Rectangle"/>: X, Y, Width, Height, ThicknessMm (độ dày viền).</item>
/// <item><see cref="PackingLabelElementKind.QrCode"/>: X, Y, SizeMm (cạnh QR, không tính viền trắng).</item>
/// </list>
/// </summary>
public class PackingLabelElementDto
{
    public PackingLabelElementKind Kind { get; set; }

    public decimal XMm { get; set; }

    public decimal YMm { get; set; }

    public decimal? WidthMm { get; set; }

    public decimal? HeightMm { get; set; }

    public decimal? LengthMm { get; set; }

    public PackingLabelLineOrientation? Orientation { get; set; }

    public decimal? ThicknessMm { get; set; }

    public decimal? SizeMm { get; set; }

    public string? Text { get; set; }

    public string? FontFamily { get; set; }

    public decimal? FontSizePt { get; set; }

    public bool Bold { get; set; }

    public PackingLabelHorizontalAlign? HorizontalAlign { get; set; }

    public PackingLabelVerticalAlign? VerticalAlign { get; set; }

    /// <summary>Góc xoay chữ 0/90/180/270 (chỉ với Text).</summary>
    public int Rotation { get; set; }

    public PackingLabelElementDto Clone() => (PackingLabelElementDto)MemberwiseClone();
}

public class PackingLabelLayoutDto
{
    /// <summary>Thứ tự trong danh sách = thứ tự vẽ (phần tử sau nằm trên).</summary>
    public List<PackingLabelElementDto> Elements { get; set; } = new();
}

/// <summary>Mẫu tem đóng thùng Thiết kế trong thư viện (US-38/AC2).</summary>
public class PackingLabelTemplateDto
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; }

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public PackingLabelLayoutDto Layout { get; set; } = new();

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }

    /// <summary>Các Model đang chọn mẫu này (AC2/AC5 — xác nhận khi sửa, hộp thoại ngừng dùng).</summary>
    public IReadOnlyList<string> InUseModels { get; set; } = Array.Empty<string>();
}

/// <summary>Tạo / sửa mẫu tem Thiết kế (US-38/AC2). Ngừng dùng mẫu đang có Model chọn phải qua <see cref="DeactivatePackingLabelTemplateRequest"/>.</summary>
public class SavePackingLabelTemplateRequest
{
    public string Name { get; set; } = string.Empty;

    public bool IsActive { get; set; } = true;

    public decimal LabelWidthMm { get; set; } = 80m;

    public decimal LabelHeightMm { get; set; } = 45m;

    public PackingLabelLayoutDto Layout { get; set; } = new();
}

public class DuplicatePackingLabelTemplateRequest
{
    public string Name { get; set; } = string.Empty;
}

/// <summary>
/// US-38/AC2 (chốt 12/12/2026): ngừng dùng mẫu ngay. Nếu còn Model đang chọn mẫu thì bắt buộc
/// <see cref="ReplacementTemplateId"/> (mẫu Thiết kế khác đang dùng) — các Model đó chuyển sang mẫu thay thế trong cùng thao tác.
/// </summary>
public class DeactivatePackingLabelTemplateRequest
{
    public int? ReplacementTemplateId { get; set; }
}

public class PackingLabelTemplateRevisionDto
{
    public int Id { get; set; }

    public int TemplateId { get; set; }

    public DateTime ChangedAtUtc { get; set; }

    public string? ChangedByUserName { get; set; }

    public string Action { get; set; } = string.Empty;

    public string? BeforeJson { get; set; }

    public string AfterJson { get; set; } = string.Empty;
}

/// <summary>Lệch in tem đóng thùng của 1 trạm (US-38/AC7).</summary>
public class PackingLabelCalibrationDto
{
    public int WorkStationId { get; set; }

    public string WorkStationName { get; set; } = string.Empty;

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }

    public DateTime? UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}

public class UpdatePackingLabelCalibrationRequest
{
    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}

/// <summary>Station.Wpf gửi khi Tổ trưởng lưu lệch tại trạm (Bearer, AC7) — WorkStationId lấy từ cấu hình trạm.</summary>
public class StationPackingLabelCalibrationRequest : UpdatePackingLabelCalibrationRequest
{
    public int WorkStationId { get; set; }
}

/// <summary>
/// Dữ liệu để trạm tự vẽ và in tem thùng (US-38/AC6/AC7). Với <see cref="TemplateType"/> = Excel trạm tải file .xlsx như US-28
/// (các trường còn lại rỗng). Với Designed: chữ ĐÃ thay token ở server, kèm nội dung QR, khổ tem và lệch của trạm.
/// </summary>
public class PackingLabelPrintSpecDto
{
    public PackingLabelTemplateType TemplateType { get; set; }

    public bool IsTest { get; set; }

    public int? BoxId { get; set; }

    public int BoxNo { get; set; }

    public string TemplateName { get; set; } = string.Empty;

    public decimal LabelWidthMm { get; set; }

    public decimal LabelHeightMm { get; set; }

    public PackingLabelLayoutDto? Layout { get; set; }

    /// <summary>Nội dung mã hoá QR (US-28: Model\Lot\Số thùng\Nhân viên\Số lượng\yyyyMMdd).</summary>
    public string QrContent { get; set; } = string.Empty;

    public decimal OffsetXMm { get; set; }

    public decimal OffsetYMm { get; set; }

    public bool Rotate180 { get; set; }
}
