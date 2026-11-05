namespace ProductionMES.Domain.Entities;

/// <summary>
/// Template tem QR trạm thông điện (US-29/AC8) — thư viện chung, KHÔNG gắn Model. File .xlsx lưu trên filesystem
/// server (đặt tên theo <see cref="Id"/>), entity chỉ giữ metadata. Token hỗ trợ: <c>{{Model}}</c> (đã bỏ dấu <c>-</c>)
/// và <c>{{QrCode}}</c>.
/// </summary>
public class TesterLabelTemplate
{
    public int Id { get; set; }

    public string Name { get; set; } = string.Empty;

    /// <summary>Tên file gốc khi upload — chỉ để hiển thị.</summary>
    public string FileName { get; set; } = string.Empty;

    /// <summary>false = đã ngừng dùng, không hiện trong danh sách chọn khi áp dụng kế hoạch.</summary>
    public bool IsActive { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; }

    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}
