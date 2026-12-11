namespace ProductionMES.Domain.Entities;

/// <summary>
/// Bộ đếm số thứ tự tem theo Lot trên toàn hệ thống (US-29/AC4). Cấp nguyên tử bằng <c>INSERT ... ON DUPLICATE KEY
/// UPDATE</c> (cần unique index trên <see cref="LotKey"/> — ngoại lệ có chủ đích duy nhất cho bộ đếm).
/// </summary>
public class LotTagCounter
{
    public int Id { get; set; }

    /// <summary>Lot đã chuẩn hoá (trim + upper invariant).</summary>
    public string LotKey { get; set; } = string.Empty;

    /// <summary>Số thứ tự đã cấp gần nhất (liên tục xuyên ngày).</summary>
    public int LastSequence { get; set; }
}
