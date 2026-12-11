using ProductionMES.Domain.Enums;

namespace ProductionMES.Domain.Entities;

/// <summary>
/// Template tem QR trạm thông điện (US-29/AC8, US-31) — thư viện chung, KHÔNG gắn Model. Loại <see cref="TesterLabelTemplateType.Excel"/>:
/// file .xlsx lưu trên filesystem server (đặt tên theo <see cref="Id"/>), token <c>{{Model}}</c> (đã bỏ dấu <c>-</c>) và
/// <c>{{QrCode}}</c>. Loại <see cref="TesterLabelTemplateType.Designed"/>: khổ tem + bố cục (<see cref="LayoutJson"/>) lưu trong DB.
/// </summary>
public class TesterLabelTemplate
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Tên file gốc khi upload — chỉ để hiển thị (rỗng với loại Designed).</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>false = đã ngừng dùng, không hiện trong danh sách chọn khi áp dụng kế hoạch.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }

    /// <summary>US-31/AC1.</summary>
    public TesterLabelTemplateType TemplateType { get; set; } = TesterLabelTemplateType.Excel;

    /// <summary>Khổ tem (mm) — chỉ có nghĩa với loại Designed. Mặc định 70 x 15.</summary>
    public decimal LabelWidthMm { get; set; } = 70m;

    public decimal LabelHeightMm { get; set; } = 15m;

    /// <summary>JSON bố cục 3 phần tử (chữ cố định, Model, QR) — chỉ với loại Designed.</summary>
    public string? LayoutJson { get; set; }
}
