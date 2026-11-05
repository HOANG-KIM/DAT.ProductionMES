namespace ProductionMES.Domain.Entities;

/// <summary>
/// Takt time đã ghi nhớ theo Model (US-30/FR-30). Mỗi Model (so khớp trim + không phân biệt hoa/thường qua
/// <see cref="ModelNormalized"/>, cùng quy ước <see cref="PackingModelConfig"/>) có tối đa 1 bản ghi; ghi nhớ
/// theo Model, KHÔNG theo Line. Chỉ là giá trị gợi ý tự điền cho form kế hoạch — đổi giá trị ở đây KHÔNG hồi tố
/// vào <see cref="ProductionPlan.TaktTimeSeconds"/> hay <c>Scan.TaktTimeSeconds</c> đã snapshot (AC4).
/// Không có FK/unique constraint ở DB (CLAUDE.md) — tính duy nhất do Service đảm bảo.
/// </summary>
public class ModelTaktTime
{
    public int Id { get; set; }

    /// <summary>Model nguyên văn theo lần lưu gần nhất.</summary>
    public string Model { get; set; } = string.Empty;

    /// <summary>Trim + <c>ToUpperInvariant()</c> của <see cref="Model"/> — khoá tra cứu.</summary>
    public string ModelNormalized { get; set; } = string.Empty;

    /// <summary>Takt time (giây), luôn &gt; 0.</summary>
    public decimal TaktTimeSeconds { get; set; }

    /// <summary>UTC thật (<c>DateTime.UtcNow</c>).</summary>
    public DateTime UpdatedAtUtc { get; set; }

    public string? UpdatedByUserName { get; set; }
}
