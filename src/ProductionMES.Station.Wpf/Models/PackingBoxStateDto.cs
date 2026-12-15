namespace ProductionMES.Station.Wpf.Models;

/// <summary>Mirror JSON của <c>PackingBoxStateDto</c> phía backend (US-25 AC5/AC6/AC9).</summary>
public class PackingBoxStateDto
{
    /// <summary>false khi trạm không có kế hoạch Running (US-41) — chỉ <see cref="LastCompletedBox"/> có ý nghĩa.</summary>
    public bool HasRunningPlan { get; set; } = true;

    public bool RequiresStartingBoxNo { get; set; }

    public PackingBoxDto? CurrentBox { get; set; }

    public PackingBoxDto? LastCompletedBox { get; set; }

    public string Model { get; set; } = string.Empty;

    public string Lot { get; set; } = string.Empty;

    /// <summary>Số thùng gợi ý (số lớn nhất đã dùng của cùng Model + Lot + 1) — điền sẵn khi nhập/sửa số thùng.</summary>
    public int SuggestedNextBoxNo { get; set; } = 1;

    /// <summary>Tổng số lượng Lot — null = Lot chưa có, server chặn đóng thùng.</summary>
    public int? LotTotalQuantity { get; set; }

    public int LotPackedQuantity { get; set; }

    /// <summary>Tổng số thùng (= số tem) của Lot = làm tròn lên (Tổng SL Lot / Quy cách).</summary>
    public int? LotTotalBoxCount { get; set; }

    public int LotCompletedBoxCount { get; set; }

    public bool IsLotFullyPacked { get; set; }
}
